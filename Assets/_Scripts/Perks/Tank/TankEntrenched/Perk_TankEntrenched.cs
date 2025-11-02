using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;

[DisallowMultipleComponent]
public class Perk_TankEntrenched : PerkLogic

{    // --- Entrenched move gate (LOCAL to this perk) ---
    [SerializeField] private bool moveEveryOtherTurn = true; // toggle later if you "remove" the perk on one unit
    private int _restTurns = 0; // server-only counter


    [SerializeField, Tooltip("Sprite used when stationary (Entrenched)")]
    private Sprite entrenchedSprite;

    [SerializeField, Tooltip("Seconds to show Original after a move before returning to Entrenched")] 
    private float moveDuration = 0.75f; // tweak in Inspector

    private const string EntrenchedPath = "Perks/Sprites/Tank_Entrenched_perk"; 

    private SpriteRenderer worldSprite;
    private Image uiImage;
    private Sprite originalWorld;
    private Sprite originalUI;
    private NetworkUnit ownerUnit;

    private Coroutine revertRoutine; 

    private void Awake()
    {
        if (!entrenchedSprite)
            entrenchedSprite = Resources.Load<Sprite>(EntrenchedPath);
        if (!entrenchedSprite)
            Debug.LogWarning("[TankEntrenched] Could not load Entrenched sprite!");
    }

    private void Start()
    {
        worldSprite = GetComponentInChildren<SpriteRenderer>();
        uiImage = null;// GetComponentInChildren<Image>(); // no UI image for now
        if (worldSprite) originalWorld = worldSprite.sprite;
        if (uiImage) originalUI = uiImage.sprite;

        ownerUnit = GetComponentInParent<NetworkUnit>();

        // Spawn = stationary → Entrenched (apply locally + broadcast) 
        if (ownerUnit && ownerUnit.IsServer)
        {
            ApplyEntrenchedLocal();                                  
            ownerUnit.ChangeSpriteClientRpc(EntrenchedPath);         
        }
    }

    // Fired by your framework whenever a move occurs                     
    public override void OnMove(Vector2Int from, Vector2Int to)          
    {
        if (!ownerUnit || !ownerUnit.IsServer) return;                   

        // 1) Moving → show Original everywhere (apply locally + broadcast) 
        ApplyOriginalLocal();                                            
        ownerUnit.ChangeSpriteClientRpc(""); // "" = revert to prefab     

        // 2) After fixed delay → switch back to Entrenched everywhere     
        if (revertRoutine != null) StopCoroutine(revertRoutine);         
        revertRoutine = StartCoroutine(RevertToEntrenchedAfter(moveDuration)); 
    }

    private System.Collections.IEnumerator RevertToEntrenchedAfter(float seconds) 
    {
        yield return new WaitForSeconds(seconds);                        
        if (!ownerUnit || !ownerUnit.IsServer) yield break;              

        ApplyEntrenchedLocal();                                          
        ownerUnit.ChangeSpriteClientRpc(EntrenchedPath);                 
        revertRoutine = null;                                            
    }

    // ---------- Local helpers (host sees instant flip) ----------
    private void ApplyOriginalLocal()
    {
        if (worldSprite && originalWorld) worldSprite.sprite = originalWorld;
        if (uiImage && originalUI) uiImage.sprite = originalUI;
    }

    private void ApplyEntrenchedLocal()
    {
        if (worldSprite && entrenchedSprite) worldSprite.sprite = entrenchedSprite;
        if (uiImage && entrenchedSprite) uiImage.sprite = entrenchedSprite;
    }

    // NetworkUnit will call this before moving.
    // returns true if move is allowed; false = skip this turn.
    public bool TryConsumeMoveAllowanceServer()
    {
        var unit = GetComponentInParent<NetworkUnit>();
        if (unit && !unit.perksEnabled.Value) return true;  // gate OFF => don't block movement

        if (!moveEveryOtherTurn) return true;
        if (ownerUnit == null || !ownerUnit.IsServer) return true; // only the server blocks

        if (_restTurns > 0) return false;   // must rest this turn
        _restTurns = 2;                      // block the NEXT turn (A move -> block B -> free C)
        return true;
    }

    // tick the cooldown at the start of the owner's turn
    public override void OnTurnStart()
    {
        if (!ownerUnit || !ownerUnit.IsServer) return;
        if (_restTurns > 0) _restTurns--;
    }
    private void OnEnable() // New!
    {
        ownerUnit = GetComponent<NetworkUnit>();
        if (ownerUnit && ownerUnit.IsServer)
            ownerUnit.ApplyEntrenchedDefenseServer(true); // grant +1 shield
    }

    private void OnDisable() // New!
    {
        if (ownerUnit && ownerUnit.IsServer)
            ownerUnit.ApplyEntrenchedDefenseServer(false); // remove +1 shield
    }

}
