// New! File: _Scripts/Perks/GemManager.cs
using UnityEngine;
using Unity.Services.CloudSave;
using System.Threading.Tasks;
using System.Collections.Generic;  // New!
public class GemManager : MonoBehaviour
{
    public static GemManager Instance { get; private set; }

    private const string GEM_KEY = "playerGems";  // CloudSave key
    [SerializeField]  // Optional: for debugging in the inspector
    int currentGems = 100;

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public async Task LoadGemsFromCloud()
    {
        var data = await CloudSaveService.Instance.Data.LoadAsync(new HashSet<string> { GEM_KEY });

        if (data.TryGetValue(GEM_KEY, out var gemStr) && int.TryParse(gemStr, out var value))
        {
            currentGems = value;
        }
        else
        {
            currentGems = 0;
            await SaveGemsToCloud();
        }
    }

    public async Task SaveGemsToCloud()
    {
        await CloudSaveService.Instance.Data.ForceSaveAsync(new Dictionary<string, object>
        {
            { GEM_KEY, currentGems }
        });
    }

    public int GetCurrentGems() => currentGems;

    public async Task AddGems(int amount)
    {
        currentGems += amount;
        await SaveGemsToCloud();
    }

    public async Task<bool> SpendGems(int amount)
    {
        if (currentGems < amount)
            return false;

        currentGems -= amount;
        await SaveGemsToCloud();
        return true;
    }
}
