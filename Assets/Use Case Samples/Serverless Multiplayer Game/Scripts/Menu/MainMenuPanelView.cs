using TMPro;
using UnityEngine;
using UnityEngine.UI; // New!

namespace Unity.Services.Samples.ServerlessMultiplayerGame
{
    public class MainMenuPanelView : PanelViewBase
    {
        [SerializeField] TextMeshProUGUI playerName;
        [SerializeField] TextMeshProUGUI loggedInAsName;

        [Header("Menu Buttons")] // New!
        [SerializeField] private Button quickStartButton;   // New!
        [SerializeField] private Button hostGameButton;     // New!
        [SerializeField] private Button joinPublicButton;   // New!
        [SerializeField] private Button joinPrivateButton;  // New!

        void Awake()
        {
            // Lock all buttons on startup
            quickStartButton.interactable = false;
            hostGameButton.interactable = false;
            joinPublicButton.interactable = false;
            joinPrivateButton.interactable = false;
        }

        public void SetLocalPlayerName(string localPlayerName)
        {
            if (LogControl.Debug_Lvl2)
                Debug.Log($"Setting UI name to: {localPlayerName}");

            playerName.SetText(localPlayerName);
            loggedInAsName.SetText(localPlayerName);
        }

        // Called ONLY by Vivox once Lobby channel is ready
        public void SetQuickStartInteractable(bool state)
        {
            quickStartButton.interactable = state;

            // Host/Join buttons follow Quick Start
            hostGameButton.interactable = state;
            joinPublicButton.interactable = state;
            joinPrivateButton.interactable = state;
        }
    }
}
