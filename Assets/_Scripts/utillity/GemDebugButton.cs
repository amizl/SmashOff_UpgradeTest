using Unity.Services.CloudSave;
using UnityEngine;
using UnityEngine.UI;

public class DebugGemButton : MonoBehaviour
{
    [SerializeField] private Button button;

    private void Start()
    {
        button.onClick.AddListener(AddTestGems);
    }

    private void AddTestGems()
    {

        PrintAllCloudSaveData();
        GemManager.Instance.AddGems(100); //  Your actual system
        Debug.Log("[DebugGemButton] Added 100 gems");
    }

    [ContextMenu("Print All Cloud Save Data")]
    public async void PrintAllCloudSaveData()
    {
        var data = await CloudSaveService.Instance.Data.Player.LoadAllAsync();

        if (data.Count == 0)
        {
            Debug.Log("📭 No data found in Cloud Save.");
            return;
        }

        Debug.Log("🗂️ Cloud Save contents:");

        foreach (var item in data)
        {
            Debug.Log($"📝 {item.Key}: {item.Value.Value}");
        }
    }
}
