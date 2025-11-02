// File: _Scripts/Perks/PerkBinder.cs
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public class PerkBinder : NetworkBehaviour
{
    [SerializeField] public UnitType unitType;
    /* synced list (replicates id strings to every client) */
    private readonly NetworkList<FixedString32Bytes> perkIds =
        new NetworkList<FixedString32Bytes>();

    public override void OnNetworkSpawn()
    {
        /* host: the list may already contain ids */
        foreach (var fs in perkIds) Attach(fs);

        /* client: react whenever host adds a new id */
        perkIds.OnListChanged += evt =>
        {
            if (evt.Type == NetworkListEvent<FixedString32Bytes>.EventType.Add)
                Attach(evt.Value);
        };
    }

    /* server -side helper (called while you spawn the unit) */
    /* server helper (called while the unit is still a normal GO) */
    public void AddPerk(string id)
    {
        Debug.Log($"AddPerk called with ID: {id}");
        var fs = new FixedString32Bytes(id);
        perkIds.Add(fs);           // will replicate to clients

        if (IsServer)
        {
            Debug.Log($"Server attaching perk: {id}");
            Attach(fs);
        }
    }

    /* turn id → Type and add the component */
    private void Attach(FixedString32Bytes fs)
    {
        string id = fs.ToString();
        var t = PerkRegistry.GetType(id);
        if (t == null || TryGetComponent(t, out _)) 
        {
            Debug.LogWarning($"[PerkBinder] Skipping {id}: Component type null or already exists");
            return;
        }

        // New! Verify if this unit type is allowed to have this perk
        var def = PerkManager.Instance.GetDefinition(id);
        if (def == null) 
        {
            Debug.LogWarning($"[PerkBinder] Skipping {id}: No perk definition found");
            return;
        }

        if (!def.applicableUnits.Contains(unitType.ToString())) 
        {
            Debug.Log($"[PerkBinder] Skipping {id} for unit type {unitType.ToString()} - not in applicable list: {string.Join(",", def.applicableUnits)}");
            return; // Skip if not allowed
        }

        Debug.Log($"[PerkBinder] Adding {id} to unit type {unitType.ToString()}");
        gameObject.AddComponent(t);
    }
}
