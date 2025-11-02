using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using Unity.Netcode;
using Unity.Services.Samples.ServerlessMultiplayerGame;
using UnityEngine;

public class PerkShopPanel : MonoBehaviour
{
    [SerializeField] private Transform contentRoot;     // Assign: ScrollView/Content
    [SerializeField] private GameObject itemPrefab;     // Assign: PerkShopItem prefab
    [SerializeField] private TMP_Text gemText;          // Assign: GEMS: 216 (top bar)

    public async void OnEnable()
    {
        Debug.Log("[PerkShopPanel] OnEnable called");
        await CloudSaveManager.LoadUnlockedPerks();                                      // New!
        List<string> availablePerks = WeeklyPerkManager.GetWeeklyPerkSet();
        Debug.Log("[PerkShopPanel] Loaded perks: " + string.Join(", ", availablePerks));
        await RefreshShop(availablePerks);
    }

    private async Task RefreshShop(List<string> perkIds)
    {
        var unlockedPerks = await CloudSaveManager.GetUnlockedPerksAsync()               // New!
                            ?? new List<string>();                                       // New!

        foreach (Transform child in contentRoot)
            Destroy(child.gameObject);

        Debug.Log("[PerkShopPanel] Currently unlocked perks: " + string.Join(",", unlockedPerks));

        foreach (var perkId in perkIds)
        {
            var def = PerkManager.Instance.GetDefinition(perkId);
            if (def == null)
            {
                Debug.LogWarning($"[PerkShopPanel] Missing PerkDefinition for: {perkId}");
                continue;
            }

            bool unlocked = unlockedPerks.Contains(perkId);

            var go = Instantiate(itemPrefab, contentRoot);
            var item = go.GetComponent<PerkShopItemUI>();
            var capturedItem = item;
            item.Init(def, unlocked, (pid) => TryUnlockPerk(pid, capturedItem));
        }

        UpdateGemText();
    }

    private void UpdateGemText()
    {
        if (gemText != null)
            gemText.text = $"GEMS: {GemManager.Instance.GetCurrentGems()}";
    }

    private async void TryUnlockPerk(string perkId, PerkShopItemUI itemUI)
    {
        const int cost = 11;
        bool success = await GemManager.Instance.SpendGems(cost);
        if (!success) return;

        await CloudSaveManager.MarkPerkUnlocked(perkId);                                  // New!

        string playerId = CloudSaveManager.PlayerId;                                      // New!
        foreach (var unitType in PerkManager.Instance.GetDefinition(perkId).applicableUnits)
            PerkManager.Instance.RegisterPerk(unitType, perkId, playerId);                // New!

        // If netcode is active (only in match), notify host; otherwise nothing to send.   // New!
        if (PerkSyncManager.Instance != null &&
            NetworkManager.Singleton != null &&
            NetworkManager.Singleton.IsListening)
        {
            var updatedPerks = PerkManager.Instance.GetUnlockedPerkIdsForPlayer(playerId);
            string packed = string.Join(",", updatedPerks);

            if (NetworkManager.Singleton.IsServer)
                PerkSyncManager.Instance.ServerSetHostPerks(updatedPerks);               // New!
            else
                PerkSyncManager.Instance.ReportUnlockedPerksServerRpc(packed);           // New!
        }

        itemUI.MarkAsUnlocked();                                                         // New!
        UpdateGemText();                                                                 // New!
    }
}
