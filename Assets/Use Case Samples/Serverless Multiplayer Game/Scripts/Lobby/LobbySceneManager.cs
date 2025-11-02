using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Lobbies.Models;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unity.Services.Samples.ServerlessMultiplayerGame
{
    public class LobbySceneManager : MonoBehaviour
    {
        [SerializeField]
        LobbySceneView sceneView;
        [SerializeField]
        private UnityEngine.UI.Button checkOtherLobbiesButton;

        LobbyManager lobbyManager => LobbyManager.instance;
       // bool isHost => lobbyManager.isHost;
        bool isHost => NetworkManager.Singleton.IsHost; // New!
        private CancellationTokenSource cancellationTokenSource;
        // Vivox channel names
        const string k_LobbyText = "Lobby";
        const string k_GamePrefix = "Game_";
        void Start()
        {
            if (ServerlessMultiplayerGameSampleManager.instance == null)
            {
                Debug.LogError("Please be sure to start Play mode on the ServerlessMultiplayerGameSample scene.");

#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#endif

                return;
            }

            LobbyManager.OnLobbyChanged += OnLobbyChanged;
            LobbyManager.OnPlayerNotInLobbyEvent += OnPlayerNotInLobby;
            if (checkOtherLobbiesButton != null)
            {
                checkOtherLobbiesButton.onClick.AddListener(OnCheckOtherLobbiesButtonPressed);
            }
            JoinLobby(LobbyManager.instance.activeLobby);
        }
      
        public async Task JoinVoiceChannelForLobby(Lobby lobby)
        {
            if (VivoxManager.Instance != null)
            {
                await VivoxManager.Instance.LeaveChannelSafeAsync(k_LobbyText);
                Debug.Log("Vivox joining: " + ("Game_" + lobby.LobbyCode));
                await VivoxManager.Instance.JoinVoiceChannelSafeAsync(k_GamePrefix + lobby.LobbyCode);
            }
        }
        public async void JoinLobby(Lobby lobbyJoined)
        {
            if (this == null || sceneView == null || sceneView.gameObject == null) return; // New!

            //Todo: remove the panel that hold the private code input from the join 
            if (isHost)
            {
                sceneView.InitializeHostLobbyPanel();
                sceneView.ShowHostLobbyPanel();

                sceneView.SetLobbyCode(lobbyJoined.IsPrivate, lobbyJoined.LobbyCode);
                sceneView.SetHostLobbyPlayers(lobbyJoined.Players);
            }
            else
            {
                sceneView.ShowJoinLobbyPanel();
            }

            await JoinVoiceChannelForLobby(lobbyJoined);

            if (this == null || sceneView == null || sceneView.gameObject == null) return; // New! safety check again

            sceneView.SetJoinedLobby(lobbyJoined);
            sceneView.SetProfileDropdownIndex(ServerlessMultiplayerGameSampleManager.instance.profileDropdownIndex);
            sceneView.SetPlayerName(CloudSaveManager.instance.playerStats.playerName);
            sceneView.SetInteractable(true);
        }


        void OnLobbyChanged(Lobby updatedLobby, bool isGameReady)
        {
            Debug.Log($"OnLobbyChanged called - Players: {updatedLobby.Players.Count}");

            if (isHost)
            {
                OnHostLobbyChanged(updatedLobby, isGameReady);

                // New! Manual check in case isGameReady is not set correctly
                bool allReady = updatedLobby.Players.All(p =>
                    p.Data != null &&
                    p.Data.TryGetValue("isReady", out var readyVal) &&
                    readyVal.Value == "true"
                );

                if (allReady && updatedLobby.Players.Count == 2)
                {
                    Debug.Log("[OnLobbyChanged] All players ready — manually triggering scene load"); // New!
                    NetworkManager.Singleton.SceneManager.LoadScene("SmashOff", LoadSceneMode.Single); // New!
                }
            }
            else
            {
                OnJoinLobbyChanged(updatedLobby, isGameReady);
            }
        }


        public void OnHostLobbyChanged(Lobby updatedLobby, bool isGameReady)
        {
            sceneView.SetHostLobbyPlayers(updatedLobby.Players);

            if (isGameReady || AllPlayersReady(updatedLobby)) // New!
            {
                Debug.Log("[OnHostLobbyChanged] All players ready — starting game"); // New!
                NetworkManager.Singleton.SceneManager.LoadScene("SmashOff", LoadSceneMode.Single);
            }
        }
        private bool AllPlayersReady(Lobby lobby) // New!
        {
            return lobby.Players.Count == 2 && lobby.Players.All(p =>
                p.Data != null &&
                p.Data.TryGetValue("isReady", out var readyVal) &&
                readyVal.Value == "true"
            );
        }
        public void OnJoinLobbyChanged(Lobby updatedLobby, bool isGameReady)
        {
            sceneView.SetJoinLobbyPlayers(updatedLobby.Players);
        }

        public async void OnLobbyLeaveButtonPressed()
        {
            try
            {
                await LeaveLobby();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public void OnPlayerNotInLobby()
        {
            Debug.Log($"This player is no longer in the lobby so returning to main menu.");

            ReturnToMainMenu();
        }

        public async void OnReadyButtonPressed()
        {
            try
            {
                sceneView.SetInteractable(false);

                // Show immediate feedback for button press by changing ready state to predicted new state.
                // Note: This change will also be caught as a state change in the Lobby Manager which will cause
                //       the player's state to be forced to the correct state which will have no effect since
                //       we've already changed the check mark to the correctly-predicted final state.
                sceneView.ToggleReadyState(AuthenticationService.Instance.PlayerId);

                await LobbyManager.instance.ToggleReadyState();
                // New! Host manually checks if game should start in case OnLobbyChanged doesn't fire
                if (isHost)
                {
                    var updatedLobby = LobbyManager.instance.activeLobby;
                    bool allReady = updatedLobby.Players.All(p =>
                        p.Data != null &&
                        p.Data.TryGetValue("isReady", out var readyVal) &&
                        readyVal.Value == "true"
                    );

                    if (allReady && updatedLobby.Players.Count == 2) // New!
                    {
                        Debug.Log("[OnReadyButtonPressed] All players ready — manually triggering scene load"); // New!
                        NetworkManager.Singleton.SceneManager.LoadScene("SmashOff", LoadSceneMode.Single); // New!
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                if (this != null)
                {
                    sceneView.SetInteractable(true);
                }
            }
        }

        public async void OnBootPlayerButtonPressed(PlayerIconView playerIcon)
        {
            try
            {
                sceneView.SetInteractable(false);

                var playerId = playerIcon.playerId;

                Debug.Log($"Booting player {playerId}");
                await LobbyManager.instance.RemovePlayer(playerIcon.playerId);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                if (this != null)
                {
                    sceneView.SetInteractable(true);
                }
            }
        }

        public async Task LeaveLobby()
        {
            cancellationTokenSource = new CancellationTokenSource();
            var token = cancellationTokenSource.Token;

            try
            {
                sceneView.SetInteractable(false);

                if (LobbyManager.instance.isHost)
                {
                    await LobbyManager.instance.DeleteAnyActiveLobbyWithNotify().WithCancellation(token);
                }
                else
                {
                    await LobbyManager.instance.LeaveJoinedLobby().WithCancellation(token);
                }

                if (this == null) return;

                ReturnToMainMenu();
            }
            catch (OperationCanceledException)
            {
                Debug.Log("LeaveLobby operation was canceled.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        async void ReturnToMainMenu()
        {
            if (VivoxManager.Instance != null)
            {
                // Leave all active Vivox channels first
                var activeChannels = VivoxService.Instance?.ActiveChannels?.Keys.ToList(); // New!
                if (activeChannels != null)
                {
                    foreach (var channel in activeChannels)
                    {
                        await VivoxManager.Instance.LeaveChannelSafeAsync(channel);
                    }
                }

                await VivoxManager.Instance.JoinChannelAsync("Lobby");
            }

            SceneManager.LoadScene("ServerlessMultiplayerGameSample");
        }

        public async void OnCheckOtherLobbiesButtonPressed() // New!
        {
            try
            {
                Debug.Log("[LobbySceneManager] Checking for other lobbies...");

                // Get the latest list of lobbies
                var lobbies = await LobbyManager.instance.GetUpdatedLobbiesList();

                // Ignore this player’s own lobby
                var otherLobby = lobbies.FirstOrDefault(l =>
                    l.Id != LobbyManager.instance.activeLobby?.Id &&
                    l.Players.Count < l.MaxPlayers &&
                    l.MaxPlayers == 2
                );

                if (otherLobby != null)
                {
                    // Ask player for confirmation
                    Debug.Log($"Found another lobby: {otherLobby.Name}. Prompting player to switch.");

                    // Simple example: auto-switch right away (you can add a confirmation popup in UI later)
                    await LobbyManager.instance.DeleteActiveLobbyNoNotify();
                    string playerName = CloudSaveManager.instance.playerName;
                    var joined = await LobbyManager.instance.JoinLobby(otherLobby.Id, playerName);

                    if (joined != null)
                    {
                        Debug.Log($"[LobbySceneManager] Successfully joined lobby: {joined.Name}");
                        await JoinVoiceChannelForLobby(joined); // keep Vivox in sync
                        JoinLobby(joined); // update UI
                    }
                }
                else
                {
                    Debug.Log("[LobbySceneManager] No other lobbies available.");
                    // Optional: show popup to user in UI
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[LobbySceneManager] Failed to switch lobbies: " + ex);
            }
        }

        void OnDestroy()
        {
            LobbyManager.OnLobbyChanged -= OnLobbyChanged;
            LobbyManager.OnPlayerNotInLobbyEvent -= OnPlayerNotInLobby;
            cancellationTokenSource?.Cancel();
        }
    }

    public static class TaskExtensions
    {
        public static async Task WithCancellation(this Task task, CancellationToken cancellationToken)
        {
            var tcs = new TaskCompletionSource<bool>();
            using (cancellationToken.Register(s => ((TaskCompletionSource<bool>)s).TrySetResult(true), tcs))
            {
                if (task != await Task.WhenAny(task, tcs.Task))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }
            await task;
        }
    }
  

    }