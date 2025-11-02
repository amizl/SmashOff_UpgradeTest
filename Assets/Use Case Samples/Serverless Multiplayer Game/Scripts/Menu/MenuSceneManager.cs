using System;
using System.Threading.Tasks;
using TMPro;
using Unity.Netcode;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace Unity.Services.Samples.ServerlessMultiplayerGame
{
    public class MenuSceneManager : MonoBehaviour
    {
        [SerializeField] private Button shopButton; // Drag in Inspector
        [SerializeField] private GameObject shopLoadingSpinner; // Optional
        //open and close the perk shop panel
        [SerializeField] private GameObject perkShopPanel; // Assign in inspector

        //** set to True in order to test a new first time player 
        public static bool FirstTimePlayerTesting = false; // New!
       
        public GameObject firstTimePanel; // Assign in inspector

        [SerializeField] TMP_InputField firstTimeProfileNameInputField; // First-time only
        [SerializeField] TMP_InputField nameEntryField;   // New! drag your TMP field here

        float k_UpdateLobbiesListInterval = 1.5f;

        [SerializeField]
        MenuSceneView sceneView;

        [SerializeField]
        JoinPrivateLobbyPanelView joinPrivateLobbyPanel;

        ServerlessMultiplayerGameSampleManager sampleManager => ServerlessMultiplayerGameSampleManager.instance;

        string playerName; // New! Backing field for player name

        int m_HostMaxPlayers = 2;

        bool m_HostPrivateLobbyFlag = false;

        string m_HostLobbyName;

        float m_UpdateLobbiesListTime = float.MaxValue;

        int m_LobbyIndexSelected = -1;

        // Lobby name is not valid at startup (never constructed) or when player name changes.
        bool m_IsLobbyNameValid = false;

        async void Start()
        {
           
            // 1. Wait for the sample manager to finish setup
            while (!sampleManager.isInitialized)
                await Task.Yield();

            // 2. Load CloudSave data (and optionally clear for testing)
            await CloudSaveManager.instance.LoadAndCacheData();
            
            //  Load gem count for display
            await GemManager.Instance.LoadGemsFromCloud(); // New!

            
            
            if (FirstTimePlayerTesting)
            {

                // Optional test reset – comment out after testing
                await CloudSaveManager.instance.SavePlayerNameAsync("");
                await Task.Delay(200); // New!
                await CloudSaveManager.instance.LoadAndCacheData();
                await Task.Delay(200); // New!
            }

            // 3. Get player name from cloud
            playerName = CloudSaveManager.instance.playerStats.playerName;
       //     Debug.Log($"[DEBUG] Loaded player name: '{playerName}'");
    if (!firstTimeProfileNameInputField) { 
            #if UNITY_EDITOR
                        // 4. In Editor, only override if CloudSave didn't have a name
                        if (string.IsNullOrEmpty(playerName))
                        {
                            var tags = Unity.Multiplayer.Playmode.CurrentPlayer.ReadOnlyTags();
                            if (tags != null && tags.Length > 0)
                            {
                                playerName = tags[0];
                     //           Debug.Log($"[Editor] Player name set from tags: {playerName}");
                            }
                        }
            #else
                Debug.Log($"[Build] Player name used from CloudSave: {playerName}");
            #endif
            }
            // 5. Update UI with name
            sceneView.mainMenuPanelView.SetLocalPlayerName(playerName);

            // 6. If still no name, show the First Time Panel and stop here
            if (string.IsNullOrEmpty(playerName))
            {
                Debug.Log("[Start] No player name found — showing first time panel.");
                firstTimePanel.SetActive(true);
                return;
            }

            // 7. Initialize Vivox
            await VivoxManager.Instance.InitializeVivoxServiceAsync();
            await VivoxManager.Instance.LoginToVivoxAsync(playerName);

            // 8. Update name display and show main menu
            sceneView.SetPlayerName(playerName);
            ShowMainMenu();
     //       Debug.Log($"Final player name used: {playerName}");

            // 9. Join chat channel
            var chatUI = FindFirstObjectByType<VivoxChatUI>();
            if (chatUI != null)
                await chatUI.InitVivoxChatAsync("Lobby");

            // 10. Double-check cloud name to decide if first-time panel is needed (fail-safe)
            if (string.IsNullOrEmpty(CloudSaveManager.instance.playerStats.playerName))
            {
                Debug.Log("[Start] Confirmed empty cloud name — showing first time panel.");
                firstTimePanel.SetActive(true);
                return;
            }
            else
            {
                firstTimePanel.SetActive(false);
            }
            // Start WeeklyPerkManager async
            WeeklyPerkManager.Init();

            // Guard accesses to Unity objects that may have been destroyed while awaiting
            if (shopButton != null)
                shopButton.interactable = false; //  Disable initially

            shopLoadingSpinner?.SetActive(true); //  Show spinner

            // Wait for it to finish loading
            while (!WeeklyPerkManager.IsReady)
            {
                if (this == null) return; // stop if object destroyed
                await Task.Yield();
            }

            if (this == null) return; // double-check before accessing UI

            if (shopButton != null)
                shopButton.interactable = true; //  Enable when ready

            shopLoadingSpinner?.SetActive(false); //  Hide spinner
           
        }

        void Awake()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                Debug.Log("[MenuSceneManager] Cleaning up lingering Netcode session..."); // New!
                NetworkManager.Singleton.Shutdown(); // New!
            }
        }

        async void Update()
        {
            try
            {
                if (Time.time >= m_UpdateLobbiesListTime)
                {
                    // Turn off lobbies-list updating. We will only turn it back on if still on lobby select Panel AND
                    // we've finished updating the lobbies list.
                    m_UpdateLobbiesListTime = float.MaxValue;

                    // If not showing the game select Panel then turn off updating.
                    if (!sceneView.IsGameSelectPanelVisible())
                    {
                        return;
                    }

                    var lobbies = await LobbyManager.instance.GetUpdatedLobbiesList();
                    if (this == null) return;

                    // If player left the lobby-select Panel while updating lobbies list then turn off updating and ignore the result.
                    if (!sceneView.IsGameSelectPanelVisible())
                    {
                        return;
                    }

                    // Update the lobbies list, clear lobby selection if no longer valid.
                    sceneView.UpdateLobbies(lobbies);

                    m_UpdateLobbiesListTime = Time.time + k_UpdateLobbiesListInterval;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public void OnShowMainMenuPanelButtonPressed()
        {
            ShowMainMenu();
        }

        public void ShowMainMenu()
        {
            sceneView.SetPlayerName(playerName);

           // sceneView.SetProfileDropdownIndex(ServerlessMultiplayerGameSampleManager.instance.profileDropdownIndex);

            if (ServerlessMultiplayerGameSampleManager.instance.arePreviousGameResultsSet)
            {
                sceneView.ShowGameResultsPanel(ServerlessMultiplayerGameSampleManager.instance.previousGameResults);

                ServerlessMultiplayerGameSampleManager.instance.ClearPreviousGameResults();
            }
            else
            {
                NetworkServiceManager.instance.Uninitialize();

                sceneView.ShowMainMenuPanel();
            }

            ShowReturnToLobbyReasonPopupIfNecessary();

            sceneView.SetInteractable(true);
            sceneView.mainMenuPanelView.SetLocalPlayerName(playerName); // New!
        }

        public void OnMainMenuHostGameButtonPressed()
        {
            if (!m_IsLobbyNameValid)
            {
                OnHostSetupRandomizeLobbyNameButtonPressed();
            }

            sceneView.SetMaxPlayers(m_HostMaxPlayers);

            sceneView.SetPrivateLobbyFlag(m_HostPrivateLobbyFlag);

            sceneView.ShowHostSetupPanel();

            sceneView.SetInteractable(true);

        }

        public async void OnMainMenuJoinPublicGameButtonPressed()
        {
            try
            {
                // Clear any old lobby selection so nothing is selected when player first enters the lobby.
                ClearLobbySelection();

                var lobbies = await LobbyManager.instance.GetUpdatedLobbiesList();
                if (this == null) return;

                sceneView.SetLobbies(lobbies);
                LobbyManager.Log("Showing game select panel", lobbies);

                sceneView.ShowGameSelectPanel();

                m_UpdateLobbiesListTime = Time.time + k_UpdateLobbiesListInterval;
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

        public void OnMainMenuJoinPrivateGameButtonPressed()
        {
            sceneView.ShowJoinPrivateLobbyPanel();

            sceneView.SetInteractable(true);
        }

        public async void OnHostSetupConfirmButtonPressed()
        {
            try
            {
                sceneView.SetInteractable(false);

                var relayJoinCode = await NetworkServiceManager.instance.InitializeHost(m_HostMaxPlayers);
                if (this == null) return;
                playerName = CloudSaveManager.instance.playerName;
                var lobby = await LobbyManager.instance.CreateLobby(m_HostLobbyName,
                    m_HostMaxPlayers, playerName, m_HostPrivateLobbyFlag, relayJoinCode);
                if (this == null) return;
                SceneManager.LoadScene("Lobby");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public void OnHostSetMaxPlayersTogglePressed(int maxPlayers)
        {
            m_HostMaxPlayers = maxPlayers;

            sceneView.SetMaxPlayers(maxPlayers);
        }

        public void OnHostSetPrivateLobbyTogglePressed()
        {
            m_HostPrivateLobbyFlag = true;

            sceneView.SetPrivateLobbyFlag(m_HostPrivateLobbyFlag);
        }

        public void OnHostSetPublicLobbyTogglePressed()
        {
            m_HostPrivateLobbyFlag = false;

            sceneView.SetPrivateLobbyFlag(m_HostPrivateLobbyFlag);
        }

        public void OnHostSetupRandomizeLobbyNameButtonPressed()
        {
            var oldLobbyName = m_HostLobbyName;

            do
            {
                m_HostLobbyName = LobbyNameManager.GenerateRandomName(playerName);
            }
            while (m_HostLobbyName == oldLobbyName);

            sceneView.SetLobbyName(m_HostLobbyName);

            m_IsLobbyNameValid = true;
        }

        public void OnGameSelectListItemButtonPressed(GameListItemView gameListItem)
        {
            var lobbyIndex = gameListItem.lobbyIndex;

            if (lobbyIndex == m_LobbyIndexSelected)
            {
                ClearLobbySelection();
            }
            else
            {
                UpdateLobbySelectionIndex(lobbyIndex);
            }
        }

        public void UpdateLobbySelectionIndex(int lobbyIndex)
        {
            m_LobbyIndexSelected = lobbyIndex;

            if (lobbyIndex < 0)
            {
                ClearLobbySelection();
            }
            else
            {
                sceneView.SetLobbyIndexSelected(lobbyIndex);
            }
        }

        // Called by view when filter causes the current selection to no longer be valid
        public void ClearLobbySelection()
        {
            m_LobbyIndexSelected = -1;

            sceneView.ClearLobbySelection();
        }

        public async void OnGameSelectJoinButtonPressed()
        {
            try
            {
                sceneView.SetInteractable(false);

                var lobbiesList = LobbyManager.instance.lobbiesList;
                if (m_LobbyIndexSelected >= 0 && m_LobbyIndexSelected <= lobbiesList.Count)
                {
                    var lobbyToJoin = lobbiesList[m_LobbyIndexSelected];
                    var lobbyJoined = await LobbyManager.instance.JoinLobby(lobbyToJoin.Id, playerName);
                    if (this == null) return;

                    // If lobby no longer exists (i.e. host left) then popup
                    if (lobbyJoined == null)
                    {
                        ShowLobbyNotFoundPopup();
                    }
                    else
                    {
                        await OpenLobby(lobbyJoined);
                   }
               }
            }
            catch (LobbyServiceException e) when (e.Reason == LobbyExceptionReason.LobbyNotFound)
            {
                ShowLobbyNotFoundPopup();
            }
            catch (LobbyServiceException e) when (e.Reason == LobbyExceptionReason.LobbyFull)
            {
                ShowLobbyFullPopup();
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

        public async void OnPrivateGameJoinButtonPressed()
        {
            try
            {
                if (joinPrivateLobbyPanel.isGameCodeValid)
                {
                    var lobbyJoined = await LobbyManager.instance.JoinPrivateLobby(
                        joinPrivateLobbyPanel.gameCode, playerName);
                    if (this == null) return;

                    if (lobbyJoined == null)
                    {
                        ShowInvalidCodePopup();
                        return;
                    }

                    await OpenLobby(lobbyJoined);
                }
            }
            catch (LobbyServiceException e) when (e.Reason == LobbyExceptionReason.LobbyNotFound)
            {
                ShowInvalidCodePopup();
            }
            catch (LobbyServiceException e) when (e.Reason == LobbyExceptionReason.LobbyFull)
            {
                ShowLobbyFullPopup();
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

        async Task InitializeRelayClient(Lobby lobbyJoined)
        {
            try
            {
                var relayJoinCode = lobbyJoined.Data[LobbyManager.k_RelayJoinCodeKey].Value;
                await NetworkServiceManager.instance.InitializeClient(relayJoinCode);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        async Task OpenLobby(Lobby lobbyJoined)
        {
            try
            {
                await InitializeRelayClient(lobbyJoined);
                if (this == null) return;

                SceneManager.LoadScene("Lobby");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        void ShowReturnToLobbyReasonPopupIfNecessary()
        {
            switch (ServerlessMultiplayerGameSampleManager.instance.returnToMenuReason)
            {
                case ServerlessMultiplayerGameSampleManager.ReturnToMenuReason.PlayerKicked:
                    ShowPlayerKickedPopup();
                    break;

                case ServerlessMultiplayerGameSampleManager.ReturnToMenuReason.LobbyClosed:
                    ShowLobbyClosedPopup();
                    break;

                case ServerlessMultiplayerGameSampleManager.ReturnToMenuReason.HostLeftGame:
                    ShowHostLeftGamePopup();
                    break;
            }

            ServerlessMultiplayerGameSampleManager.instance.ClearReturnToMenuReason();
        }

        void ShowInvalidCodePopup()
        {
            sceneView.ShowPopup("Invalid Game Code", "The Game Code you entered is invalid.\n\nPlease try again.");
        }

        void ShowLobbyNotFoundPopup()
        {
            sceneView.ShowPopup("Invalid Lobby", "The lobby you attempted to join no longer exists.\n\nPlease try again.");
        }

        void ShowLobbyFullPopup()
        {
            sceneView.ShowPopup("Lobby Full", "The lobby you attempted to join is full.\n\nPlease try a different lobby.");
        }

        void ShowPlayerKickedPopup()
        {
            sceneView.ShowPopup("Kicked", "The host has kicked you from the lobby.\n\nPlease rejoin or try a different lobby.");
        }

        void ShowLobbyClosedPopup()
        {
            sceneView.ShowPopup("Lobby Closed", "The lobby you joined has been closed.\n\nPlease try a different lobby.");
        }

        void ShowHostLeftGamePopup()
        {
            sceneView.ShowPopup("Host Left", "The host has left the game causing it to be aborted.\n\nPlease try a different game.");
        }


        public async void OnConfirmNameButtonPressed()
        {
            Debug.Log("OnConfirmNameButtonPressed called");

            string name;

            // 1. If player already has a name, assume we're in in-game profile rename flow
            if (!string.IsNullOrEmpty(CloudSaveManager.instance.playerName))
            {
                // Try to close the first-time panel just in case it's still open
                if (firstTimePanel != null && firstTimePanel.activeSelf)
                {
                    firstTimePanel.SetActive(false);
                }

                // 2. Use the regular in-game name input field
                name = nameEntryField.text.Trim();
                if (string.IsNullOrEmpty(name)) return;

                await CloudSaveManager.instance.SavePlayerNameAsync(name);
                playerName = name;

                Debug.Log($"[Rename] Player name changed to: {playerName}");
            }
            else
            {
                // 3. First-time player flow: use the first-time profile input field
                name = firstTimeProfileNameInputField.text.Trim();
                if (string.IsNullOrEmpty(name)) return;

                await CloudSaveManager.instance.SavePlayerNameAsync(name);
                Debug.Log($"[DEBUG] Just saved name: {name}");

                //  Wait for name to sync properly before using it
                int tries = 0;
                while (string.IsNullOrEmpty(CloudSaveManager.instance.playerName) && tries++ < 20)
                {
                    Debug.Log("[VivoxLogin] Waiting for playerName to sync...");
                    await Task.Delay(100);
                    await CloudSaveManager.instance.LoadAndCacheData();
                }

                playerName = CloudSaveManager.instance.playerName;
                Debug.Log($"[First Time] Final resolved name: {playerName}");

                if (firstTimePanel != null) firstTimePanel.SetActive(false);
            }

            // 4. Re-login to Vivox with new name
            await VivoxService.Instance.LogoutAsync();
            await VivoxManager.Instance.InitializeVivoxServiceAsync();
            await VivoxManager.Instance.LoginToVivoxAsync(playerName);
            // await VivoxService.Instance.JoinGroupChannelAsync("Lobby", ChatCapability.TextAndAudio);

            //  Ensure the player joins the Lobby channel through VivoxChatUI
            var chatUI = FindFirstObjectByType<VivoxChatUI>();
            if (chatUI != null)
                await chatUI.InitVivoxChatAsync("Lobby");

            // 5. Update UI
            ShowMainMenu();
        }
        public async void TogglePerkShopPanel() // New!
        {
            if (!WeeklyPerkManager.IsReady)
            {
                Debug.Log("[Shop] Waiting for WeeklyPerkManager to finish loading...");
                while (!WeeklyPerkManager.IsReady)
                    await Task.Yield(); // Wait a frame
            }
            bool isActive = perkShopPanel.activeSelf;
            perkShopPanel.SetActive(!isActive);
        }
        public void ExitGame()
        {
            Application.Quit();
        }
            
    }
}
