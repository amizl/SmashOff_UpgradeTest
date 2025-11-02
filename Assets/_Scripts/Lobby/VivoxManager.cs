using UnityEngine;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Vivox;
using System.Threading.Tasks;
using Unity.Services.Samples.ServerlessMultiplayerGame;
using System;
using System.Threading;
using Object = UnityEngine.Object;
using System.Collections.Generic;

public class VivoxManager : MonoBehaviour
{
    public static VivoxManager Instance { get; private set; }

    readonly SemaphoreSlim _initLock = new(1, 1);
    bool _initDone;
    bool _loginInProgress;
    string _currentDisplayName;
    bool _shuttingDown;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else { Destroy(gameObject); }
    }

    async void Start()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
            await UnityServices.InitializeAsync();
    }

    public async Task InitializeVivoxServiceAsync()
    {
        if (_initDone) return;

        await _initLock.WaitAsync();
        try
        {
            if (_initDone) return;
            _initDone = true;

            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();

            while (!AuthenticationService.Instance.IsSignedIn)
                await Task.Delay(50);

            if (VivoxService.Instance == null)
            {
                if (LogControl.Debug_Lvl1)
                    Debug.LogError("[Vivox] VivoxService.Instance is null!");
                return;
            }

            while (string.IsNullOrEmpty(CloudSaveManager.instance.playerName))
            {
                if (LogControl.Debug_Lvl2)
                    Debug.Log("[VivoxManager] Waiting for player name to be set...");
                await Task.Delay(50);
            }

            _currentDisplayName = CloudSaveManager.instance.playerName;

            await VivoxService.Instance.InitializeAsync();
            if (LogControl.Debug_Lvl2)
                Debug.Log("[Vivox] Service initialized.");

            await LoginToVivoxAsync(_currentDisplayName);

            var mainMenu = FindFirstObjectByType<MainMenuPanelView>();
            mainMenu?.SetLocalPlayerName(_currentDisplayName);
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async Task LoginToVivoxAsync(string displayName = null)
    {
        if (_loginInProgress)
        {
            if (LogControl.Debug_Lvl2)
                Debug.LogWarning("[Vivox] Login already in progress — skipping.");
            return;
        }

        _loginInProgress = true;

        try
        {
            if (VivoxService.Instance.IsLoggedIn)
            {
                if (LogControl.Debug_Lvl2)
                    Debug.LogWarning("[Vivox] Forcing logout before login.");
                await VivoxService.Instance.LogoutAsync();
            }

            var options = new LoginOptions();
            if (!string.IsNullOrEmpty(displayName))
                options.DisplayName = displayName;

            await VivoxService.Instance.LoginAsync(options);
            _currentDisplayName = options.DisplayName;

            if (LogControl.Debug_Lvl2)
                Debug.Log($"[Vivox] Logged in as '{_currentDisplayName}'");

            var menu = FindFirstObjectByType<MainMenuPanelView>();
            if (menu != null) menu.SetLocalPlayerName(_currentDisplayName);
        }
        catch (Exception ex)
        {
            if (LogControl.Debug_Lvl1)
                Debug.LogError($"Vivox login failed: {ex.Message}");
        }
        finally
        {
            _loginInProgress = false;
        }
    }

    public async Task LogoutVivoxAsync() => await VivoxService.Instance.LogoutAsync();

    void OnApplicationQuit()
    {
        if (VivoxService.Instance?.IsLoggedIn == true)
            _ = VivoxService.Instance.LogoutAsync();
    }

    public async Task JoinChannelAsync(string channelName)
    {
        await WaitForLoginAsync();

        if (VivoxService.Instance == null) return;

        await LeaveChannelSafeAsync(channelName);

        try
        {
            var cap = channelName == "Lobby" ? ChatCapability.TextOnly : ChatCapability.TextAndAudio;
            await VivoxService.Instance.JoinGroupChannelAsync(channelName, cap);

            if (LogControl.Debug_Lvl2)
                Debug.Log($"[Vivox] Joined channel: {channelName}");

            if (channelName == "Lobby")
                VivoxService.Instance.MuteInputDevice();
            else
                VivoxService.Instance.UnmuteInputDevice();

            var chatUI = Object.FindFirstObjectByType<VivoxChatUI>();
            if (chatUI != null) chatUI.SetCurrentChannel(channelName);
        }
        catch (Exception ex)
        {
            if (ex.Message.Contains("Session has been deleted"))
            {
                if (LogControl.Debug_Lvl2)
                    Debug.LogWarning($"[Vivox] Join failed: session was deleted. Skipping join to {channelName}.");
            }
            else
            {
                if (LogControl.Debug_Lvl1)
                    Debug.LogError($"JoinChannelAsync failed: {ex.Message}");
            }
        }
    }

    public async Task LeaveChannelAsync(string channelName)
    {
        if (VivoxService.Instance == null) return;

        if (VivoxService.Instance.ActiveChannels.ContainsKey(channelName))
        {
            try
            {
                await VivoxService.Instance.LeaveChannelAsync(channelName);
            }
            catch (Exception ex)
            {
                if (LogControl.Debug_Lvl2)
                    Debug.LogWarning($"[Vivox] Forced cleanup of channel {channelName} due to error: {ex.Message}");
            }

            _ = VivoxService.Instance.ActiveChannels.Remove(channelName, out _);
            if (LogControl.Debug_Lvl2)
                Debug.LogWarning($"[Vivox] Removed broken channel reference: {channelName}");
        }
    }

    public Task JoinVoiceChannelAsync(string channel) => JoinChannelAsync(channel);
    public Task JoinVoiceChannelSafeAsync(string c) => IsInChannel(c) ? Task.CompletedTask : JoinChannelAsync(c);
    public async Task LeaveChannelSafeAsync(string c) { if (IsInChannel(c)) await LeaveChannelAsync(c); }

    public bool IsInChannel(string c) => VivoxService.Instance.ActiveChannels.ContainsKey(c);

    public async void SetMicMute(bool muted)
    {
        if (VivoxService.Instance == null || !VivoxService.Instance.IsLoggedIn) return;
        await VivoxService.Instance.SetChannelTransmissionModeAsync(
            muted ? TransmissionMode.None : TransmissionMode.All);
    }

    public void SetOutputMute(bool muted)
    {
        if (VivoxService.Instance == null || !VivoxService.Instance.IsLoggedIn) return;
        if (muted) VivoxService.Instance.MuteOutputDevice();
        else VivoxService.Instance.UnmuteOutputDevice();
    }

    async Task WaitForLoginAsync()
    {
        int ticks = 0;
        while (!VivoxService.Instance.IsLoggedIn)
        {
            if (!_loginInProgress && !VivoxService.Instance.IsLoggedIn && ticks == 0)
                _ = LoginToVivoxAsync(_currentDisplayName);

            await Task.Delay(50);
            if (++ticks > 200)
            {
                if (LogControl.Debug_Lvl1)
                    Debug.LogError("VivoxManager: Login timed-out.");
                break;
            }
        }
    }

    public async Task WaitUntilReadyAndInChannelAsync(string channelName)
    {
        await WaitForLoginAsync();
        if (!IsInChannel(channelName))
            await JoinChannelAsync(channelName);
    }

    public int GetLobbyParticipantCount() //Correct final version
    {
        if (VivoxService.Instance != null &&
            VivoxService.Instance.ActiveChannels.TryGetValue("Lobby", out var lobbyChannel))
        {
            return lobbyChannel.Count;
        }

        return 0;
    }

    async void OnDestroy()
    {
        if (_shuttingDown) return;
        _shuttingDown = true;

        try
        {
            if (VivoxService.Instance?.IsLoggedIn == true)
                await VivoxService.Instance.LogoutAsync();
        }
        catch (Exception e)
        {
            if (LogControl.Debug_Lvl1)
                Debug.LogException(e);
        }
    }
}
