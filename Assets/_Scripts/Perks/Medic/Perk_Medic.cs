using Unity.Netcode;                         // New!
using UnityEngine;

public class Perk_Medic : PerkLogic    // New!
{
    [SerializeField] private GameObject explosionPrefab;              // Drag GrenadeExplosion here in prefab, OR…

    private void Awake()                                              // New!
    {
        // …fallback to Resources if the field is still null.
        if (explosionPrefab == null)
            explosionPrefab = Resources.Load<GameObject>("Effects/GrenadeExplosion");
    }

    /* ---------- server → everyone ---------- */
    [ServerRpc(RequireOwnership = false)]
    public void TriggerGrenadeServerRpc(Vector2Int targetPos)         // called by attacker
    {
        SpawnGrenadeClientRpc(targetPos);                             // fan-out
    }

    /* ---------- host + client ---------- */
    [ClientRpc]
    private void SpawnGrenadeClientRpc(Vector2Int pos)
    {
        if (explosionPrefab == null) return;

        Vector3 wPos = GridManager.Instance.GetWorldPosition(pos.x, pos.y);
        Instantiate(explosionPrefab, wPos, Quaternion.identity);      // VFX
    }
}
