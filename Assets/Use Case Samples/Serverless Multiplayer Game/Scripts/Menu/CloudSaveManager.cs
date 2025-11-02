using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using UnityEngine;
using System.Linq; 

namespace Unity.Services.Samples.ServerlessMultiplayerGame
{
    [DisallowMultipleComponent]
    public class CloudSaveManager : MonoBehaviour
    {
        public static List<string> GetUnlockedPerks() => unlockedPerks;
        private static List<string> unlockedPerks = new List<string>(); // More explicit and safer


        public static string PlayerId => AuthenticationService.Instance.PlayerId;

        public bool HasPlayerName => !string.IsNullOrEmpty(m_PlayerStats.playerName);

        const string k_PlayerStatsKey = "MULTIPLAYER_GAME_PLAYER_STATS";

        const int k_MaxHighScores = 3;

        public static CloudSaveManager instance { get; private set; }

        public PlayerStats playerStats => m_PlayerStats;
        PlayerStats m_PlayerStats;

        public string playerName => m_PlayerStats.playerName ?? "";
      
        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this);
            }
            else
            {
                instance = this;
            }
        }

        public async Task LoadAndCacheData()
        {
            try
            {
                var savedData = await CloudSaveService.Instance.Data.Player.LoadAllAsync();

                if (this == null) return;

                if (savedData.TryGetValue(k_PlayerStatsKey, out var playerStatsItem))
                {
                    string json = playerStatsItem.Value.GetAsString();
                    m_PlayerStats = JsonUtility.FromJson<PlayerStats>(json);

                    if (string.IsNullOrEmpty(m_PlayerStats.playerName))
                    {
              //          Debug.LogWarning("Loaded player stats have EMPTY playerName!");
                    }
                    else
                    {
            //            Debug.Log($"Loaded player name: {m_PlayerStats.playerName}");
                    }
                }
                else
                {
                    m_PlayerStats = default;
                    Debug.LogWarning("No player stats found in Cloud Save.");
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public async Task UpdatePlayerStats(GameResultsData results)
        {
            var playerId = CloudSaveManager.PlayerId;

            UpdateWinCount(playerId, results);

            var currentGameScore = GetPlayerScore(playerId, results);

            UpdateHighScores(currentGameScore);

            m_PlayerStats.gameCount++;

            await SavePlayerStats();
        }

        void UpdateWinCount(string playerId, GameResultsData results)
        {
            var didWin = results.winnerPlayerId == playerId;
            if (didWin)
            {
                m_PlayerStats.winCount++;
            }
        }

        int GetPlayerScore(string playerId, GameResultsData results)
        {
            foreach (var playerScore in results.playerScoreData)
            {
                if (playerScore.playerId == playerId)
                {
                    return playerScore.score;
                }
            }

            return 0;
        }

        void UpdateHighScores(int currentGameScore)
        {
            if (m_PlayerStats.highScores is null)
            {
                m_PlayerStats.highScores = new List<int>();
            }

            m_PlayerStats.highScores.Add(currentGameScore);
            m_PlayerStats.highScores.Sort();
            m_PlayerStats.highScores.Reverse();
            while (m_PlayerStats.highScores.Count > k_MaxHighScores)
            {
                m_PlayerStats.highScores.RemoveAt(k_MaxHighScores);
            }
        }

        async Task SavePlayerStats()
        {
            try
            {
                var data = new Dictionary<string, object>();
                data[k_PlayerStatsKey] = JsonUtility.ToJson(m_PlayerStats);

                Debug.Log($"Saving updated player stats: {data[k_PlayerStatsKey]}");

                await SaveUpdatedData(data);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        static async Task SaveUpdatedData(Dictionary<string, object> data)
        {
            try
            {
                await CloudSaveService.Instance.Data.Player.SaveAsync(data);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public async Task SavePlayerNameAsync(string name)
        {
            if (!MenuSceneManager.FirstTimePlayerTesting)
            {
                if (Application.isEditor)
                {
                    Debug.Log("[CloudSaveManager] Skip saving in Editor.");
                    return;
                }
                if (string.IsNullOrEmpty(name))
                {
                    Debug.LogWarning("[CloudSaveManager] Tried to save empty player name.");
                    return;
                }
            }

            var stats = m_PlayerStats;
            stats.playerName = name.Trim();
            m_PlayerStats = stats;

            var data = new Dictionary<string, object>
            {
                [k_PlayerStatsKey] = JsonUtility.ToJson(m_PlayerStats)
            };

            await CloudSaveService.Instance.Data.Player.SaveAsync(data);
            Debug.Log($"[CloudSaveManager] Player name '{name}' saved successfully.");
        }
        public static async Task MarkPerkUnlocked(string perkId)
        {
            if (unlockedPerks == null || unlockedPerks.Count == 0) // New!
                await LoadUnlockedPerks();                          // New!

            if (unlockedPerks == null)
                unlockedPerks = new List<string>();

            //  Remove the ForceDeleteAsync — it's not available on Player Data
            string key = $"perk_{perkId}_unlocked";
            await CloudSaveService.Instance.Data.Player.SaveAsync(
                new Dictionary<string, object> { { key, true } }
            );

            if (!unlockedPerks.Contains(perkId))
            {
                unlockedPerks.Add(perkId);
                string updated = string.Join(",", unlockedPerks);

                //  Use object not string to match Cloud Save's SaveAsync
                await CloudSaveService.Instance.Data.Player.SaveAsync(
                    new Dictionary<string, object> { { "unlockedPerks", updated } }
                );

                Debug.Log($"AMI*** Saved updated unlocked perks: {updated}");
            }
        }


        //public static async Task<bool> IsPerkUnlocked(string perkId)
        //{
        //    string key = $"perk_{perkId}_unlocked";

        //    var result = await Unity.Services.CloudSave.CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { key });

        //    return result.TryGetValue(key, out var val) && val.Value != null && val.Value.GetAsString() == "true"; 
        //}
        public static async Task<bool> IsPerkUnlocked(string perkId)
        {
            if (unlockedPerks == null || unlockedPerks.Count == 0)
            {
                var data = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { "unlockedPerks" });
                if (data.TryGetValue("unlockedPerks", out var value))
                {
                    //unlockedPerks = value.Value.ToString().Split(',').ToList();
                    // NEW!
                    string csv = value.Value.GetAsString();              // New!
                    unlockedPerks = csv.Split(',').ToList();             // New!
                    Debug.Log($"[CloudSaveManager] Refetched unlockedPerks: {value}");
                }
                else
                {
                    unlockedPerks = new List<string>();
                }
            }

            return unlockedPerks.Contains(perkId);
        }
        public static async Task ClearAllPerks(List<string> allPerkIds) // parameter kept for API-compat
        {
            // Remove from local PlayerPrefs
            if (PlayerPrefs.HasKey("UnlockedPerks"))
                PlayerPrefs.DeleteKey("UnlockedPerks");

            // Delete the single CSV key from Cloud Save
            await CloudSaveService.Instance.Data.Player.DeleteAsync("unlockedPerks");   // New!

            // Reset in-memory cache
            unlockedPerks.Clear();                                                      // New!

            Debug.LogWarning("[CloudSave] Cleared all unlocked perks (CSV key only)."); // New!
        }

        //public static void ClearAllPerks()
        //{
        //    if (PlayerPrefs.HasKey("UnlockedPerks"))
        //        PlayerPrefs.DeleteKey("UnlockedPerks");
        //    Debug.LogWarning("[CloudSave] Cleared all unlocked perks from local save.");
        //}
        public static async Task LoadUnlockedPerks()
        {
            var data = await CloudSaveService.Instance.Data.Player
                                                 .LoadAsync(new HashSet<string> { "unlockedPerks" });

            if (data.TryGetValue("unlockedPerks", out var item))
            {
                // ✅ Get the real string value that was stored, NOT the JsonObject name
                string csv = item.Value?.GetAsString();   // <-- change is here!

                if (!string.IsNullOrWhiteSpace(csv))
                {
                    unlockedPerks = csv.Split(',')
                                       .Where(s => !string.IsNullOrWhiteSpace(s))
                                       .Distinct()
                                       .ToList();
                    Debug.Log($"[CloudSaveManager] Loaded unlocked perks: {csv}");
                }
                else
                {
                    unlockedPerks = new List<string>();
                    Debug.Log("[CloudSaveManager] unlockedPerks value was empty.");
                }
            }
            else
            {
                unlockedPerks = new List<string>();
                Debug.Log("[CloudSaveManager] No unlockedPerks key found.");
            }
        }

        public static string DebugUnlockedPerksCSV() // New! Debug helper
        {
            return unlockedPerks == null ? "NULL" : string.Join(",", unlockedPerks);
        }
        public static async Task<List<string>> GetUnlockedPerksAsync()
        {
            if (unlockedPerks == null || unlockedPerks.Count == 0)
            {
                await LoadUnlockedPerks(); // Make sure it's loaded
            }

            return new List<string>(unlockedPerks); // New! return a copy, not the live list
        }


        void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }
    }
}
