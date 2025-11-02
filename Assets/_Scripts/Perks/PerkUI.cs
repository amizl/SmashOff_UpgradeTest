// File: Scripts/Perks/UI/PerkUI.cs
using UnityEngine;                       // New!
using UnityEngine.UI;                    // New!
using TMPro;                             // New!

public class PerkUI : MonoBehaviour
{
    [SerializeField] Image icon;
    [SerializeField] TMP_Text label;

    public void Init(PerkDefinition d)
    {
        icon.sprite = d.icon;
        label.text = d.displayName;
    }
}
