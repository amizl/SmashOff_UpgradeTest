
using System;                              
using Unity.Netcode;
using UnityEngine;

public class ResourceManager : NetworkBehaviour
{
    public static ResourceManager Instance { get; private set; }

    // New! Broadcast whenever resources change (any side)
    public static event Action ResourcesChanged;                
    private static void RaiseChanged() => ResourcesChanged?.Invoke(); 

    // Centralized resource management with NetworkVariables
    private NetworkVariable<int> player1Resources =
        new NetworkVariable<int>(5, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private NetworkVariable<int> player2Resources =
        new NetworkVariable<int>(5, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    private const int startingResources = 5; // Adjust as needed

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    // Helper to read the correct field
    public int GetResources(GamePlayer player)
    {
        if (!IsSpawned) return 0;
        return (player == GamePlayer.Player1) ? player1Resources.Value : player2Resources.Value;
    }

    [ServerRpc(RequireOwnership = false)]
    public void AddResourcesServerRpc(GamePlayer player, int amount)
    {
        if (!IsServer) return;

        // Update netvars for that player
        if (player == GamePlayer.Player1)
            player1Resources.Value += amount;
        else
            player2Resources.Value += amount;

        RaiseChanged(); // New! notify subscribers (clients update their own UI)
    }

    // New! Optional: client request wrapper to spend from client code
    [ServerRpc(RequireOwnership = false)]                                  // New!
    public void SpendResourcesServerRpc(GamePlayer player, int amount)     // New!
    {                                                                       // New!
        SpendResources(player, amount);                                     // New!
        // No extra RaiseChanged() here; SpendResources() already does it.  // New!
    }                                                                       // New!

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        // Only the server sets up (or resets) initial resource values
        if (IsServer)
        {
            player1Resources.Value = startingResources;
            player2Resources.Value = startingResources;
        }

        // New! When netvars change on any peer, raise the event (no UI calls here)
        player1Resources.OnValueChanged += (_, __) => RaiseChanged();       // New!
        player2Resources.OnValueChanged += (_, __) => RaiseChanged();       // New!

        RaiseChanged(); // New! initial notify so UI can draw current values
    }

    public bool SpendResources(GamePlayer player, int amount)
    {
        if (!IsServer) return false; // Only the server modifies resources

        if (GetResources(player) >= amount)
        {
            if (player == GamePlayer.Player1)
                player1Resources.Value -= amount;
            else
                player2Resources.Value -= amount;

            RaiseChanged(); // New! notify after mutation
            return true;
        }
        return false;
    }

    public void ResetResources()
    {
        player1Resources.Value = startingResources;
        player2Resources.Value = startingResources;
        RaiseChanged(); // New! notify after reset
    }

    // ============================
    // Removed old UI-coupled code:
    // ============================
    // [ClientRpc]
    // private void UpdateResourceClientRpc()
    // {
    //     TurnManager.Instance.UpdateResourceUI();
    // }
    //
    // private void UpdateUI()
    // {
    //     if (TurnManager.Instance != null)
    //         TurnManager.Instance.UpdateResourceUI();
    // }
}
