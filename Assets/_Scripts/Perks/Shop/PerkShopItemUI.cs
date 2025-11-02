// File: _Scripts/UI/PerkShopItemUI.cs
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PerkShopItemUI : MonoBehaviour
{
    [SerializeField] TMP_Text nameText;
    [SerializeField] TMP_Text costText;
    [SerializeField] Image iconImage;
    [SerializeField] internal Button unlockButton;
    [SerializeField] GameObject unlockedLabel; // Assigned in Inspector

    private string perkId;
    private int cost = 11; // Flat cost for now

    public void Init(PerkDefinition def, bool isUnlocked, System.Action<string> onClick)
    {
        perkId = def.perkId;

        nameText.text = def.displayName;
        iconImage.sprite = def.icon;

        unlockButton.onClick.RemoveAllListeners();
        unlockButton.onClick.AddListener(() => onClick?.Invoke(perkId));

        if (isUnlocked)
        {
            unlockButton.gameObject.SetActive(false);
            costText.gameObject.SetActive(false); // ✅ Hide price
            unlockedLabel.SetActive(true);
            MarkAsUnlocked(); 
        }
        else
        {
            unlockButton.gameObject.SetActive(true);
            costText.gameObject.SetActive(true);
            costText.text = $"GEMS: {cost}";
            unlockedLabel.SetActive(false);
        }
    }

    public void ShowUnlockButton()
    {
        unlockButton.gameObject.SetActive(true);
        costText.gameObject.SetActive(true);
        unlockedLabel.SetActive(false);
    }
    public void MarkAsUnlocked() // New!
    {
        unlockButton.gameObject.SetActive(false);
        costText.gameObject.SetActive(false); // Optional: hide cost text too
        unlockedLabel.SetActive(true);
    }
}
