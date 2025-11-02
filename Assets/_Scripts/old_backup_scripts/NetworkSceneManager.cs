using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.Collections;

public class NetworkSceneManager : MonoBehaviour
{
    private bool isLoaded =false;
    private int counter = 0;
    public static NetworkSceneManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    IEnumerator Start()
    {
        yield return null; // Wait one frame
      
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
        {
            Debug.Log("SceneManager is now available!");
        }
        else
        {
            Debug.LogError("SceneManager is still NULL!");
        }
    }
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.S))
        {
            Debug.Log($"SceneManager initialized? {NetworkManager.Singleton.SceneManager != null}");
            if (NetworkManager.Singleton.IsServer) // New! Make sure only the server initiates the load
            {
                Instance.LoadGameScene("Test_scene"); // New! Load scene for all clients
            }
        }
    }

    private void OnSceneEvent(SceneEvent sceneEvent)
    {
        // Log all scene events for debugging
        Debug.Log($"[NetworkSceneManager] Scene Event: {sceneEvent.SceneEventType} for {sceneEvent.SceneName}");

        // You can handle specific events if needed
        switch (sceneEvent.SceneEventType)
        {
            case SceneEventType.Load:
                Debug.Log($"[NetworkSceneManager] Scene load started: {sceneEvent.SceneName}");
                break;
            case SceneEventType.LoadComplete:
                Debug.Log($"[NetworkSceneManager] Scene load completed for client {sceneEvent.ClientId}: {sceneEvent.SceneName}");
                break;
            case SceneEventType.LoadEventCompleted:
                Debug.Log($"[NetworkSceneManager] Scene load event completed for all clients: {sceneEvent.SceneName}");
                break;
            case SceneEventType.Synchronize:
                Debug.Log($"[NetworkSceneManager] Scene synchronization started for client {sceneEvent.ClientId}: {sceneEvent.SceneName}");
                break;
            case SceneEventType.SynchronizeComplete:
                Debug.Log($"[NetworkSceneManager] Scene synchronization completed for client {sceneEvent.ClientId}: {sceneEvent.SceneName}");
                break;
        }
    }

    // NetworkSceneManager.cs
    public void LoadGameScene(string sceneName)
    {
        if (NetworkManager.Singleton.IsHost)
        {
            NetworkManager.Singleton.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            Debug.Log($"[NetworkSceneManager] Host is loading scene: {sceneName} for all clients"); // New!
        }
    }


    private void OnDestroy()
    {
        // Unregister events when this object is destroyed
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
        {
            NetworkManager.Singleton.SceneManager.OnSceneEvent -= OnSceneEvent;
        }
    }
}