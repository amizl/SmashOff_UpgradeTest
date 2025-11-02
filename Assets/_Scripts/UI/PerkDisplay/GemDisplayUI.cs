// New! File: _Scripts/UI/PerkDisplay/GemDisplayUI.cs
using TMPro;
using UnityEngine;

public class GemDisplayUI : MonoBehaviour
{
    [SerializeField] private TMP_Text gemText; // Assign in inspector

    private void Start()
    {
        UpdateDisplay(GemManager.Instance.GetCurrentGems());
    }

    private void OnEnable()
    {
        InvokeRepeating(nameof(Refresh), 1f, 2f); // Refresh every 2s
    }

    private void OnDisable()
    {
        CancelInvoke(nameof(Refresh));
    }

    void Refresh()
    {
        if (GemManager.Instance != null)
            UpdateDisplay(GemManager.Instance.GetCurrentGems());
    }

    void UpdateDisplay(int count)
    {
        gemText.text = $"Gems: {count}";
    }
}
