using System.Collections;
using System.Collections.Generic;                      // New!
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.CloudSave;
using Unity.Services.Samples.ServerlessMultiplayerGame;
using UnityEngine;
using UnityEngine.UI;

public class PerkDebugResetButton : MonoBehaviour
{
    [SerializeField] public Button unlockButton; // Make it public so other scripts can access it  
    [SerializeField] private Button resetButton; // Assign this in the Inspector!  

    private void Start()
    {
        if (resetButton != null)
            resetButton.onClick.AddListener(ClearPerks);
        else
            Debug.LogWarning("[PerkDebug] No button assigned!");
    }

    public async void ClearPerks()
    {
        // 0) Flush any in-match cache  
        PerkSyncManager.Instance?.ClearAll();

        //---------------------------  
        // 1) Fetch ALL player keys  
        //---------------------------  
        var allKeys = await CloudSaveService.Instance.Data.Player.ListAllKeysAsync(); // Correct method name  

        //---------------------------  
        // 2) Pick only perk-related keys  
        //---------------------------  
        var keysToDelete = new List<string>();

        foreach (var item in allKeys)
        {
            string k = item.Key;
            if (k == "unlockedPerks" || // legacy blob  
                k.StartsWith("perk_") || // one-per-perk  
                k == "weeklyPerkSet") // shop cache  
            {
                keysToDelete.Add(k);
            }
        }

        //---------------------------  
        // 3) Delete them (SDK safe)  
        //---------------------------  
        foreach (var k in keysToDelete) // per-key to avoid overload issue  
            await CloudSaveService.Instance.Data.Player.DeleteAsync(k);

        Debug.Log($"[PerkDebug] Deleted {keysToDelete.Count} perk keys in Cloud Save");

        //---------------------------  
        // 4) Wipe local caches  
        //---------------------------  
        string pid = CloudSaveManager.PlayerId;
        PerkManager.Instance.ClearAllPerksForPlayer(pid);
        PerkManager.Instance.ClearUnlockedPerksCache();

        //---------------------------  
        // 5) Tell an active match (if any)  
        //---------------------------  
        if (NetworkManager.Singleton && NetworkManager.Singleton.IsListening)
        {
            if (NetworkManager.Singleton.IsServer)
                PerkSyncManager.Instance.ServerSetHostPerks(new List<string>());
            else
                PerkSyncManager.Instance.ReportUnlockedPerksServerRpc("");
        }

        //---------------------------  
        // 6) Re-pull Cloud Save and refresh UI  
        //---------------------------  
        await CloudSaveManager.instance.LoadAndCacheData();
        await WeeklyPerkManager.RegisterUnlockedPerksForPlayer(pid);

        foreach (var item in Object.FindObjectsByType<PerkShopItemUI>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
            item.ShowUnlockButton();
    }
}
