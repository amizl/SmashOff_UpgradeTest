using System;
using System.Collections;
using System.Collections.Generic; // Needed for List<string>
using System.Linq;
using System.Threading.Tasks;                 // New!
using TMPro;
using Unity.Multiplayer.Playmode;
using Unity.Netcode;
using Unity.Services.Authentication;          // (kept; not used directly, safe)
using Unity.Services.Samples.ServerlessMultiplayerGame;
using UnityEngine;
using UnityEngine.SceneManagement;

public class NetworkGameManager : NetworkBehaviour
{
    public static NetworkGameManager Instance { get; private set; }

    [SerializeField] private GameObject CellsDirectory;           // Holds all grid cells
    [SerializeField] private GameObject UnitsDirectory;           // Holds all units parent
    [SerializeField] private GameObject[] unitPrefabs;            // Tank, Jeep, Soldier prefabs
    [SerializeField] private GameObject lobbyRoomPanel;
    [SerializeField] private GameObject gameUI;
    [SerializeField] public TextMeshProUGUI MessageBoardTMP;

    [SerializeField] private GameObject spawnUiRoot;              // New! Gate this UI until perks ready

    private void Awake()
    {
        Instance = this;                                          // New! no destroy; scene-scoped
        PerkSyncManager.Instance?.ClearAll();                     // New! pre-flight reset every SmashOff load

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)        // New!
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientLeft;          // New!
    }

    private void Start()
    {
        // Register the event to detect new connections
        NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;

        // Hide waiting text for this client on load
        if (MessageBoardTMP != null)
        {
            MessageBoardTMP.gameObject.SetActive(false);
            Debug.Log($"[Client {NetworkManager.Singleton.LocalClientId}] MessageBoardTMP set to inactive on load.");
        }

        if (spawnUiRoot) spawnUiRoot.SetActive(false);            // New! keep gameplay UI disabled at start
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (SelectedUnitPanel.Instance)
        {
            bool isPlayer2 = NetworkManager.Singleton.LocalClientId != 0; // host = Player1, client = Player2
            SelectedUnitPanel.Instance.SetSide(isLeft: isPlayer2);
        }
        Debug.Log($"[PerkSync] OnNetworkSpawn; IsServer={IsServer}, IsClient={IsClient}, IsSpawned={NetworkObject.IsSpawned}");
        if (spawnUiRoot) spawnUiRoot.SetActive(false);            // New! ensure disabled on spawn
        StartCoroutine(PerkHandshakeGate_Co());                   // New! start gated-perk handshake
    }

    // ----------------------------
    // GATED PERK HANDSHAKE (New!)
    // ----------------------------
    private IEnumerator PerkHandshakeGate_Co()                    // New!
    {
        Debug.Log($"[PerkGate] Starting handshake. IsServer={IsServer}, IsClient={IsClient}"); // New!
        // Wait for PerkSyncManager
        while (PerkSyncManager.Instance == null) yield return null;

        // 1) Load my Cloud Save perks (host and client both do this)
        List<string> myPerks = null;                              // New!
        bool done = false;                                        // New!

        _ = LoadMyPerksAsync().ContinueWith(t =>                  // New!
        {
            myPerks = t.Result ?? new List<string>();
            done = true;
        });

        while (!done) yield return null;                          // New!

        // 2) Report to PerkSync (host sets P1 directly, client reports to host)
        if (IsServer)                                             // New!
        {
            PerkSyncManager.Instance.ServerSetHostPerks(myPerks); // New!
        }
        else
        {
            var packed = (myPerks == null || myPerks.Count == 0) ? "" : string.Join(",", myPerks); // New!
            PerkSyncManager.Instance.ReportUnlockedPerksServerRpc(packed);                          // New!
        }
     
        // 3) Wait until host broadcasts "ready"
        while (!PerkSyncManager.Instance.BothReadyClient)         // New!
            yield return null;

        Debug.Log("[PerkGate] Reported my list; waiting for BothReadyClient==true"); // New!
        // 4) Unlock gameplay UI
        if (spawnUiRoot) spawnUiRoot.SetActive(true);             // New!
        Debug.Log("[PerkGate] Perks synced; gameplay enabled.");  // New!
    }

    private async Task<List<string>> LoadMyPerksAsync()           // New!
    {
        try
        {
            // Expecting your CloudSaveManager to return List<string>
            var list = await CloudSaveManager.GetUnlockedPerksAsync();
            if (list == null) return new List<string>();
            return list.ToList();
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[PerkGate] Failed to load Cloud Save perks, defaulting to empty. {e.Message}");
            return new List<string>();
        }
    }

    // ----------------------------
    // CONNECTION / LIFECYCLE
    // ----------------------------
    private void OnClientConnected(ulong clientId)
    {
        Debug.Log($"Client {clientId} connected.");

        // Only the host should remove the waiting message
        if (IsServer && NetworkManager.Singleton.ConnectedClients.Count >= 2)
        {
            if (MessageBoardTMP != null)
            {
                MessageBoardTMP.gameObject.SetActive(false);
                Debug.Log("Player 2 has joined. Removing waiting message from host.");
            }
            else
            {
                Debug.LogWarning("[NetworkGameManager] MessageBoardTMP is missing — probably destroyed during scene transition.");
            }
        }
    }

    private void OnClientLeft(ulong clientId)                     // New!
    {
        // Any disconnect => wipe match cache (belt & suspenders)
        PerkSyncManager.Instance?.ClearAll();                     // New!
    }

    private void OnDestroy()
    {
        PerkSyncManager.Instance?.ClearAll();                     // New!
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)        // New!
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientLeft;          // New!
    }

    private void OnEnable()                                       // New!
    {
        NetworkManager.Singleton.OnClientDisconnectCallback += OnServerDisconnect; // New!
        // Start the gate even if this object wasn't network-spawned.
        StartCoroutine(BootstrapPerkHandshake_Co()); // New!
    }
    private IEnumerator BootstrapPerkHandshake_Co()  // New!
    {
        if (spawnUiRoot) spawnUiRoot.SetActive(false);          // keep UI gated

        // Wait until Netcode is running (host or client)
        while (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            yield return null;

        // Now run the normal gated handshake
        StartCoroutine(PerkHandshakeGate_Co());                 // already in your file
    }
    private void OnDisable()                                      // New!
    {
        if (NetworkManager.Singleton != null)
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnServerDisconnect; // New!
    }

    private void OnServerDisconnect(ulong clientId)               // New!
    {
        if (!NetworkManager.Singleton.IsServer &&
            clientId == NetworkManager.ServerClientId)
        {
            Debug.LogWarning("Lost connection to host — returning to lobby.");
            ReturnToLobbyLocal();
        }
        else if (NetworkManager.Singleton.IsServer) // Handle client quit
        {
            Debug.LogWarning($"Client {clientId} disconnected — declaring victory.");

            LobbyManager.instance?.DeleteAnyActiveLobbyWithNotify(); // Delete lobby if host still alive

            string remainingPlayerName = (clientId == 0) ? "Player 2" : "Player 1";
            InformOpponentOfChickenOutClientRpc(remainingPlayerName);
            StartCoroutine(ForceLobbyAfterTimeout());
        }
    }

    // ----------------------------
    // SPAWNING (GATED)
    // ----------------------------
    [ServerRpc(RequireOwnership = false)]
    public void SpawnUnitServerRpc(UnitType type, Vector2Int position, ulong ownerClientId)
    {
        // Gate: deny spawns until both players’ perk lists are ready
        if (!PerkSyncManager.Instance.BothReadyServer)            // New!
        {
            Debug.LogWarning("[PerkGate] Spawn denied: perks not ready yet."); // New!
            NotifySpawnFailedClientRpc(new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { ownerClientId } }
            });
            return;
        }

        Debug.Log($"[SpawnUnitServerRpc] Spawning {type} at {position} for ownerClientId={ownerClientId}");

        if (type < 0 || type >= (UnitType)unitPrefabs.Length)
        {
            Debug.LogError($"Invalid unit type index: {type}");
            return;
        }

        GameObject unitPrefab = unitPrefabs[(int)type];
        if (unitPrefab == null)
        {
            Debug.LogError($"Unit prefab is null for type: {type}");
            return;
        }

        Cell cell = GridManager.Instance.GetCell(position.x, position.y);
        if (cell == null)
        {
            Debug.LogError("Target cell is null.");
            return;
        }

        bool isPlayer1 = ownerClientId == 0;
        GamePlayer owner = isPlayer1 ? GamePlayer.Player1 : GamePlayer.Player2;

        int col = position.x;
        int additionalCost = AdjustedColumnCost(col, isPlayer1);
        int baseCost = NetworkUnit.GetCost(type);
        int totalCost = baseCost + additionalCost;

        if (!DeploymentValidator.CanDeployUnit(cell, owner, totalCost))
        {
            Debug.LogError("Deployment conditions not met: cell invalid, zone, or insufficient resources.");
            DisplayFailureMessageClientRpc(ownerClientId, "Deployment failed: invalid spawn zone or insufficient resources or cell occupied");

            NotifySpawnFailedClientRpc(new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { ownerClientId } }
            });
            return;
        }

        if (!ResourceManager.Instance.SpendResources(owner, totalCost))
        {
            TurnManager.Instance.DisplayLocalMessage("Not enough resources to deploy unit! Required: " + totalCost);
            Debug.LogError($"Player {ownerClientId} has insufficient resources.");
            return;
        }

        GameObject unit = Instantiate(unitPrefab);
        NetworkObject netObj = unit.GetComponent<NetworkObject>();
        if (netObj == null)
        {
            Debug.LogError("Missing NetworkObject on unit prefab.");
            Destroy(unit);
            return;
        }

        unit.GetComponent<NetworkUnit>().OwnerId = ownerClientId.ToString();
        netObj.SpawnWithOwnership(ownerClientId);

        // Apply perks for the owner at spawn (uses two-slot cache)
        var perks = PerkSyncManager.Instance.GetPerksForOwner(ownerClientId);            // New!
        if (perks != null && perks.Count > 0)                                            // New!
        {
            var binder = unit.GetComponent<PerkBinder>();                                // New!
            if (binder != null)                                                          // New!
            {
                foreach (var perkId in perks) binder.AddPerk(perkId);                    // New!
            }
            else
            {
                Debug.LogWarning("[PerkGate] Spawned unit missing PerkBinder; cannot apply perks."); // New!
            }
        }

        unit.transform.position = GridManager.Instance.GetWorldPosition(position.x, position.y);

        NetworkUnit networkUnit = unit.GetComponent<NetworkUnit>();
        networkUnit.gridPosition.Value = position;
        networkUnit.InitializeServerRpc(type, position, ownerClientId);

        // >>> raise tutorial only on the owning client
        UnitSpawnedClientRpc(type, ownerClientId); // New!
    }
    [ClientRpc]                                                     // New!
    private void UnitSpawnedClientRpc(UnitType type, ulong ownerId) // New!
    {                                                               // New!
        if (NetworkManager.Singleton.LocalClientId != ownerId) return; // New!
        TutorialEvents.RaiseUnitSpawned(type.ToString());           // New!
    }                                                               // New!

    [ClientRpc]
    private void NotifySpawnFailedClientRpc(ClientRpcParams rpcParams = default)
    {
        Debug.Log("[Client] Spawn failed. Re-enabling UI.");
        TurnManager.Instance.DisplayLocalMessage("Spawn failed: Invalid location or not enough resources.");
        TurnManager.Instance.EnableSpawnControls();
    }

    // Additional column cost helper
    private int AdjustedColumnCost(int col, bool isPlayer1)
    {
        if (isPlayer1)
        {
            if (col == 0) return 0;
            if (col == 1) return 1;
            if (col == 2) return 2;
        }
        else
        {
            int maxCol = GridManager.Instance.columns - 1;
            if (col == maxCol) return 0;
            if (col == maxCol - 1) return 1;
            if (col == maxCol - 2) return 2;
        }
        return 0;
    }

    // ----------------------------
    // BONUS TILE DEPLOYMENT
    // ----------------------------
    [ServerRpc(RequireOwnership = false)]
    public void DeployBonusTileServerRpc(Vector2Int position, TerrainType type, ulong clientId)
    {
        GamePlayer player = clientId == 0 ? GamePlayer.Player1 : GamePlayer.Player2;

        Cell cell = GridManager.Instance.GetCell(position.x, position.y);
        if (cell == null || cell.IsOccupied())
        {
            Debug.LogWarning("Invalid cell for bonus tile.");
            return;
        }

        // Store the original tile type
        TerrainType originalType = cell.Terrain;

        // Check if the new tile type is the same as the current tile type
        if (originalType == type)
        {
            // Send a message to the player and do nothing
            SendMessageToPlayerClientRpc(clientId, "You are trying to change the same tile.");
            return;
        }

        int cost = GetBonusTileCost(type);

        if (!ResourceManager.Instance.SpendResources(player, cost))
        {
            if (!ResourceManager.Instance.SpendResources(player, cost))
            {
                Debug.LogWarning($"Player {player} doesn't have enough resources to place {type} tile (Cost: {cost}).");
                DisplayFailureMessageClientRpc(clientId, $"You don't have the required resources to deploy a {type} tile (Cost: {cost}).");
                return;
            }
            TurnManager.Instance.DisplayLocalMessage($"You don't have the required resources to deploy a {type} tile (Cost: {cost}).");
            Debug.LogWarning($"Player {player} doesn't have enough resources to place {type} tile (Cost: {cost}).");
            return;
        }

        // Apply tile
        cell.Terrain = type;
        cell.SetTileSprite(GridManager.Instance.GetTileSpriteFromTerrain(type));

        // Notify all clients to update the tile
        UpdateBonusTileClientRpc(position, type);

        // Notify the other player
        NotifyOtherPlayerClientRpc(clientId, position, originalType, type);

        // Sync grid with all clients
        GridManager.Instance.SyncGridWithClientsServerRpc();
    }

    [ClientRpc]
    private void NotifyOtherPlayerClientRpc(ulong clientId, Vector2Int position, TerrainType originalType, TerrainType newType)
    {
        if (NetworkManager.Singleton.LocalClientId != clientId)
        {
            // Convert position to chess-like format
            string chessPosition = GridManager.ConvertToChessNotation(position);

            // Display message on the MessageBoard
            TurnManager.Instance.MessageBoardText.gameObject.SetActive(true);
            TurnManager.Instance.MessageBoardText.text = $"Rival Overwrite {((Enum)originalType).ToReadableString()} with {((Enum)newType).ToReadableString()} at {chessPosition}";

            // Highlight the cell with a red background
            Cell cell = GridManager.Instance.GetCell(position.x, position.y);
            if (cell != null)
            {
                StartCoroutine(HighlightCellTemporarily(cell));
            }
        }
    }

    private IEnumerator HighlightCellTemporarily(Cell cell)
    {
        // Get the SpriteRenderer from the child object
        SpriteRenderer spriteRenderer = cell.GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer == null)
        {
            Debug.LogError($"SpriteRenderer is missing on a child of the Cell object: {cell.gameObject.name}");
            yield break;
        }

        // Store the original color
        Color originalColor = spriteRenderer.color;

        // Change the color to red
        spriteRenderer.color = Color.red;

        // Wait for 1 second
        yield return new WaitForSeconds(1f);

        // Revert to the original color
        spriteRenderer.color = originalColor;
    }

    [ClientRpc]
    private void UpdateBonusTileClientRpc(Vector2Int position, TerrainType newType)
    {
        Cell cell = GridManager.Instance.GetCell(position.x, position.y);
        if (cell == null) return;

        cell.Terrain = newType;
        cell.SetTileSprite(GridManager.Instance.GetTileSpriteFromTerrain(newType));
    }

    private int GetBonusTileCost(TerrainType type)
    {
        switch (type)
        {
            case TerrainType.AttackBonus: return 4;
            case TerrainType.DefenseBonus: return 3;
            case TerrainType.Healing: return 2;
            case TerrainType.ResourceGen: return 5;
            default: return 0;
        }
    }

    // ----------------------------
    // LOBBY / EXIT
    // ----------------------------
    public void ExitToLobby()
    {
        LobbyManager.instance?.DeleteAnyActiveLobbyWithNotify();

        LobbyManager.instance?.LeaveJoinedLobby();
        try
        {
            if (NetworkManager.Singleton.IsServer)             // host clicks
            {
                AllClientsExitToLobbyClientRpc();              // still inform client
                return;
            }
            else                                               // client clicks
            {
                if (NetworkManager.Singleton.IsConnectedClient) // still connected?
                {
                    RequestExitToLobbyServerRpc();             // ask host first
                    StartCoroutine(ForceLobbyAfterTimeout());  // safety net
                }
                else
                {
                    ReturnToLobbyLocal();                      // just leave
                }
            }
        }
        catch (Exception)
        {
            ReturnToLobbyLocal();
        }
    }

    private IEnumerator ForceLobbyAfterTimeout()
    {
        yield return new WaitForSeconds(2f);

        // If we haven’t switched scenes yet, do it locally.
        if (SceneManager.GetActiveScene().name != "ServerlessMultiplayerGameSample")
        {
            Debug.LogWarning("Host unresponsive — forcing return to lobby.");
            ReturnToLobbyLocal();
        }
    }

    [ServerRpc(RequireOwnership = false)]
    private void RequestExitToLobbyServerRpc()
    {
        LobbyManager.instance?.DeleteAnyActiveLobbyWithNotify();
        AllClientsExitToLobbyClientRpc(); // Server calls the ClientRpc
    }

    [ClientRpc(RequireOwnership = false)]
    private void AllClientsExitToLobbyClientRpc()
    {
        ReturnToLobbyLocal();   // one clean-up call for both host & client
    }

    private void ReturnToLobbyLocal()
    {
        PerkSyncManager.Instance?.ClearAll();                   // New! ensure clean slate before leaving
        NetworkManager.Singleton.Shutdown();
        SceneManager.LoadScene("ServerlessMultiplayerGameSample", LoadSceneMode.Single);
    }

    public void ExitGame()
    {
        Application.Quit();
    }

    // ----------------------------
    // UI MESSAGES / EFFECTS
    // ----------------------------
    [ClientRpc]
    private void SendMessageToPlayerClientRpc(ulong clientId, string message)
    {
        if (NetworkManager.Singleton.LocalClientId == clientId)
        {
            Debug.Log(message);
            TurnManager.Instance.MessageBoardText.gameObject.SetActive(true);
            TurnManager.Instance.MessageBoardText.text = message;
        }
    }

    [ClientRpc]
    private void DisplayFailureMessageClientRpc(ulong targetClientId, string message)
    {
        if (NetworkManager.Singleton.LocalClientId == targetClientId)
        {
            Debug.Log(message);
            TurnManager.Instance.MessageBoardText.gameObject.SetActive(true);
            TurnManager.Instance.MessageBoardText.text = message;
        }
    }

    [ClientRpc]
    private void InformOpponentOfChickenOutClientRpc(string opponent)
    {
        Debug.Log($"{opponent} has chickened out! You win by default. Exiting to lobby...");
    }

    [ClientRpc]
    public void PlayArcEffectClientRpc(string projectileName, string explosionName, Vector3 start, Vector3 end)
    {
        GameObject proj = Resources.Load<GameObject>($"Effects/{projectileName}");
        GameObject boom = Resources.Load<GameObject>($"Effects/{explosionName}");

        if (proj == null || boom == null) return;

        GameObject obj = Instantiate(proj, start, Quaternion.identity, transform);

        obj.AddComponent<GrenadeTween>().Init(start, end, 0.7f, 0.7f, () =>
        {
            GameObject vfx = Instantiate(boom, end, Quaternion.identity);
            Destroy(vfx, 1.5f);
        });

        Destroy(obj, 0.7f);
    }

    [ClientRpc]                                                    // New!
    public void CleanUpUnitsClientRpc()                            // New!
    {
        Debug.Log("[Client] Cleaning up local units...");          // New!
        CleanUpUnitsLocal();                                       // New!
    }

    public void CleanUpUnitsLocal()                                // New!
    {
        // Cleanup Cells
        if (CellsDirectory != null)
        {
            foreach (Transform child in CellsDirectory.transform)
                Destroy(child.gameObject);
        }
        else
        {
            Debug.LogWarning("[Client] CellsDirectory is null on client.");
        }

        // Deactivate local units
        if (UnitsDirectory != null)
        {
            foreach (Transform child in UnitsDirectory.transform)
                child.gameObject.SetActive(false);
        }
        else
        {
            Debug.LogWarning("[Client] UnitsDirectory is null on client.");
        }
    }
}
