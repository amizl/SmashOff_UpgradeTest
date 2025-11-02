using UnityEngine;
using System;
using TMPro;

public class ExpirationCheck : MonoBehaviour
{
    [SerializeField]
    private int expirationYear = 2025; // Editable in Inspector
    [SerializeField]
    private int expirationMonth = 6;  // Editable in Inspector
    [SerializeField]
    private int expirationDay = 1;    // Editable in Inspector

    private DateTime expirationDate;
    [SerializeField]
    private GameObject messagePopup;   // Reference to Message_Popup GameObject
    [SerializeField]
    private TextMeshProUGUI messageText; // Reference to Message_Text (TMP_Text)
    
    [SerializeField] private GameObject chatRoot;
    void Start()
    {
        // Construct DateTime from Inspector values
        try
        {
            expirationDate = new DateTime(expirationYear, expirationMonth, expirationDay);
        }
        catch (ArgumentException ex)
        {
            Debug.LogError("Invalid expiration date set in Inspector: " + ex.Message);
            // Set a fallback date or disable the check
            expirationDate = DateTime.MaxValue;
            return;
        }

        if (DateTime.Now > expirationDate)
        {
            Debug.LogError("This test version has expired. Please contact the developer.");

            // disable chat completely
            if (chatRoot != null) chatRoot.SetActive(false);

            // Activate the popup
            messagePopup.SetActive(true);

            messageText.color = Color.red; // Set the text color to red
            // Set the message text
            messageText.text = "This test version has expired. Please contact the developer for a new version.";


            // Quit the application after a delay
            Invoke("QuitGame", 5f);
        }
    }
    void QuitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}