using System;
using System.Collections;
using System.Linq;
using TMPro;
using Unity.Netcode;
using Unity.Services.Samples.ServerlessMultiplayerGame;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;
public class TurnManager : NetworkBehaviour
{
    [SerializeField] private ResourceTugOfWarUI tugUI; // assign in Inspector

    private NetworkVariable<bool> isGameOver = new NetworkVariable<bool>(false);

    [SerializeField] private RectTransform resourceTextRectTransform; // hold the reference to the player and opponent resource text box

    [SerializeField] public TextMeshProUGUI MessageBoardText;
    [SerializeField] private TextMeshProUGUI ResourceText;
    [SerializeField] private TextMeshProUGUI ResourceTextEnemy;
    [SerializeField] private TextMeshProUGUI TurnPlayTimer;
    [SerializeField] public SpawnMenuUI spawnMenuUI;
  //  [SerializeField] private TextMeshProUGUI playerIdentityText;
    [SerializeField] private TextMeshProUGUI turnText;
    [SerializeField] private Button endTurnButton;
    [SerializeField] private Button exitLobbyButton;

    private NetworkVariable<bool> player1Ready = new NetworkVariable<bool>(false);
    private NetworkVariable<bool> player2Ready = new NetworkVariable<bool>(false);
    private bool gameOver = false;
    private bool gameStarted = false;
    private bool countdownStarted = false;
    private Coroutine playAgainCountdown;
    public static TurnManager Instance { get; private set; }
    public GamePlayer CurrentPlayer { get; private set; }
    public float TurnTimeLimit = 15f;
    private float turnTimer;
    private const float PlayAgainTimeout = 30f;
    [SerializeField] private Image countdownRingImage; 
    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);

        CurrentPlayer = GamePlayer.Player1;
        turnTimer = TurnTimeLimit;
    }

    private void Update()
    {
        // Check the networked game over state
        if (isGameOver.Value || !gameStarted) return;
        if (!IsServer && !NetworkManager.Singleton.IsConnectedClient) 
        {
            DisplayLocalMessage("Host disconnected. Exiting to lobby..."); 
            StartCoroutine(ReturnToLobbyAfterDelay()); 
            return; 
        }

        TurnPlayTimer.text = $"{Mathf.CeilToInt(turnTimer)}";
        turnTimer -= Time.deltaTime;

        // New! Update circular countdown UI
        if (countdownRingImage != null)
        {
            float progress = Mathf.Clamp01(turnTimer / TurnTimeLimit); // goes from 1 to 0
            countdownRingImage.fillAmount = progress; 
        }

        if (turnTimer <= 0 && IsServer) // Only the server ends the turn!
        {
            if (LogControl.Debug_Lvl2)
                Debug.Log("[TurnManager] Timer expired, trying to end turn"); // Add this
            EndTurn(); 
        }
    }
    private IEnumerator ReturnToLobbyAfterDelay() 
    {
        yield return new WaitForSeconds(2f);
        NetworkGameManager.Instance?.ExitToLobby();
    }
    public void StartGame()
    {
        gameOver = false;
        gameStarted = true;
        turnTimer = TurnTimeLimit;
        CurrentPlayer = GamePlayer.Player1;

        if (turnText != null)
            turnText.text = $"Turn: {CurrentPlayer}";

        // Initialize resource display
        UpdateResourceUI();

        //if (playerIdentityText != null)
        //    playerIdentityText.text = $"You are {(NetworkManager.Singleton.IsHost ? "Player 1" : "Player 2")}";

        endTurnButton.onClick.RemoveAllListeners();
        endTurnButton.GetComponentInChildren<TextMeshProUGUI>().text = "End Turn";
        endTurnButton.onClick.AddListener(() =>
        {
            TutorialEvents.RaiseEndTurnPressed();
            if (IsServer)
                EndTurn();
            else
                EndTurnServerRpc();
        });
        UpdateEndTurnButton();

        // New! Move the resource text UI to match each player's side exactly
        if (resourceTextRectTransform != null)
        {
            if (NetworkManager.Singleton.IsHost) // Player 1 (left)
            {
                resourceTextRectTransform.anchorMin = new Vector2(0, 1); 
                resourceTextRectTransform.anchorMax = new Vector2(0, 1); 
                resourceTextRectTransform.pivot = new Vector2(0, 1); 
                resourceTextRectTransform.anchoredPosition = new Vector2(220.81f, -4.5f); 
            }
            else // Player 2 (right)
            {
                resourceTextRectTransform.anchorMin = new Vector2(1, 1); 
                resourceTextRectTransform.anchorMax = new Vector2(1, 1); 
                resourceTextRectTransform.pivot = new Vector2(1, 1); 
                resourceTextRectTransform.anchoredPosition = new Vector2(-105.9f, -4.5f); 
            }
        }
    }

    private void UpdateEndTurnButton()
    {
        bool isMyTurn = (NetworkManager.Singleton.IsHost && CurrentPlayer == GamePlayer.Player1)
                        || (!NetworkManager.Singleton.IsHost && CurrentPlayer == GamePlayer.Player2);

        if (endTurnButton != null)
            endTurnButton.interactable = isMyTurn;

        if (spawnMenuUI != null)
            spawnMenuUI.SetSpawnButtonsInteractable(isMyTurn);
    }

    public void EndTurn()
    {    // Prevent any actions if the game is over
        if (gameOver) return;  // New! Prevents unit movement after game over

        if (!IsServer) return;

        Debug.Log($"[TurnManager] Turn ended by: {CurrentPlayer}"); 
        if (NetworkManager.Singleton.ConnectedClients.Count < 2)
        {
            DisplayLocalMessage("Waiting for Player 2 to join before starting");
            return;
        }
        else
        {
            MessageBoardText.gameObject.SetActive(false);
        }

        var friendlyUnits = FindObjectsOfType<NetworkUnit>()
                                .Where(u => u.Owner.ToString() == CurrentPlayer.ToString())
                                .ToList();

        if (CurrentPlayer == GamePlayer.Player1)
        {
            friendlyUnits = friendlyUnits.OrderByDescending(u => u.gridPosition.Value.x)
                                         .ThenBy(u => u.gridPosition.Value.y)
                                         .ToList();
        }
        else
        {
            friendlyUnits = friendlyUnits.OrderBy(u => u.gridPosition.Value.x).ThenBy(u => u.gridPosition.Value.y).ToList();
        }

        foreach (var unit in friendlyUnits)
            unit.MoveForwardServerRpc();

        if (CheckVictoryCondition())
        {
            EndGame(CurrentPlayer);
            return;
        }

        CurrentPlayer = (CurrentPlayer == GamePlayer.Player1) ? GamePlayer.Player2 : GamePlayer.Player1;

        // NEW – inform perks that a fresh turn began
        FireTurnStartHooks();

        turnTimer = TurnTimeLimit;
        ResourceManager.Instance.AddResourcesServerRpc(CurrentPlayer, 2);
        UpdateTurnClientRpc(CurrentPlayer);
    }

    [ClientRpc]
    private void UpdateTurnClientRpc(GamePlayer newTurnPlayer)
    {
        CurrentPlayer = newTurnPlayer;
        turnTimer = TurnTimeLimit;

        if (turnText != null)
        {
            bool isMyTurn = (NetworkManager.Singleton.IsHost && newTurnPlayer == GamePlayer.Player1)
                         || (!NetworkManager.Singleton.IsHost && newTurnPlayer == GamePlayer.Player2); 
            turnText.text = isMyTurn ? "Your Turn" : "Opponent's Turn";
            if (isMyTurn) TutorialEvents.RaiseTurnBegan(); // NEW
        }

        UpdateEndTurnButton();
        UpdateResourceUI();
    }


    public void UpdateResourceUI()
    {
        if (ResourceManager.Instance == null) return;

        // Local vs opponent on THIS client
        var local = NetworkManager.Singleton.IsHost ? GamePlayer.Player1 : GamePlayer.Player2;
        var opp = (local == GamePlayer.Player1) ? GamePlayer.Player2 : GamePlayer.Player1;

        int myRes = ResourceManager.Instance.GetResources(local);
        int oppRes = ResourceManager.Instance.GetResources(opp);

        // Host (P1) sees "You" on the left; Client (P2) sees "You" on the right
        bool youOnLeft = NetworkManager.Singleton.IsHost;

        // Flip labels to match the side
        if (youOnLeft)
        {
            if (ResourceText) ResourceText.text = $"You:\n{myRes}";
            if (ResourceTextEnemy) ResourceTextEnemy.text = $"Opponent:\n{oppRes}";
        }
        else
        {
            if (ResourceText) ResourceText.text = $"Opponent:\n{oppRes}";
            if (ResourceTextEnemy) ResourceTextEnemy.text = $"You:\n{myRes}";
        }

        // Push side (for colors) then set the split (sizes)
        if (tugUI)
        {
            tugUI.SetSide(youOnLeft);   // ensures left = YOU when host, right = YOU when client
            tugUI.SetBar(myRes, oppRes);
        }
    }



    [ServerRpc(RequireOwnership = false)]
    public void EndTurnServerRpc() => EndTurn();

    private bool CheckVictoryCondition()
    {
        int width = GridManager.Instance.columns;
        int height = GridManager.Instance.rows;

        if (CurrentPlayer == GamePlayer.Player1)
        {
            for (int y = 0; y < height; y++)
            {
                var c = GridManager.Instance.GetCell(width - 1, y);
                if (c != null && c.IsOccupied() && c.OccupyingUnit.Owner == GamePlayer.Player1)
                    return true;
            }
        }
        else
        {
            for (int y = 0; y < height; y++)
            {
                var c = GridManager.Instance.GetCell(0, y);
                if (c != null && c.IsOccupied() && c.OccupyingUnit.Owner == GamePlayer.Player2)
                    return true;
            }
        }
        return false;
    }

    public void EndGame(GamePlayer winner)
    {
        gameOver = true;
        isGameOver.Value = true;  // New! Sync game over state
        turnTimer = 0f;  // New! Stop the turn timer
        UpdateMessageBoardClientRpc(winner);
        DisablePlayerControlsClientRpc();
        ShowGameOverOptionsClientRpc(winner);
        //  Score submission logic
        SubmitScoreClientRpc(winner);

        //if ((NetworkManager.Singleton.IsHost && winner == GamePlayer.Player1) ||
        //    (!NetworkManager.Singleton.IsHost && winner == GamePlayer.Player2))
        //{
        //    _ = LeaderboardManager.SubmitScore(5); //  Winner gets 5 + Uses fire-and-forget (_ = ...) so it won’t block gameplay
        //}
        //else
        //{
        //    _ = LeaderboardManager.SubmitScore(1); //  Loser gets 1 + Uses fire-and-forget (_ = ...) so it won’t block gameplay
        //}
    }
    [ClientRpc]
    private void SubmitScoreClientRpc(GamePlayer winner)
    {
        var localPlayer = NetworkManager.Singleton.IsHost ? GamePlayer.Player1 : GamePlayer.Player2;

        int score = (localPlayer == winner) ? 5 : 1;
        _ = LeaderboardManager.SubmitScore(score);

        // 2.  Add gems locally
        _= GemManager.Instance.AddGems(score); 
    }

    [ClientRpc]
    private void UpdateMessageBoardClientRpc(GamePlayer winner)
    {
        bool iAmWinner = (NetworkManager.Singleton.IsHost && winner == GamePlayer.Player1)
                         || (!NetworkManager.Singleton.IsHost && winner == GamePlayer.Player2);   //who won? 

        if (iAmWinner)
        {
            // Show animated VICTORY! text
            FindFirstObjectByType<VictoryMessage>().ShowVictory(); // New!
        }
        else
        {
            // Show normal "X won!" message for the loser
            MessageBoardText.gameObject.SetActive(true);
            MessageBoardText.text = $"{winner} won!";
        }
    }

    [ClientRpc]
    private void EnablePlayerControlsClientRpc()
    {
        spawnMenuUI?.SetSpawnButtonsInteractable(true);
        endTurnButton.interactable = true;
    }

    [ClientRpc]
    private void DisablePlayerControlsClientRpc()
    {
        spawnMenuUI?.SetSpawnButtonsInteractable(false);
        endTurnButton.interactable = false;
    }

    [ClientRpc]
    private void ShowGameOverOptionsClientRpc(GamePlayer winner)
    {
        spawnMenuUI?.SetSpawnButtonsInteractable(false);
        turnText.text = $"Player {winner} Wins!";
        endTurnButton.onClick.RemoveAllListeners();
        endTurnButton.GetComponentInChildren<TextMeshProUGUI>().text = "Play Again";
        endTurnButton.interactable = true;
        endTurnButton.onClick.AddListener(RequestPlayAgain);
        exitLobbyButton.onClick.RemoveAllListeners();
        exitLobbyButton.onClick.AddListener(CancelPlayAgainAndExit);
    }

    private void RequestPlayAgain()
    {
        bool requesterIsHost = NetworkManager.Singleton.IsHost;              // New!

        // Always forward to the server; host calls itself, client uses RPC
        if (IsServer)
            HandlePlayAgainServer(requesterIsHost);                           // New!
        else
            HandlePlayAgainServerRpc(requesterIsHost);                        // New!
    }
    // Runs **only** on the server — host calls directly, client reaches it via RPC
    private void HandlePlayAgainServer(bool requesterIsHost)                 // New!
    {
        // Flip the correct ready flag
        if (requesterIsHost) player1Ready.Value = !player1Ready.Value;        // New!
        else player2Ready.Value = !player2Ready.Value;        // New!

        // Start (once) the common 30-s countdown
        if (!countdownStarted)                                               // New!
        {                                                                    // New!
            countdownStarted = true;                                         // New!
            playAgainCountdown = StartCoroutine(PlayAgainCountdown());       // New!
        }                                                                    // New!

        // Prompt ONLY the opposite side
        SendPlayAgainPromptClientRpc(requesterIsHost);                        // New!

        // If both are ready -> restart
        CheckRestartGame();                                                   // existing
    }
    // Message goes to the side that did *NOT* click Play Again
    [ClientRpc]                                                              // New!
    private void SendPlayAgainPromptClientRpc(bool requesterWasHost)         // New!
    {
        bool iAmHost = NetworkManager.Singleton.IsHost;                      // New!
        if (iAmHost == requesterWasHost) return;                             // New! <- skip requester

        MessageBoardText.gameObject.SetActive(true);                         // New!
        MessageBoardText.text =                                              // New!
            "Other player wants to play again. Press Play Again to start.";  // New!
    }

    [ServerRpc(RequireOwnership = false)]
    private void HandlePlayAgainServerRpc(bool requesterIsHost)              // New!
    {
        HandlePlayAgainServer(requesterIsHost);                               // New!
    }

    //[ServerRpc(RequireOwnership = false)]
    //private void TogglePlayerReadyServerRpc(ulong requesterClientId)       // New! (param)
    //{
    //    player2Ready.Value = !player2Ready.Value;
    //    CheckRestartGame();
    //    NotifyPlayAgainRequestClientRpc(requesterClientId);                // New!
    //}


    [ServerRpc(RequireOwnership = false)]
    private void ResetGameServerRpc()
    {
        if (playAgainCountdown != null) StopCoroutine(playAgainCountdown);

        gameOver = false;
        isGameOver.Value = false;
        countdownStarted = false;
        player1Ready.Value = false;
        player2Ready.Value = false;

        // 🧠 Server-side mutation (clears and regenerates grid)
        GridManager.Instance.ResetBoard();         // Clear units
        GridManager.Instance.InitializeGrid();     // Generate new terrain

        // 📤 Phase A – Push new data to syncedGrid
        GridManager.Instance.SyncGridWithClientsServerRpc();
        NetworkGameManager.Instance.CleanUpUnitsClientRpc();
        // 🎨 Phase B – Instruct clients to apply visuals
        GridManager.Instance.RefreshGridClientRpc(); // New! Defined below

        ResourceManager.Instance.ResetResources();
        EnablePlayerControlsClientRpc();

        endTurnButton.GetComponentInChildren<TextMeshProUGUI>().text = "End Turn";
        turnText.text = "Turn: Player 1";
        turnTimer = TurnTimeLimit;
        gameStarted = true;

        StartGameClientRpc(); // UI setup
        ClearMessageBoardClientRpc(GamePlayer.Player1);
    }


    private IEnumerator PlayAgainCountdown()
    {
        float timer = PlayAgainTimeout;
        while (timer > 0)
        {
            TurnPlayTimer.text = $"Restarting in {Mathf.CeilToInt(timer)}s...";
            yield return new WaitForSeconds(1f);
            timer -= 1f;
        }

        if (!player1Ready.Value || !player2Ready.Value)
            CancelPlayAgainAndExit();
        else
            CheckRestartGame();
    }
    private void CancelPlayAgainAndExit()
    {
        StartCoroutine(VerifyDisconnectBeforeExit()); // New!
    }

    private IEnumerator VerifyDisconnectBeforeExit() // New!
    {
        if (playAgainCountdown != null) StopCoroutine(playAgainCountdown);
        player1Ready.Value = false;
        player2Ready.Value = false;
        countdownStarted = false;

        //  Grace period to wait for reconnect
        yield return new WaitForSeconds(2f); // Wait before acting

        if (NetworkManager.Singleton.ConnectedClients.Count < 2)
        {
            Debug.Log("[TurnManager] Confirmed player missing. Returning to lobby.");
            NetworkGameManager.Instance.ExitToLobby(); // Proceed
        }
        else
        {
            Debug.Log("[TurnManager] Both players still connected — cancel aborted."); // New!
                                                                                       // Don't exit; other player probably reconnected in time
        }
    }


    private void CheckRestartGame()
    {
        // MessageBoardText.text = "Other player wants to play again. Press Play Again to start.";
        if (countdownStarted && player1Ready.Value && player2Ready.Value)
            ResetGameServerRpc();
    }

    [ClientRpc]
    private void StartGameClientRpc()
    {
        if (playAgainCountdown != null) StopCoroutine(playAgainCountdown);
        countdownStarted = false;
        gameOver = false;
        gameStarted = true;
        if (IsServer)
        {
            isGameOver.Value = false;  // New! Clear game over state
        }
        turnTimer = TurnTimeLimit;
        CurrentPlayer = GamePlayer.Player1;

        if (turnText != null)
        {
            // turnText.text = $"Turn: {CurrentPlayer}";
            bool isMyTurn = (NetworkManager.Singleton.IsHost && CurrentPlayer == GamePlayer.Player1)
                 || (!NetworkManager.Singleton.IsHost && CurrentPlayer == GamePlayer.Player2); // New!

            turnText.text = isMyTurn ? "Your Turn" : "Opponent's Turn"; // New!
        }
        UpdateResourceUI();
       // playerIdentityText.text = $"You are {(NetworkManager.Singleton.IsHost ? "Player 1" : "Player 2")}";
        endTurnButton.onClick.RemoveAllListeners();
        endTurnButton.GetComponentInChildren<TextMeshProUGUI>().text = "End Turn";
        endTurnButton.onClick.AddListener(() =>
        {
            TutorialEvents.RaiseEndTurnPressed();
            if (IsServer) EndTurn(); else EndTurnServerRpc();
        });
        UpdateEndTurnButton();
        ClearMessageBoardClientRpc(CurrentPlayer);
    }

    public void DisplayLocalMessage(string message)
    {
        if (MessageBoardText != null)
        {
            MessageBoardText.text = message;
            MessageBoardText.gameObject.SetActive(true);
        }
    }
    // -----------------------------------------------------------------------------
    // Notifies the *other* client that someone asked for a rematch
    // -----------------------------------------------------------------------------
    [ClientRpc]                          // New!
    private void NotifyPlayAgainRequestClientRpc(ulong requesterClientId) // New!
    {                                    // New!
        if (NetworkManager.Singleton.LocalClientId == requesterClientId) // New!
            return;                      // New! <- ignore on the requester side
                                         // New!
        MessageBoardText.gameObject.SetActive(true);                      // New!
        MessageBoardText.text =                                             // New!
            "Other player wants to play again. Press Play Again to start."; // New!
    }
    // -----------------------------------------------------------------------------
    // Show a one-shot “new game” banner, then clear it after a short delay
    // -----------------------------------------------------------------------------
    [ClientRpc]
    private void ClearMessageBoardClientRpc(GamePlayer firstTurnPlayer)
    {
        if (MessageBoardText == null) return;

        MessageBoardText.gameObject.SetActive(true);
        MessageBoardText.text = $"New game! {firstTurnPlayer} starts.";

        StopAllCoroutines();                    // cancel any previous hide-timer
        StartCoroutine(HideMessageBoardRoutine());
    }

    private IEnumerator HideMessageBoardRoutine()
    {
        yield return new WaitForSeconds(2f);    // visible for 2 seconds
        MessageBoardText.text = "";             // blank it, keep object active
    }
    public void EnableSpawnControls()
    {
        if (spawnMenuUI != null)
            spawnMenuUI.SetSpawnButtonsInteractable(true);
        if (endTurnButton != null)
            endTurnButton.interactable = true;
    }
    private void FireTurnStartHooks()
    {
        if (!IsServer) return;

        foreach (var kvp in NetworkManager.Singleton.SpawnManager.SpawnedObjects)
        {
            NetworkUnit unit = kvp.Value.GetComponent<NetworkUnit>();
            if (unit == null) continue;

            // Only let the player-whose-turn-it-is act.
            if (unit.Owner != CurrentPlayer) continue;

            foreach (var perk in unit.GetComponents<PerkLogic>())
                perk.OnTurnStart();
        }
    }
    // New!  O(1) back-rank detector
    public void CheckWinAfterMove(GamePlayer owner, Vector2Int cell)
    {
        int lastCol = GridManager.Instance.columns - 1;      // right edge

        bool win =
            (owner == GamePlayer.Player1 && cell.x == lastCol) ||   // P1 reached far right
            (owner == GamePlayer.Player2 && cell.x == 0);           // P2 reached far left

        if (win && !gameOver)       // avoid double-firing
            EndGame(owner);         // existing routine → UI, cleanup, etc.
    }

    private void OnEnable()   // New!
    {
        ResourceManager.ResourcesChanged += UpdateResourceUI; // New!
    }

    private void OnDisable()  // New!
    {
        ResourceManager.ResourcesChanged -= UpdateResourceUI; // New!
    }

}