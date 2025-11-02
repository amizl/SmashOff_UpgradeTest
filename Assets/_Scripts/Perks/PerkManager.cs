using System.Collections.Generic;
using UnityEngine;

public class PerkManager : MonoBehaviour
{
    public static PerkManager Instance { get; private set; }

    private PerkDefinition[] dataPerks;
    //    private readonly Dictionary<string, List<PerkDefinition>> activePerks = new();

    // Key: PlayerID → UnitType → List<PerkDefinition>
    private readonly Dictionary<string, Dictionary<string, List<PerkDefinition>>> playerPerks = new(); // New!

    private static readonly List<PerkDefinition> Empty = new();
    private readonly Dictionary<string, PerkDefinition> perkLookup = new(); // ✅
    private readonly List<string> unlockedPerksCache = new(); // New!

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject); // ✅ Keep across scenes

        dataPerks = Resources.LoadAll<PerkDefinition>("Perks");

        if (dataPerks.Length == 0)
        {
            Debug.LogWarning("[PerkManager] No perks found in Resources/Perks!");
            return;
        }

        foreach (var def in dataPerks)
        {
            perkLookup[def.perkId] = def;
            PerkRegistry.Register(def);
            Debug.Log($"[PerkManager] Registered {def.perkId}");
        }
    }



    public PerkDefinition GetDefinition(string perkId)
    {
        perkLookup.TryGetValue(perkId, out var def);
        return def;
    }

    public List<PerkDefinition> GetActivePerks(string playerId, string unitType)
    {
        Debug.Log($"[DEBUG] GetActivePerks called for playerId={playerId}, unitType={unitType} at {Time.time}"); // New!

        if (playerPerks.TryGetValue(playerId, out var unitMap) &&
            unitMap.TryGetValue(unitType, out var list))
        {
            return list;
        }

        return Empty;
    }

    public void RegisterPerk(string unitType, string perkId, string playerId)
    {
        Debug.Log($"[DEBUG] RegisterPerk called for playerId={playerId}, unitType={unitType}, perkId={perkId} at {Time.time}"); // New!

        if (!perkLookup.TryGetValue(perkId, out var def))
        {
            Debug.LogWarning($"[PerkManager] Unknown perkId: {perkId}");
            return;
        }

        if (!playerPerks.TryGetValue(playerId, out var unitMap))
        {
            unitMap = new Dictionary<string, List<PerkDefinition>>(); // ✅ New!
            playerPerks[playerId] = unitMap; // ✅ New!
        }

        if (!unitMap.TryGetValue(unitType, out var list))
        {
            list = new List<PerkDefinition>(); // ✅ New!
            unitMap[unitType] = list; // ✅ New!
        }

        if (!list.Contains(def))
            list.Add(def);

        Debug.Log($"[PerkManager] Registered perk {perkId} for unit {unitType} and player {playerId}");
    }
    // New! Check if a player has unlocked a perk for a unit type
    public bool IsPerkUnlockedForPlayer(string unitType, GamePlayer owner) // New!
    {
        string playerId = owner.ToString(); // "Player1" or "Player2" // New!

        if (playerPerks.TryGetValue(playerId, out var unitMap) &&
            unitMap.TryGetValue(unitType, out var list))
        {
            return list != null && list.Count > 0;
        }

        return false;
    }
    // File: _Scripts/Perks/PerkManager.cs
    public List<string> UnlockedPerkIds  // New!
    {
        get
        {
            var ids = new List<string>();
            // flatten every PerkDefinition.perkId you’ve ever registered for this player
            foreach (var unitMap in playerPerks.Values)
            {
                foreach (var list in unitMap.Values)
                {
                    foreach (var def in list)
                    {
                        if (!ids.Contains(def.perkId))
                            ids.Add(def.perkId);
                    }
                }
            }
            return ids;
        }
    }
    public List<string> GetUnlockedPerkIdsForPlayer(string playerId) // New!
    {
        List<string> result = new();
        if (playerPerks.TryGetValue(playerId, out var unitMap))
        {
            foreach (var kvp in unitMap)
            {
                foreach (var perk in kvp.Value)
                {
                    if (!result.Contains(perk.perkId))
                        result.Add(perk.perkId);
                }
            }
        }
        return result;
    }
    // for testing purposes only
    public void ClearAllPerksForPlayer(string playerId) // New!
    {
        if (playerPerks.ContainsKey(playerId))
        {
            playerPerks[playerId].Clear();
            Debug.Log($"[PerkManager] Cleared all perks for player {playerId}");
        }
    }
    // Add to PerkManager.cs
    public void ClearUnlockedPerksCache() // New!
    {
        unlockedPerksCache.Clear(); // Make sure this is your list of perks
    }
    public List<string> GetAllPerkIds()
    {
        return new List<string>(perkLookup.Keys);
    }

}