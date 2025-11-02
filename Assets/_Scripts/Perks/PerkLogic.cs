using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Common interface for all perk behaviour scripts.
/// Override only the hooks you need.
/// </summary>
public abstract class PerkLogic : MonoBehaviour
{
    /* Fired by Unit when it successfully attacks another unit (server-side) */
    public virtual void OnAttack(NetworkUnit target) { }

    /* Fired by Unit right after it moves to a new grid cell (server-side) */
    public virtual void OnMove(Vector2Int from, Vector2Int to) { }

    /* Fired by Unit when it takes damage (server-side) */
    public virtual void OnDamaged(NetworkUnit attacker) { }

    // NEW: allows perks to react at the start of their owner’s turn
    public virtual void OnTurnStart() { }              // <- added line
    /* Add more hooks later: OnTurnStart(), OnTurnEnd(), etc. */
}
