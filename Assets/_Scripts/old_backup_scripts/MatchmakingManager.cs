using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Unity.Services.Samples.ServerlessMultiplayerGame;
using Unity.Services.Lobbies.Models;
using Unity.Netcode;

public class MatchmakingManager : MonoBehaviour
{
    public static MatchmakingManager Instance { get; private set; }

    [Header("Menu scene + button")]
    [SerializeField] private string menuSceneName = "ServerlessMultiplayerGameSample";
    [SerializeField] private Button autoJoinButton;                  // assign in Menu scene if you can
    [SerializeField] private string autoJoinButtonName = "AutoJoinButton"; // fallback name lookup

    public static bool AutoReadyFlag { get; set; } = false;

    void Awake()
    {
        if (Instance == null) { Instance = this; DontDestroyOnLoad(gameObject); }
        else { Destroy(gameObject); return; }

        SceneManager.sceneLoaded += OnSceneLoaded;

        // If button is already present (first boot), wire it now
        TryWireButton();
        Debug.Log("[AutoJoin] MatchmakingManager Awake.");
    }

    void OnDestroy()
    {
        if (Instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
        if (autoJoinButton != null) autoJoinButton.onClick.RemoveListener(OnClickAutoJoin);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Only do cleanup/rewire when we're back on the menu
        if (scene.name == menuSceneName)
        {
            AutoReadyFlag = false;

            // Make sure NGO is fully stopped before a new quick match
            if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsClient || NetworkManager.Singleton.IsHost))
            {
                NetworkManager.Singleton.Shutdown();
                Debug.Log("[AutoJoin] Ensured NetworkManager shutdown on MENU load.");
            }

            // UI can spawn a frame later — wire after one frame, retry briefly
            StartCoroutine(WireButtonWhenReady());
        }
    }

    private System.Collections.IEnumerator WireButtonWhenReady()
    {
        yield return null; // wait 1 frame
        float t = 0f;
        while (autoJoinButton == null && t < 1f) // retry up to ~1s
        {
            TryWireButton(silentIfMissing: true);
            if (autoJoinButton != null) break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        if (autoJoinButton != null)
        {
            autoJoinButton.onClick.RemoveListener(OnClickAutoJoin);
            autoJoinButton.onClick.AddListener(OnClickAutoJoin);
            Debug.Log("[AutoJoin] (Re)wired AutoJoin button after menu load.");
        }
        else
        {
            Debug.LogWarning("[AutoJoin] AutoJoin button not found in MENU scene.");
        }
    }

    private void TryWireButton(bool silentIfMissing = false)
    {
        if (autoJoinButton == null)
        {
            var go = GameObject.Find(autoJoinButtonName);
            if (go != null) autoJoinButton = go.GetComponent<Button>();
        }

        if (autoJoinButton != null)
        {
            autoJoinButton.onClick.RemoveListener(OnClickAutoJoin);
            autoJoinButton.onClick.AddListener(OnClickAutoJoin);
            Debug.Log("[AutoJoin] (Re)wired AutoJoin button.");
        }
        else if (!silentIfMissing)
        {
            Debug.LogWarning("[AutoJoin] AutoJoin button not found in this scene.");
        }
    }

    // --- Your existing OnClickAutoJoin implementation below ---
    public async void OnClickAutoJoin()
    {
        Debug.Log("[AutoJoin] Button clicked, starting quick match...");
        AutoReadyFlag = true;

        string playerName = CloudSaveManager.instance.playerName;

        try
        {
            var lobbies = await LobbyManager.instance.GetUpdatedLobbiesList();
            var openLobby = lobbies.FirstOrDefault(l => l.Players.Count < l.MaxPlayers);

            if (openLobby != null)
            {
                Debug.Log($"[AutoJoin] Found lobby {openLobby.Name}, joining...");
                Lobby joined = await LobbyManager.instance.JoinLobby(openLobby.Id, playerName);

                if (joined?.Data != null &&
                    joined.Data.TryGetValue("relayJoinCode", out var relayCodeKV) &&
                    !string.IsNullOrEmpty(relayCodeKV.Value))
                {
                    string relayCode = relayCodeKV.Value;
                    Debug.Log($"[AutoJoin] Using relay join code from lobby: {relayCode}");
                    await NetworkServiceManager.instance.InitializeClient(relayCode);
                }
                else
                {
                    Debug.LogError("[AutoJoin] Joined lobby but no relayJoinCode in Lobby.Data!");
                }

                await LobbyManager.instance.ToggleReadyState(); // auto-ready (client)
                Debug.Log("[AutoJoin] Auto-ready pressed (client).");
            }
            else
            {
                Debug.Log("[AutoJoin] No lobby found, creating one...");
                string relayCode = await NetworkServiceManager.instance.InitializeHost(2);

                await LobbyManager.instance.CreateLobby(
                    $"FlashLobby_{UnityEngine.Random.Range(1000, 9999)}",
                    2,
                    playerName,
                    false,
                    relayCode
                );

                await LobbyManager.instance.ToggleReadyState(); // auto-ready (host)
                Debug.Log("[AutoJoin] Auto-ready pressed (host).");
            }

            SceneManager.LoadScene("Lobby");
        }
        catch (Exception ex)
        {
            Debug.LogError("[AutoJoin] Failed: " + ex);
        }
    }
}
