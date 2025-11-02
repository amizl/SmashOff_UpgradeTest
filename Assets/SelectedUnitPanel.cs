using UnityEngine;
using UnityEngine.UI;          // ADDED
using TMPro;                   // ADDED

public class SelectedUnitPanel : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Button perksToggleButton;
    private UnityEngine.UI.Button PerkBtn =>                            
    (perksToggleButton != null) ? perksToggleButton : perkToggleButton; 

    public bool isVisible { get; private set; }
    public static SelectedUnitPanel Instance { get; private set; }

    [SerializeField] private CanvasGroup group;

    // ===== ADDED: UI + state =====
    [Header("Perks Toggle (optional)")]
    [SerializeField] private Button perkToggleButton;   // assign in Inspector
    [SerializeField] private TMP_Text perkToggleLabel;  // assign in Inspector
    private NetworkUnit currentUnit;                    // track selected unit
    // ==============================
    [SerializeField] private TMP_Text ownerStatusLabel; // assign "Owner(TMP)" in Inspector

    [SerializeField] private RawImage UnitIcon; // assign "UnitRawImageIcon" in Inspector
    [SerializeField] private TMP_Text SelectedUnitHP; // assign "HP_power_Text (TMP)" in Inspector
    [SerializeField] private TMP_Text SelectedUnitAttack; // assign "Attack_power_Text (TMP)" in Inspector
    [SerializeField] private TMP_Text SelectedUnitDefense; // assign "Defense_power_Text (TMP)" in Inspector
    private void Awake()
    {
        Instance = this;
        if (!group)
            group = GetComponent<CanvasGroup>()
                 ?? gameObject.AddComponent<CanvasGroup>(); // auto add/link

        // ADDED: wire button if present
        if (perkToggleButton)
            perkToggleButton.onClick.AddListener(OnClick_TogglePerks);

        if (!perkToggleButton && perksToggleButton)                            
            perksToggleButton.onClick.AddListener(OnClick_TogglePerks);        

        Hide();
    }

    public void Show(NetworkUnit unit)
    {
        // swap subscriptions when switching units
        if (currentUnit != null)
        {
            currentUnit.perksEnabled.OnValueChanged -= OnPerksChanged;
            currentUnit.StatsChanged -= RefreshStatsUI;  
        }

        currentUnit = unit;

        if (currentUnit != null)
        {
            currentUnit.StatsChanged += RefreshStatsUI; 
            currentUnit.perksEnabled.OnValueChanged += OnPerksChanged;
            UpdatePerkLabel(currentUnit.perksEnabled.Value);

            ulong localId = Unity.Netcode.NetworkManager.Singleton.LocalClientId;
            if (ownerStatusLabel)                                                          
                ownerStatusLabel.text = (currentUnit.OwnerClientId == localId)             
                    ? "Your Unit"                                                          
                    : "Enemy Unit"; 
            if (perksToggleButton)                                                         
                perksToggleButton.interactable = (currentUnit.OwnerClientId == localId);   
            if (perkToggleButton)                                                          
                perkToggleButton.interactable = (currentUnit.OwnerClientId == localId);

            SpriteRenderer icon = currentUnit.GetComponentInChildren<SpriteRenderer>();

            if (icon != null)
            {
                UnitIcon.texture = icon.sprite.texture;
                UnitIcon.color = icon.color;
            }
            //// Bar info and unit stats :
            //// New! HP uses synced netvar for max
            //if (SelectedUnitHP) SelectedUnitHP.text = $"HP: {currentUnit.currentHP.Value}/{currentUnit.MaxHPNet}";

            //// New! Attack stays base + bonus (your AttackPower property is kept in sync)
            ////if (SelectedUnitAttack) SelectedUnitAttack.text = $"Atk: {currentUnit.AttackPower}+{currentUnit.attackBonus}";
            //if (SelectedUnitAttack) SelectedUnitAttack.text = $"Atk: {currentUnit.AttackPower}\n+{currentUnit.attackBonus} atk bonus";

            //// New! Defense shows real mitigation (= stacks * per-stack bonus) and how it’s built
            //if (SelectedUnitDefense)
            //{
            //    int def = currentUnit.TotalDefenseMitigation; // stacks * per-stack
            //    SelectedUnitDefense.text =
            //        $"Def: blocks {def}*\n1 dmg always";
            //}
            
            RefreshStatsUI();
        }
        else
        {
            if (perksToggleButton) perksToggleButton.interactable = false;                 
            if (perkToggleButton) perkToggleButton.interactable = false;
            if (ownerStatusLabel) ownerStatusLabel.text = "";
        }

        // ==========================================================

        isVisible = true;
        gameObject.SetActive(true);
        if (group)
        {
            group.alpha = 1f;
            group.blocksRaycasts = true;
            group.interactable = true;
        }
        // (store 'unit' later for details; unused for now)
    }

    public void Hide()
    {
        if (perkToggleButton) perkToggleButton.interactable = false; 
        if (ownerStatusLabel) ownerStatusLabel.text = "";
        // ADDED: clean up subscription
        if (currentUnit != null)
        {
            currentUnit.perksEnabled.OnValueChanged -= OnPerksChanged;
            currentUnit.StatsChanged -= RefreshStatsUI; // New!
            currentUnit = null;
        }

        if (perksToggleButton) perksToggleButton.interactable = false; 

        isVisible = false;
        if (group)
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }
        gameObject.SetActive(false);
    }

    public void SetSide(bool isLeft)
    {
        RectTransform rt = GetComponent<RectTransform>();
        if (!rt) return;

        if (isLeft)
        {
            // Anchor + pivot to middle left
            rt.anchorMin = new Vector2(0, 0.5f);
            rt.anchorMax = new Vector2(0, 0.5f);
            rt.pivot = new Vector2(0, 0.5f);
            rt.anchoredPosition = new Vector2(5, -50);  // small offset from left
        }
        else
        {
            // Anchor + pivot to middle right
            rt.anchorMin = new Vector2(1, 0.5f);
            rt.anchorMax = new Vector2(1, 0.5f);
            rt.pivot = new Vector2(1, 0.5f);
            rt.anchoredPosition = new Vector2(-5, -50); // small offset from right
        }
    }

    // ===== ADDED: handlers for perks toggle =====
    private void OnPerksChanged(bool oldVal, bool newVal) => UpdatePerkLabel(newVal);

    private void UpdatePerkLabel(bool enabled)
    {
        if (perkToggleLabel)
            perkToggleLabel.text = enabled ? "Deactivate Perk" : "Activate Perk";
    }

    public void OnClick_TogglePerks()
    {
        if (currentUnit == null) return;
        // only allow owner to toggle
        ulong localId = Unity.Netcode.NetworkManager.Singleton.LocalClientId;
        if (currentUnit.OwnerClientId != localId) return;

        bool next = !currentUnit.perksEnabled.Value;

        currentUnit.SetPerksEnabledServerRpc(next);   // server-authoritative flip
        currentUnit.ApplyEntrenchedDefenseServer(true == next);     // New! add/remove the +1, server-safe
        // label updates via OnPerksChanged
    }
    // ============================================

    // New! Centralized refresh used by events
    private void RefreshStatsUI() // New!
    {
        if (currentUnit == null) return;

        // HP
        if (SelectedUnitHP)
            SelectedUnitHP.text = $"HP: {currentUnit.currentHP.Value}/{currentUnit.MaxHPNet}";

        // ATK (short note for per-tile gain)
        if (SelectedUnitAttack)
            SelectedUnitAttack.text = $"Atk: {currentUnit.AttackPower} \n(+{currentUnit.attackBonus} bonus)";

        // DEF (two-line, compact)
        if (SelectedUnitDefense)
        {
            int def = currentUnit.TotalDefenseMitigation;
            SelectedUnitDefense.text = $"Def: {def}*\n*1 dmg min";
        }
    }
    private void OnDestroy()
    {
        if (currentUnit != null)
        {
            currentUnit.perksEnabled.OnValueChanged -= OnPerksChanged;
            currentUnit.StatsChanged -= RefreshStatsUI;
        }
    }
    public void OnUnitClicked(NetworkUnit unit) // New!
    {
        if (unit == null) return;

        if (!isVisible)                 // panel closed -> open
        {
            Show(unit);
            return;
        }

        if (currentUnit == unit)        // clicked the SAME unit -> close
        {
            Hide();
        }
        else                            // clicked a DIFFERENT unit -> switch
        {
            Show(unit);
        }
    }

}
