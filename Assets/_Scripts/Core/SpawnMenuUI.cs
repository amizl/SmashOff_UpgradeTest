using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;
using System.Collections;

public class SpawnMenuUI : MonoBehaviour
{
    [Header("Spawn Menu UI")]
    [Header("Bonus Tile Menu")]
    public Button attackTileButton;
    public Button defenseTileButton;
    public Button healingTileButton;
    public Button resourceTileButton;

    [Header("Unit Spawn Menu")]
    [SerializeField] private Button spawnTankButton;
    [SerializeField] private Button spawnJeepButton;
    [SerializeField] private Button spawnSoldierButton;
    [SerializeField] private VerticalLayoutGroup verticalLayoutGroup;
    [SerializeField] private RectTransform tacticsPanelRectTransform;

    private void Start()
    {
        StartCoroutine(AdjustPanelPosition()); // New!

        attackTileButton.onClick.AddListener(() => TryDeployBonusTile(TerrainType.AttackBonus));   // New!
        defenseTileButton.onClick.AddListener(() => TryDeployBonusTile(TerrainType.DefenseBonus)); // New!
        healingTileButton.onClick.AddListener(() => TryDeployBonusTile(TerrainType.Healing));      // New!
        resourceTileButton.onClick.AddListener(() => TryDeployBonusTile(TerrainType.ResourceGen)); // New!
    }
    private void TryDeployBonusTile(TerrainType type) // New!
    {
        Vector2Int selected = GridManager.Instance.GetSelectedCell();
        if (selected.x == -1 || selected.y == -1)
        {
            if (LogControl.Debug_Lvl1)
                Debug.LogWarning("No cell selected.");
            TurnManager.Instance.DisplayLocalMessage("No cell selected.");
            return;
        }

        ulong clientId = NetworkManager.Singleton.LocalClientId;
        NetworkGameManager.Instance.DeployBonusTileServerRpc(selected, type, clientId); // Send to server
    }

    private IEnumerator AdjustPanelPosition()
    {
        yield return null; // Wait one frame so layout updates

        // Adjust the position of the StatusPanel
        tacticsPanelRectTransform.pivot = new Vector2(0, 1); // Set pivot to top left
        tacticsPanelRectTransform.anchorMin = new Vector2(0, 1); // Set anchor to top left
        tacticsPanelRectTransform.anchorMax = new Vector2(0, 1); // Set anchor to top left
        tacticsPanelRectTransform.anchoredPosition = new Vector2(0, 0); // Adjust position

        // If this is NOT the host => we assume it's Player 2
        if (!NetworkManager.Singleton.IsHost)
        {
            verticalLayoutGroup.childAlignment = TextAnchor.UpperRight;
            tacticsPanelRectTransform.pivot = new Vector2(0.5f, 0.5f); // Set pivot to the right
            tacticsPanelRectTransform.anchorMin = new Vector2(1, 0); // Set anchor to the right and bottom
            tacticsPanelRectTransform.anchorMax = new Vector2(1, 1); // Set anchor to the right and top
            tacticsPanelRectTransform.anchoredPosition = new Vector2(-tacticsPanelRectTransform.rect.width / 2, 0); // Adjust position
        }
        else
        {
            verticalLayoutGroup.childAlignment = TextAnchor.UpperLeft;
            tacticsPanelRectTransform.pivot = new Vector2(0.5f, 0.5f); // Set pivot to the left
            tacticsPanelRectTransform.anchorMin = new Vector2(0, 0); // Set anchor to the left and bottom
            tacticsPanelRectTransform.anchorMax = new Vector2(0, 1); // Set anchor to the left and top
            tacticsPanelRectTransform.anchoredPosition = new Vector2(tacticsPanelRectTransform.rect.width / 2, 0); // Adjust position
        }
    }

    private void Awake()
    {
        spawnTankButton.onClick.AddListener(() => SpawnUnit(UnitType.Tank));
        spawnJeepButton.onClick.AddListener(() => SpawnUnit(UnitType.Jeep));
        spawnSoldierButton.onClick.AddListener(() => SpawnUnit(UnitType.Soldier));
    }

    private void SpawnUnit(UnitType type)
    {
        if (LogControl.Debug_Lvl2)
            Debug.Log("ConnectedClients.Count=" + NetworkManager.Singleton.ConnectedClients.Count);

        if (NetworkManager.Singleton.ConnectedClients.Count < 2)
        {
            NetworkGameManager.Instance.MessageBoardTMP.gameObject.SetActive(true);
            NetworkGameManager.Instance.MessageBoardTMP.text = "Waiting for Player 2 to join before starting";

            if (LogControl.Debug_Lvl2)
                Debug.Log("Waiting for Player 2 to join before starting.");

            return; // Prevents Player 1 from starting actions
        }
        NetworkGameManager.Instance.MessageBoardTMP.gameObject.SetActive(false);

        // **NEW: Let all clients request spawn via ServerRpc**
        Vector2Int selectedCell = GridManager.Instance.GetSelectedCell();
        if (selectedCell.x == -1 || selectedCell.y == -1)
        {
            if (LogControl.Debug_Lvl1)
                Debug.LogError("No valid cell selected! Click a cell before spawning.");
            TurnManager.Instance.DisplayLocalMessage("Select a cell before spawning!");
            return;
        }

        ulong ownerClientId = NetworkManager.Singleton.LocalClientId;
        RequestSpawnUnitServerRpc(type, selectedCell, ownerClientId);

        // Unmark the green cell after deploying the unit
        Cell cell = GridManager.Instance.GetCell(selectedCell.x, selectedCell.y);
        if (cell != null)
        {
            cell.HighlightCell(false); // **NEW: Unmark the green cell**
        }
    }

    [ServerRpc]
    private void RequestSpawnUnitServerRpc(UnitType type, Vector2Int cell, ulong clientId)
    {
        if (LogControl.Debug_Lvl2)
            Debug.Log("RequestSpawnUnitServerRpc Selected cell =" + cell + "ClientId=" + clientId + " Unit type=" + type);

        NetworkGameManager.Instance.SpawnUnitServerRpc(type, cell, clientId);
    }

    public void SetSpawnButtonsInteractable(bool state)
    {
        spawnTankButton.interactable = state;
        spawnJeepButton.interactable = state;
        spawnSoldierButton.interactable = state;

        // New! Bonus tile buttons
        attackTileButton.interactable = state;   // New!
        defenseTileButton.interactable = state;  // New!
        healingTileButton.interactable = state;  // New!
        resourceTileButton.interactable = state; // New!
    }
}
