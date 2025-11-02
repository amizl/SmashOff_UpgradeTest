using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class GoogleDriveVersionChecker : MonoBehaviour
{
    [SerializeField] private GameObject updatePanel;
    [SerializeField] private Button downloadButton;
    [SerializeField] private string downloadURL = "https://drive.google.com/file/d/1tZVirQG7CReMF2HWMS5UooYMeldJR_kK/view?usp=drive_link";
    [SerializeField] private string currentVersion = "1.0.0";
    [SerializeField] private string versionFileURL = "https://drive.google.com/uc?export=download&id=19XtOOymR2lfQCfyiKFe8Z7BkTRd_F853";
    [SerializeField] private TMP_Text messageText;

    void Start()
    {
        StartCoroutine(CheckVersion());
    }

    private IEnumerator CheckVersion()
    {
        using (UnityEngine.Networking.UnityWebRequest www = UnityEngine.Networking.UnityWebRequest.Get(versionFileURL))
        {
            yield return www.SendWebRequest();

            if (www.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                string latestVersion = www.downloadHandler.text.Trim();
                Debug.Log("Fetched latest version: " + latestVersion);

                if (latestVersion != currentVersion)
                {
                    Debug.LogWarning("Version outdated!");

                    if (messageText != null)
                        messageText.text = "Your version is outdated!\nPlease download the latest version.";

                    if (updatePanel != null)
                        updatePanel.SetActive(true);

                    if (downloadButton != null)
                        downloadButton.onClick.AddListener(() => Application.OpenURL(downloadURL));

                    yield return new WaitForSeconds(25f); // Gives player time to read

#if UNITY_EDITOR
                    // Stops play mode in Unity Editor
                    EditorApplication.isPlaying = false;
#else
                    // Closes the app in builds
                    Application.Quit();
#endif
                }
                else
                {
                    Debug.Log("Version OK!");
                }
            }
            else
            {
                Debug.LogError("Failed to fetch version file: " + www.error);
            }
        }
    }
}
