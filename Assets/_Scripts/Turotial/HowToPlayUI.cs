using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class HowToPlayUI : MonoBehaviour
{
    [SerializeField] private CanvasGroup canvasGroup; // assign HowToPlayCanvas
    [SerializeField] private Button closeButton;

    void Awake()
    {
        Hide();
        if (closeButton) closeButton.onClick.AddListener(Hide);
    }

    public void Show()
    {
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;
    }

    public void Hide()
    { Debug.Log("Hide HowToPlayUI was activated");
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }
}
