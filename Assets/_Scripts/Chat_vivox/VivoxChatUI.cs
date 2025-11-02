using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using Unity.Services.Authentication;
using Unity.Services.Samples.ServerlessMultiplayerGame;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class VivoxChatUI : MonoBehaviour, IPointerClickHandler
{
    [Header("Blocked Users")]
    public Button blockedUsersButton; // New name for clarity
    //public GameObject SettingsPanel;
    [Header("User Count")]
    public TMP_Text userCountText;

    [Header("Voice Controls")]
    public Button muteButton;
    public Button leaveButton;
    public TMP_Text statusLabel;

    [Header("Text Chat")]
    public TMP_InputField messageInput;
    public Button sendButton;
    public TMP_Text chatDisplay;
    public ScrollRect scrollRect;

    [Header("Blocklist UI")] // New!
    public GameObject blockedListPanel; // Assign your “Blocked Users” panel in Inspector // New!
    public Transform blockedListContainer; // Content parent for entries // New!
    public GameObject blockedEntryPrefab; // Prefab with TMP_Text + “Unblock” button // New!

    private bool isMuted = false;
    private string currentChannelName;
    private MainMenuPanelView menu;

    // --- Blocklist system --- //
    private const string BLOCKLIST_KEY = "BlockedPlayers"; // New!
    private static readonly List<BlockedPlayer> s_BlockedPlayers = new List<BlockedPlayer>();


    // New!
    [Serializable]
    private class BlockedPlayer
    {
        public string Id;
        public string Name;
        public BlockedPlayer(string id, string name)
        {
            Id = id;
            Name = name;
        }
    }

    private void Start()
    {
        menu = FindFirstObjectByType<MainMenuPanelView>();

        if (VivoxManager.Instance == null)
        {
            Debug.LogError("VivoxManager.Instance is null. Ensure it's added to the scene.");
            return;
        }

        chatDisplay.raycastTarget = true;

        VivoxService.Instance.ChannelMessageReceived += OnChannelMessageReceived;
        muteButton.onClick.AddListener(ToggleMute);
        leaveButton.onClick.AddListener(async () => await VivoxManager.Instance.LeaveChannelSafeAsync(currentChannelName));
        sendButton.onClick.AddListener(SendMessage);

        messageInput.lineType = TMP_InputField.LineType.SingleLine;
        messageInput.onSubmit.AddListener(_ =>
        {
            SendMessage();
            messageInput.ActivateInputField();
        });

        // on Blocked button click (renamed from SettingsButton)
        blockedUsersButton.onClick.AddListener(() =>
        {
            if (blockedListPanel == null)
                blockedListPanel = GameObject.Find("Settings/BlockedListPanel");

            bool shouldShow = !(blockedListPanel != null && blockedListPanel.activeSelf);

            if (blockedListPanel != null)
                blockedListPanel.SetActive(shouldShow);
        });

        LoadBlockList(); // keep
        UpdateStatus("Chat Ready (waiting for explicit channel join)"); // keep
    }


    private void Update()
    {
        if (messageInput.isFocused && Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            SendMessage();
            messageInput.ActivateInputField();
        }

        UpdateParticipantCount();
    }

    private void OnDestroy()
    {
        if (VivoxService.Instance != null)
            VivoxService.Instance.ChannelMessageReceived -= OnChannelMessageReceived;
    }

    private void OnChannelMessageReceived(VivoxMessage message)
    {
        // Ignore messages from blocked players
        if (!string.IsNullOrEmpty(message.SenderPlayerId) &&s_BlockedPlayers.Exists(p => p.Id == message.SenderPlayerId))
            return;

        bool isLocal = message.SenderPlayerId == AuthenticationService.Instance.PlayerId;
        string displayName = isLocal ? "YOU" : message.SenderDisplayName;

        if (isLocal)
        {
            AppendMessage(null, $"{displayName}: {message.MessageText}");
        }
        else
        {
            string linkedName = $"<link=\"{message.SenderPlayerId}\"><color=#291C07><u>{EscapeRichText(displayName)}</u></color></link>";
            AppendMessage(message.SenderPlayerId, $"{linkedName}: {EscapeRichText(message.MessageText)}");
        }
    }

    private void ToggleMute()
    {
        isMuted = !isMuted;
        try
        {
            if (isMuted)
                VivoxService.Instance.MuteInputDevice();
            else
                VivoxService.Instance.UnmuteInputDevice();

            UpdateStatus(isMuted ? "Muted" : "Unmuted");
        }
        catch (Exception ex)
        {
            Debug.LogError($"Vivox mute toggle failed: {ex.Message}");
        }
    }

    private async void SendMessage()
    {
        string msg = messageInput.text?.Trim();
        if (string.IsNullOrEmpty(msg) || string.IsNullOrEmpty(currentChannelName))
            return;

        messageInput.text = string.Empty;

        try
        {
            await VivoxManager.Instance.WaitUntilReadyAndInChannelAsync(currentChannelName);
            await VivoxService.Instance.SendChannelTextMessageAsync(currentChannelName, msg);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[VivoxChatUI] Send failed: {ex.Message}");
        }
    }

    public void AppendMessage(string playerId, string message, bool isSystem = false)
    {
        if (!isSystem && !string.IsNullOrEmpty(playerId) && s_BlockedPlayers.Exists(p => p.Id == playerId))
            return;


        chatDisplay.text += message + "\n";
        Canvas.ForceUpdateCanvases();
        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 0;
    }

    private void UpdateStatus(string message)
    {
        if (statusLabel != null)
            statusLabel.text = message;
    }

    public void SetCurrentChannel(string channelName)
    {
        currentChannelName = channelName;
        UpdateStatus("Connected to: " + channelName);
        if (channelName == "Lobby")
        {
            var menu = FindFirstObjectByType<MainMenuPanelView>();
            menu?.SetQuickStartInteractable(true);
        }
    }

    public async Task InitVivoxChatAsync(string channelName)
    {
        await VivoxManager.Instance.JoinVoiceChannelSafeAsync(channelName);
        SetCurrentChannel(channelName);
        UpdateStatus($"Connected to: {channelName}");
    }

    private void UpdateParticipantCount()
    {
        if (userCountText != null)
            userCountText.text = $"Users in chat: {VivoxManager.Instance.GetLobbyParticipantCount()}";
    }

    // --- Detect clicks on names --- //
    public void OnPointerClick(PointerEventData eventData)
    {
        if (chatDisplay == null) return;

        int linkIndex = TMP_TextUtilities.FindIntersectingLink(chatDisplay as TMP_Text, eventData.position, eventData.pressEventCamera);
        if (linkIndex == -1) return;

        TMP_LinkInfo linkInfo = chatDisplay.textInfo.linkInfo[linkIndex];
        string playerId = linkInfo.GetLinkID();
        string playerName = linkInfo.GetLinkText();

        if (string.IsNullOrEmpty(playerId))
            return;

        ShowConfirmPopup(playerId, playerName); // New!
    }

    // --- Confirmation popup --- //
    private void ShowConfirmPopup(string playerId, string playerName) // New!
    {
        string action = s_BlockedPlayers.Exists(p => p.Id == playerId) ? "unblock" : "block";
        bool confirm = UnityEditor.EditorUtility.DisplayDialog("Confirm", $"Do you want to {action} {playerName}?", "Yes", "Cancel");

        if (confirm)
            ToggleBlock(playerId, playerName);
    }

    private void ToggleBlock(string playerId, string playerName)
    {
        bool isNowBlocked;

        var existing = s_BlockedPlayers.Find(p => p.Id == playerId);
        if (existing != null)
        {
            s_BlockedPlayers.Remove(existing);
            isNowBlocked = false;
        }
        else
        {
            s_BlockedPlayers.Add(new BlockedPlayer(playerId, playerName));
            isNowBlocked = true;

            // New! Remove all previous messages from this player
            chatDisplay.text = RemoveMessagesFromPlayer(chatDisplay.text, playerName);
        }

        SaveBlockList();
        RefreshBlockedListUI();
        AppendMessage(null, $"<color=#76402E>{playerName} {(isNowBlocked ? "blocked" : "unblocked")}.</color>", true);
    }

    private string RemoveMessagesFromPlayer(string chatText, string playerName)
    {
        var lines = chatText.Split('\n');
        System.Text.StringBuilder filtered = new System.Text.StringBuilder();

        foreach (var line in lines)
        {
            // Match lines that contain the TMP <link="playerId"> or the plain playerName:
            bool fromThisPlayer =
                line.Contains($"<link=\"{playerName}") ||  // matches link by ID
                line.Contains($">{playerName}</u></color></link>:") || // matches name link
                line.StartsWith($"{playerName}:"); // plain text fallback

            if (!fromThisPlayer)
                filtered.AppendLine(line);
        }

        return filtered.ToString();
    }




    private void SaveBlockList()
    {
        List<string> data = new List<string>();
        foreach (var p in s_BlockedPlayers)
            data.Add($"{p.Id}|{p.Name}");
        PlayerPrefs.SetString(BLOCKLIST_KEY, string.Join(",", data));
        PlayerPrefs.Save();
    }


    private void LoadBlockList()
    {
        s_BlockedPlayers.Clear();
        string raw = PlayerPrefs.GetString(BLOCKLIST_KEY, "");
        foreach (var entry in raw.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = entry.Split('|');
            if (parts.Length == 2)
                s_BlockedPlayers.Add(new BlockedPlayer(parts[0], parts[1]));
        }
        RefreshBlockedListUI();
    }

    // --- Blocklist panel management --- //
    public void RefreshBlockedListUI() // New!
    {
        if (blockedListPanel == null || blockedListContainer == null || blockedEntryPrefab == null)
            return;

        foreach (Transform child in blockedListContainer)
            Destroy(child.gameObject);

      foreach (var player in s_BlockedPlayers)
{
    GameObject entry = Instantiate(blockedEntryPrefab, blockedListContainer);
    TMP_Text label = entry.GetComponentInChildren<TMP_Text>();
    label.text = $"Blocked: {player.Name}";

    Button btn = entry.GetComponentInChildren<Button>();
    btn.onClick.AddListener(() => ToggleBlock(player.Id, player.Name));
}
    }

    static string EscapeRichText(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        return input.Replace("<", "&lt;").Replace(">", "&gt;");
    }
}
