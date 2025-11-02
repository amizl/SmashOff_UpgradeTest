using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

public class PerkSyncManager : NetworkBehaviour
{
    public static PerkSyncManager Instance { get; private set; }

    // Two-player storage (host=P1, client=P2)
    private readonly List<string> perksP1 = new List<string>();     // New!
    private readonly List<string> perksP2 = new List<string>();     // New!
    private bool p1Ready = false;                                   // New!
    private bool p2Ready = false;                                   // New!

    public bool BothReadyServer => p1Ready && p2Ready;              // New!
    public bool BothReadyClient { get; private set; }               // New!

    private void Awake()
    {
        Instance = this;                                            // New!
    }
    private void Start()
    {
        var no = GetComponent<NetworkObject>();
        Debug.Log($"[PerkSync] Start; Has NO={no != null}, IsSpawned={IsSpawned}, IsServer={IsServer}, IsClient={IsClient}");
    }

    // Clean slate; safe to call often
    public void ClearAll()                                          // New!
    {
        perksP1.Clear();
        perksP2.Clear();
        p1Ready = p2Ready = false;
        BothReadyClient = false;
    }

    // Host sets its own perks directly
    public void ServerSetHostPerks(List<string> ids)                // New!
    {
        if (!IsServer) return;
        perksP1.Clear();
        if (ids != null) perksP1.AddRange(ids);
        p1Ready = true;
        Debug.Log($"[PerkSync][Host] P1 loaded {perksP1.Count}: {string.Join(",", perksP1)}"); // New!
        TryNotifyBothReady();
    }

    [ServerRpc(RequireOwnership = false)]
    public void ReportUnlockedPerksServerRpc(string packed, ServerRpcParams rpcParams = default)
    {
        if (!IsServer) return;

        var sender = rpcParams.Receive.SenderClientId;
        var list = ParsePacked(packed);

        // Use the static constant on the type (not the instance property)
        ulong serverId = Unity.Netcode.NetworkManager.ServerClientId;

        if (sender == serverId) { perksP1.Clear(); perksP1.AddRange(list); p1Ready = true; }
        else { perksP2.Clear(); perksP2.AddRange(list); p2Ready = true; }

        Debug.Log($"[PerkSync][Host] From client {sender}: {list.Count} → {string.Join(",", list)}");
        TryNotifyBothReady();
    }

    private void TryNotifyBothReady()
    {
        if (!IsServer) return;
        Debug.Log($"[PerkSync][Host] Ready? P1={p1Ready} P2={p2Ready}"); // New!
        if (!(p1Ready && p2Ready)) return;

        var p1Packed = string.Join(",", perksP1);
        var p2Packed = string.Join(",", perksP2);
        PerkListsReadyClientRpc(p1Packed, p2Packed);
        Debug.Log("[PerkSync] Both perk lists ready; gameplay may start.");
    }

    [ClientRpc]
    private void PerkListsReadyClientRpc(string p1Packed, string p2Packed) // New!
    {
        BothReadyClient = true;
        _cachedP1 = ParsePacked(p1Packed);
        _cachedP2 = ParsePacked(p2Packed);
    }

    public IReadOnlyList<string> GetPerksForOwner(ulong ownerClientId)    // New!
        => ownerClientId == 0 ? perksP1 : perksP2;

    // ---------- Compatibility shims (for existing code) ----------
    public bool TryGetPlayerId(ulong clientId, out string playerId)       // New!
    {
        // Scene-local stable IDs; sufficient for logs or older code paths.
        playerId = (clientId == 0) ? "Player1" : "Player2";
        return true;
    }

    public List<string> GetPerks(string playerId)                          // New!
    {
        if (playerId == "Player1") return new List<string>(perksP1);
        if (playerId == "Player2") return new List<string>(perksP2);
        return new List<string>();
    }

    public bool HasPerk(string playerId, string perkId)                    // New!
    {
        var list = GetPerks(playerId);
        return list != null && list.Contains(perkId);
    }

    public bool HasPerk(ulong ownerClientId, string perkId)                // New!
    {
        var list = GetPerksForOwner(ownerClientId);
        return list != null && list.Contains(perkId);
    }
    // -------------------------------------------------------------

    private static List<string> _cachedP1 = new List<string>();            // New!
    private static List<string> _cachedP2 = new List<string>();            // New!

    private static List<string> ParsePacked(string packed)                 // New!
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(packed)) return list;
        foreach (var s in packed.Split(','))
        {
            var id = s.Trim();
            if (!string.IsNullOrEmpty(id)) list.Add(id);
        }
        return list;
    }
}
