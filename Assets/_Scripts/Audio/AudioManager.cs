using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using System;

public class AudioManager : MonoBehaviour
{
    private static AudioManager Instance; // Make Instance static to ensure it's shared across all instances
    AudioSource audioSource;
    
    [SerializeField] Toggle toggle_mute;
    [SerializeField] Slider slider;
    
    //Vivox mic toggle
    [SerializeField] private Toggle vivoxToggle;      
    [SerializeField] private GameObject micOnIcon;    
    [SerializeField] private GameObject micOffIcon;

    //incomving vivox audio
    [SerializeField] private Toggle voiceInToggle;
    //Audio system upgrade section
    [SerializeField] private Slider extraMasterSlider;  // Assign: Audio Settings/MasterVolume/Slider
    private bool syncingMaster = false; // New! prevents circular updates
    //// ================================
    ////  Settings Button & Audio Panel
    //// ================================
    [Header("Audio Settings UI")]
    [SerializeField] private Button settingsButton;  // New! Assign your new button here
    [SerializeField] private GameObject audioSettingsPanel;  // The existing "Audio Settings" panel under AudioManager/Canvas

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject); // Destroy duplicate instances
            return;
        }
    }
    // New! wait one frame so Vivox login finishes, then sync icons/mute
    private IEnumerator ResyncMicNextFrame()
    {
        while (VivoxManager.Instance == null ||
           Unity.Services.Vivox.VivoxService.Instance?.IsLoggedIn != true)
            yield return null;
        OnVivoxToggleChanged(vivoxToggle != null && vivoxToggle.isOn);
    }
void Start()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)                      // New!
        {
            Debug.LogError("[AudioManager] Missing AudioSource!");
            return;
        }

        // Prevent music from playing automatically
        audioSource.Stop();
        // Music/SFX mute toggle
        if (toggle_mute != null)
            toggle_mute.onValueChanged.AddListener(OnToggleValueChanged);

        // Master volume slider
        if (slider != null)
        {
            slider.value = audioSource.volume;
            slider.onValueChanged.AddListener(OnSliderValueChanged);
        }

        // Mic (input) Vivox toggle
        if (vivoxToggle != null)
        {
            // 1) Hook up the UI event
            vivoxToggle.onValueChanged.AddListener(OnVivoxToggleChanged);
            StartCoroutine(ResyncMicNextFrame());          // New!
            
            if (VivoxManager.Instance != null &&
                Unity.Services.Vivox.VivoxService.Instance?.IsLoggedIn == true)
            {
                bool micMuted = vivoxToggle.isOn;
                VivoxManager.Instance.SetMicMute(micMuted);
                if (micOnIcon != null) micOnIcon.SetActive(!micMuted);
                if (micOffIcon != null) micOffIcon.SetActive(micMuted);
            }
        }

        // Voice in (output) Vivox toggle
        if (voiceInToggle != null)
        {
            // 1) Hook up the UI event
            voiceInToggle.onValueChanged.AddListener(OnVoiceInToggleChanged);

            // 2) Sync initial Vivox output state if ready
            if (VivoxManager.Instance != null &&
                Unity.Services.Vivox.VivoxService.Instance?.IsLoggedIn == true)
            {
                bool outMuted = voiceInToggle.isOn;
                VivoxManager.Instance.SetOutputMute(outMuted);
            }
        }
        // --- New: link extra master slider (settings panel) ---
        if (extraMasterSlider != null)
        {
            extraMasterSlider.value = slider.value; // match initial value

            extraMasterSlider.onValueChanged.AddListener(value =>
            {
                if (syncingMaster) return;
                syncingMaster = true;
                slider.value = value;
                syncingMaster = false;
            });

            slider.onValueChanged.AddListener(value =>
            {
                if (syncingMaster) return;
                syncingMaster = true;
                extraMasterSlider.value = value;
                syncingMaster = false;
            });
        }
        if (settingsButton != null)
            settingsButton.onClick.AddListener(ToggleAudioSettings);
    }
    private void ToggleAudioSettings() // New!
    {
        if (audioSettingsPanel == null)
        {
            Debug.LogWarning("[AudioManager] No Audio Settings panel assigned!");
            return;
        }

        bool isActive = audioSettingsPanel.activeSelf;
        audioSettingsPanel.SetActive(!isActive);
        Debug.Log($"[AudioManager] Audio Settings {(isActive ? "closed" : "opened")}.");
    }

    private void OnVoiceInToggleChanged(bool isMuted)
    {
        if (VivoxManager.Instance != null)
            VivoxManager.Instance.SetOutputMute(isMuted);
        // optionally swap your speaker icon here...
    }
    // New Called whenever the mic toggle flips
    private void OnVivoxToggleChanged(bool isMuted)
    {
        // tell your VivoxManager to mute/unmute the local mic
 //       Debug.Log($"[AudioMgr] OnVivoxToggleChanged: {isMuted}");
        if (VivoxManager.Instance != null)
            VivoxManager.Instance.SetMicMute(isMuted);

        // swap which icon is visible
        if (micOnIcon != null && micOffIcon != null)
        {
            micOnIcon.SetActive(!isMuted);
            micOffIcon.SetActive(isMuted);
        }
    }
    // Corrected method signature for Toggle's onValueChanged event
    public void OnToggleValueChanged(bool isOn)
    {
        if (audioSource == null) return;                   // New
        audioSource.Stop();                                // New always clear
        if (!isOn) audioSource.Play();                     // New play only when un‑muted
    }

    public event Action<float> OnSfxVolumeChanged;

    // Corrected method signature for Slider's onValueChanged event
    public void OnSliderValueChanged(float value)
    {
        if (audioSource != null)
            audioSource.volume = value;
        OnSfxVolumeChanged?.Invoke(value);
    }
    public static AudioManager GetInstance() => Instance; // New! tidy one‑liner
    public void PlaySoundEffect(AudioClip clip)
    {
        if (clip != null && audioSource != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }
    void OnDestroy()
    {
        if (vivoxToggle != null) vivoxToggle.onValueChanged.RemoveListener(OnVivoxToggleChanged);
        if (toggle_mute != null) toggle_mute.onValueChanged.RemoveListener(OnToggleValueChanged);
        if (slider != null) slider.onValueChanged.RemoveListener(OnSliderValueChanged);
        if (voiceInToggle != null) voiceInToggle.onValueChanged.RemoveListener(OnVoiceInToggleChanged); 
    }

}
