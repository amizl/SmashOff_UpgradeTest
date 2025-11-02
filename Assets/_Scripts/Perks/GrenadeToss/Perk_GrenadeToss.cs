// File: _Scripts/Perks/Perk_GrenadeToss.cs

using Unity.Netcode;

using UnityEngine;

/// <summary>
///  Soldier throws a grenade two cells straight ahead
///  • Triggers after every MOVE
///  • Also triggers at the beginning of the soldier-owner’s turn
///  • Only if an ENEMY is standing on that landing cell.
///  (Purely visual for now – damage can be added later)
/// </summary>
public class Perk_GrenadeToss : PerkLogic
{
    private const string SPR_SOLDIER_TOSS = "Perks/Sprites/Soldier_Throw";
    private SpriteRenderer spriteRenderer; //  FIXED
    //private SpriteRenderer spriteRenderer;         // New!
    private Sprite originalSprite;                 // New!
    private Sprite throwSprite;                    // New!

    private void OnEnable()
    {
        Debug.Log("Grenade Toss Perk Attached to " + gameObject.name);

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        Debug.Log("SpriteRenderer found: " + (spriteRenderer != null));

        if (spriteRenderer != null)
        {
            if (originalSprite == null) originalSprite = spriteRenderer.sprite;

            if (throwSprite == null) //  Load on client too
            {
                throwSprite = Resources.Load<Sprite>("Perks/Sprites/Soldier_Throw");
                Debug.Log("Throw Sprite Loaded: " + (throwSprite != null));
            }
        }
    }
    // --------------- public callbacks -------------------------
    public override void OnMove(Vector2Int from, Vector2Int to) => TryToss();
    // **counter strike This line is optional, only if i want to toss a grenade after every move
    //   public override void OnTurnStart() => TryToss();  

    // --------------- private helpers --------------------------
    void TryToss()
    {
        Debug.Log("[Perk_GrenadeToss] TryToss called.");

        if (!NetworkManager.Singleton.IsServer)
        {
            Debug.Log("Not server — exiting TryToss");
            return;
        }

        NetworkUnit unit = GetComponentInParent<NetworkUnit>();
        if (unit == null)
        {
            Debug.Log("Missing NetworkUnit component!");
            return;
        }

        // ✅ Check if the owner unlocked the perk
      //  ulong ownerId = GetComponent<NetworkObject>().OwnerClientId;
        ulong ownerId = unit.OwnerClientId;
        if (!PerkSyncManager.Instance.TryGetPlayerId(ownerId, out var playerId) ||
            !PerkSyncManager.Instance.HasPerk(playerId, "grenadeToss"))
        {
            Debug.Log("Unit's owner doesn't have the Grenade Toss perk — skipping logic.");
            return;
        }

        Vector2Int dir = unit.Owner == GamePlayer.Player1 ? Vector2Int.right : Vector2Int.left;
        Vector2Int here = unit.gridPosition.Value;
        Vector2Int landing = here + dir * 2;

        if (!GridManager.Instance.IsValidPosition(landing.x, landing.y))
        {
            Debug.Log("Invalid landing position: " + landing);
            return;
        }

        Cell cell = GridManager.Instance.GetCell(landing.x, landing.y);
        if (cell == null)
        {
            Debug.Log("Landing cell is null.");
            return;
        }

        if (!cell.IsOccupied())
        {
            Debug.Log("Landing cell is not occupied.");
            return;
        }

        NetworkUnit enemy = cell.OccupyingUnit;
        if (enemy.Owner == unit.Owner)
        {
            Debug.Log("Unit in landing cell is NOT an enemy.");
            return;
        }

        Debug.Log("Toss conditions met. Launching toss!");

        //unit.ChangeSpriteClientRpc("Perks/Sprites/Soldier_Throw");
        unit.ChangeSpriteClientRpc(SPR_SOLDIER_TOSS, 0.8f); // timed auto-revert
        Vector3 start = unit.transform.position;
        Vector3 end = GridManager.Instance.GetWorldPosition(landing.x, landing.y);
        unit.PlayArcEffectClientRpc("GrenadeProjectile", "GrenadeExplosion", start, end);

        ApplyGrenadeDamage(landing, unit);
    }

    private void ApplyGrenadeDamage(Vector2Int landing, NetworkUnit ownerUnit)
    {
        if (ownerUnit == null)
        {
            Debug.LogError("ApplyGrenadeDamage: Received a null ownerUnit!");
            return;
        }
        // Damage all enemy units on the landing tile and its 4 neighbors (plus)
        Vector2Int[] area = {
        landing,
        landing + Vector2Int.up,
        landing + Vector2Int.down,
        landing + Vector2Int.left,
        landing + Vector2Int.right
    };

        foreach (var pos in area)
        {
            if (!GridManager.Instance.IsValidPosition(pos.x, pos.y)) continue;
            var cell = GridManager.Instance.GetCell(pos.x, pos.y);
            var target = cell?.OccupyingUnit;

            if (target != null && target.Owner != ownerUnit.Owner)
            {
                if (target.CurrentHP <= 0) continue; // ✅ Prevent double-move glitch from dead unit
                target.TakeDamageServerRpc(2, ownerUnit.gridPosition.Value); // Example: 2 dmg
            }
        }

    }
}
