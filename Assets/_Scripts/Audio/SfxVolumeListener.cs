using UnityEngine;

public class SfxVolumeListener : MonoBehaviour
{
    private AudioSource audioSource;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    void OnEnable()
    {
        AudioManager.GetInstance().OnSfxVolumeChanged += HandleVolumeChanged;
        // Set initial volume to match AudioManager's current value
        if (audioSource != null)
            audioSource.volume = AudioManager.GetInstance().GetComponent<AudioSource>().volume;
    }

    void OnDisable()
    {
        AudioManager.GetInstance().OnSfxVolumeChanged -= HandleVolumeChanged;
    }

    void HandleVolumeChanged(float newVolume)
    {
        if (audioSource != null)
            audioSource.volume = newVolume;
    }
}