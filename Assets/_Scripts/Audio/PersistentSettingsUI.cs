using UnityEngine;

public class PersistentSettingsUI : MonoBehaviour
{
    private static PersistentSettingsUI instance; // New!

    private void Awake()
    {
        if (instance != null)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }
}
