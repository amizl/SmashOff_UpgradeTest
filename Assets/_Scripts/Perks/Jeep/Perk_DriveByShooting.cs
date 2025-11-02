using Unity.Netcode;
using UnityEngine;
using System.Linq;

/// <summary>
/// Jeep-only perk: While moving forward, fires at enemies directly above and below its path.
/// Also changes sprite to display machine guns.
/// </summary>
public class Perk_DriveByShooting : PerkLogic
{
    private SpriteRenderer spriteRenderer;
    private static Sprite gunSprite; // Shared across clients
    private NetworkUnit unit;
    private ParticleSystem leftFlash;   // particle on LeftGunMuzzle
    private ParticleSystem rightFlash;  // particle on RightGunMuzzle

    // Audio section 
    [SerializeField] private float sfxDuration = 1f;   // match your 1s muzzle VFX
    [SerializeField] private AudioClip driveByLoop;     // optional; or assign on the AudioSource in the prefab
    private AudioSource muzzleSfx;                      // ONLY on LeftGunMuzzle
    private Coroutine sfxStopCo;



    private void Awake()
    {
        unit = GetComponentInParent<NetworkUnit>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        // Look under Image first (since Image is the flipped child) 
        Transform imageTf = unit.transform.Find("Image");            

        Transform leftObj = null;                                    
        Transform rightObj = null;                                   

        if (imageTf != null)                                         
        {
            leftObj = imageTf.Find("LeftGunMuzzle");                 
            rightObj = imageTf.Find("RightGunMuzzle");               
        }

        // Fallback: try root (in case prefab not updated yet)       
        if (leftObj == null) leftObj = unit.transform.Find("LeftGunMuzzle");   
        if (rightObj == null) rightObj = unit.transform.Find("RightGunMuzzle");  

        if (leftObj != null) leftFlash = leftObj.GetComponent<ParticleSystem>();
        else Debug.LogWarning("DriveBy: LeftGunMuzzle not found under Image or root.");  

        if (rightObj != null) rightFlash = rightObj.GetComponent<ParticleSystem>();
        else Debug.LogWarning("DriveBy: RightGunMuzzle not found under Image or root."); 

        // AUDIO on LEFT muzzle only, driven by your slider via SfxVolumeListener
        if (leftObj != null)
        {
            muzzleSfx = leftObj.GetComponent<AudioSource>();
            if (muzzleSfx == null) muzzleSfx = leftObj.gameObject.AddComponent<AudioSource>();

            // sane defaults; tweak in Inspector if you like
            muzzleSfx.playOnAwake = false;
            muzzleSfx.loop = true;  // we stop it after sfxDuration
            muzzleSfx.spatialBlend = 0f;   // 2D so it sounds the same for everyone

            if (muzzleSfx.clip == null && driveByLoop != null)
                muzzleSfx.clip = driveByLoop;

            // make the slider control this source’s volume
            if (leftObj.GetComponent<SfxVolumeListener>() == null)
                leftObj.gameObject.AddComponent<SfxVolumeListener>();
        }

    }


    private void Start()
    {
        if (!NetworkManager.Singleton.IsServer)
            ApplyDriveByEffects(); // Only the server triggers logic
    }

    public override void OnMove(Vector2Int from, Vector2Int to)
    {
        if (from == to) return;
        if (!NetworkManager.Singleton.IsServer) return;

        ulong ownerId = unit.OwnerClientId;
        if (!PerkSyncManager.Instance.TryGetPlayerId(ownerId, out var playerId) ||
            !PerkSyncManager.Instance.HasPerk(playerId, "driveByShooting"))
        {
            Debug.Log("Owner doesn't have DriveByShooting unlocked – skipping effect.");
            return;
        }

        // Fire above
        TryDamageEnemy(new Vector2Int(to.x, to.y + 1));
        // Fire below
        TryDamageEnemy(new Vector2Int(to.x, to.y - 1));

        // tell both clients to play VFX locally (same pattern as your attack VFX)
        unit.PlayDriveByMuzzleFlashClientRpc();
        // SFX on both clients (reuses your existing attackSFX for now)
        unit.PlaySfxClientRpc();

        unit.ChangeSpriteClientRpc("Perks/Sprites/DriveByShooting");
    }
    [ClientRpc]
    public void PlayDriveByMuzzleFlashClientRpc()
    {
        var root = transform;
        var image = root.Find("Image");
        var lt = image ? image.Find("LeftGunMuzzle") : root.Find("LeftGunMuzzle");
        var rt = image ? image.Find("RightGunMuzzle") : root.Find("RightGunMuzzle");

        var lp = lt ? lt.GetComponent<ParticleSystem>() : null;
        var rp = rt ? rt.GetComponent<ParticleSystem>() : null;

        if (lp != null) { lp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); lp.Play(); }
        if (rp != null) { rp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); rp.Play(); }
    }

    private void TryDamageEnemy(Vector2Int pos)
    {
        if (!GridManager.Instance.IsValidPosition(pos.x, pos.y)) return;

        var cell = GridManager.Instance.GetCell(pos.x, pos.y);
        var target = cell?.OccupyingUnit;

        if (target != null && target.Owner != unit.Owner)
        {
            target.TakeDamageServerRpc(1, unit.gridPosition.Value);
            Debug.Log($"[DriveBy] Hit enemy at {pos} for 1 damage.");
        }
    }

    //[ClientRpc]
    //private void PlayMuzzleFlashClientRpc()
    //{
    //    if (leftFlash != null) leftFlash.Play();
    //    if (rightFlash != null) rightFlash.Play();
    //}
    private void ApplyDriveByEffects()
    {
        // Optional: preload sprite to avoid lag later
        if (gunSprite == null)
        {
            gunSprite = Resources.Load<Sprite>("Perks/Sprites/DriveByShooting");
        }
    }
    [ClientRpc]
    private void PlayMuzzleFlashClientRpc(ClientRpcParams rpcParams = default)
    {
        EnsureMuzzlesResolved();

        if (leftFlash != null) { leftFlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); leftFlash.Play(); }
        if (rightFlash != null) { rightFlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); rightFlash.Play(); }

        // (leave your audio bits here if/when you enable them)
        if (muzzleSfx != null && muzzleSfx.clip != null)
        {
            if (!muzzleSfx.isPlaying) muzzleSfx.Play();
            if (sfxStopCo != null) StopCoroutine(sfxStopCo);
            sfxStopCo = StartCoroutine(StopSfxAfter(sfxDuration));
        }
    }

    private System.Collections.IEnumerator StopSfxAfter(float t)
    {
        yield return new WaitForSeconds(t);
        if (muzzleSfx != null && muzzleSfx.isPlaying) muzzleSfx.Stop();
    }
    // Ensures the particle refs exist on whichever side (host/client) receives the RPC.
    private void EnsureMuzzlesResolved()
    {
        if (leftFlash != null && rightFlash != null) return;

        Transform root = transform;                         // this script sits on the Jeep
        Transform imageTf = root.Find("Image");

        Transform leftObj = imageTf ? imageTf.Find("LeftGunMuzzle") : root.Find("LeftGunMuzzle");
        Transform rightObj = imageTf ? imageTf.Find("RightGunMuzzle") : root.Find("RightGunMuzzle");

        if (leftObj != null && leftFlash == null) leftFlash = leftObj.GetComponent<ParticleSystem>();
        if (rightObj != null && rightFlash == null) rightFlash = rightObj.GetComponent<ParticleSystem>();
    }

}
