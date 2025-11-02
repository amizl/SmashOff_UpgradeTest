using System;
using System.Collections.Generic;
using System.Linq;         
using Unity.Services.CloudSave;
using Unity.Services.Samples.ServerlessMultiplayerGame;
using UnityEngine;
using System.Threading.Tasks;
public static class WeeklyPerkManager
{
    private const string LastResetKey = "lastPerkResetDate";
    private const string WeeklySetKey = "weeklyPerkSet";

    private static List<string> cachedPerks = new(); // Keep it in memory
    public static bool IsReady { get; private set; } = false; // Fixed
    public static async void Init()
    {
        IsReady = false;
        var data = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string>
        {
            LastResetKey, WeeklySetKey
        });
        string lastReset = data.TryGetValue(LastResetKey, out var resetVal) ? resetVal.ToString() : "";
        string today = DateTime.UtcNow.ToString("yyyy-MM-dd");

        if (lastReset == today && data.TryGetValue(WeeklySetKey, out var cachedItem))
        {
            string cachedJson = cachedItem.ToString(); // Convert Item to string
            cachedPerks = JsonUtility.FromJson<StringList>(cachedJson).items;
        }
        else
        {
            GenerateNewWeeklySet();
            await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object>
            {
                { LastResetKey, today },
                { WeeklySetKey, JsonUtility.ToJson(new StringList { items = cachedPerks }) }
            });
        }
        IsReady = true; // Now safe to open shop
    }

    public static List<string> GetWeeklyPerkSet() => cachedPerks;

    private static void GenerateNewWeeklySet()
    {
        var all = new List<string> { "grenadeToss", "driveByShooting", "tankentrenched" };  // Just working ones for now
        Shuffle(all); // Optional: add extension or sort

        cachedPerks = all.GetRange(0, Math.Min(3, all.Count)); // Pick 3 for now
    }
    private static System.Random rng = new(); // Add once

    private static void Shuffle<T>(IList<T> list)
    {
        int n = list.Count;
        while (n > 1)
        {
            n--;
            int k = rng.Next(n + 1);
            (list[k], list[n]) = (list[n], list[k]);
        }
    }
    public static async Task RegisterUnlockedPerksForPlayer(string playerId)
    {
        Debug.Log($"[DEBUG-WEEKLY] CachedPerks = {string.Join(",", cachedPerks)}"); // New!

        Debug.Log($"[DEBUG-WEEKLY] RegisterUnlockedPerksForPlayer called with PlayerId: {playerId}"); // New!

        Debug.Log($"[WeeklyPerkManager] Cached perks count: {cachedPerks.Count}");
        foreach (var perkId in cachedPerks)
        {
            bool unlocked = await CloudSaveManager.IsPerkUnlocked(perkId);
            Debug.Log($"  → Perk {perkId} unlocked: {unlocked}");
            if (!unlocked) continue;

            var def = PerkManager.Instance.GetDefinition(perkId);
            if (def == null) continue;

            foreach (var unitType in def.applicableUnits)
                PerkManager.Instance.RegisterPerk(unitType, perkId, playerId); // ✅ Fixed param order
        }
    }
    public static async Task CacheWeeklyPerks() // New!
    {
        IsReady = false;

        var data = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string>
    {
        LastResetKey, WeeklySetKey
    });

        string today = DateTime.UtcNow.ToString("yyyy-MM-dd");

        if (data.TryGetValue(LastResetKey, out var resetVal) && resetVal.ToString() == today &&
            data.TryGetValue(WeeklySetKey, out var cachedItem))
        {
            string cachedJson = cachedItem.ToString();
            cachedPerks = JsonUtility.FromJson<StringList>(cachedJson).items;
        }
        else
        {
            GenerateNewWeeklySet();
            await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object>
        {
            { LastResetKey, today },
            { WeeklySetKey, JsonUtility.ToJson(new StringList { items = cachedPerks }) }
        });
        }

        Debug.Log($"[DEBUG] Cached weekly perks: {string.Join(",", cachedPerks)}"); // Optional
        IsReady = true;
    }

    [Serializable]
    private class StringList
    {
        public List<string> items = new();
    }
}
