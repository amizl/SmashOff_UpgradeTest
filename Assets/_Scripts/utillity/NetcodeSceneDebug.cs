using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class NetcodeSceneDebug : MonoBehaviour
{
    private void Start()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.SceneManager.OnSceneEvent += HandleSceneEvent;
        }
        else
        {
            Debug.LogWarning("[NetcodeSceneDebug] No NetworkManager found in Start()");
        }
    }
    private void OnDisable()
    {
        NetworkManager.Singleton.SceneManager.OnSceneEvent -= HandleSceneEvent;
    }

    private void HandleSceneEvent(SceneEvent sceneEvent)
    {
        // This fires on both host and client for all scene events (load, unload, sync, etc.)
        Debug.Log($"[SceneDebugListener] {sceneEvent.SceneName} => {sceneEvent.SceneEventType}");
    }
    // For a two-player game, this flag indicates when the client (non‑host) has finished loading.
    private bool clientLoaded = false;

    private void Awake()
    {
        // Ensure this object persists across scene loads.
        DontDestroyOnLoad(gameObject);

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
        {
            // Subscribe to the load complete event.
            NetworkManager.Singleton.SceneManager.OnLoadComplete += OnLoadCompleteCallback;

            // Log client connection and disconnection events.
            NetworkManager.Singleton.OnClientConnectedCallback += (clientId) =>
            {
                Debug.Log($"[NetcodeSceneDebug] OnClientConnected: clientId={clientId}");
            };

            NetworkManager.Singleton.OnClientDisconnectCallback += (clientId) =>
            {
                Debug.Log($"[NetcodeSceneDebug] OnClientDisconnect: clientId={clientId}");
            };
        }
    }

    private void OnLoadCompleteCallback(ulong clientId, string sceneName, LoadSceneMode mode)
    {
        Debug.Log($"[NetcodeSceneDebug] OnLoadComplete: client {clientId} loaded scene '{sceneName}' in mode {mode}.");

        // Check only for the target scene.
        if (sceneName == "SmashOff")
        {
            // If running as host, we want to detect the client's callback (ignoring the host's own callback).
            if (NetworkManager.Singleton.IsHost)
            {
                if (clientId != NetworkManager.Singleton.LocalClientId)
                {
                    Debug.Log($"[NetcodeSceneDebug] Host detected that client {clientId} has finished loading {sceneName}.");
                    clientLoaded = true;
                    ExecuteHostPostLoadLogic();
                }
            }
            else
            {
                // On the client, simply log the event or execute client-specific logic.
                Debug.Log("[NetcodeSceneDebug] This client finished loading SmashOff scene!");
            }
        }
    }

    private void ExecuteHostPostLoadLogic()
    {
        // In a two-player game, once the host knows that the client has loaded, it can run its post-load logic.
        if (clientLoaded)
        {
            Debug.Log("[NetcodeSceneDebug] All required players have loaded SmashOff. Host executing post-load logic...");
            // Insert any host-specific post-load logic here.
            // For example: hide the lobby UI, start a game timer, or initialize game state.
        }
    }

    private void OnDestroy()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
        {
            NetworkManager.Singleton.SceneManager.OnLoadComplete -= OnLoadCompleteCallback;
        }
    }
   
}
