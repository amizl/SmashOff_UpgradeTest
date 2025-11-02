using System.Collections;
using TMPro;
using UnityEngine;

public class VictoryMessage : MonoBehaviour
{
    //test check button
    [SerializeField] public bool testVictory = false; // For testing in inspector

    [SerializeField] private TextMeshProUGUI victoryText; // Assign in inspector
    [SerializeField] private float delayBetweenLetters = 0.15f;
    [SerializeField] private AudioSource gunshotSound; // optional
    [SerializeField] private float popScale = 1.3f;

    private string finalWord = "VICTORY!";
    private bool isAnimating = false; // Prevents multiple coroutines

    private void Start()
    {
        victoryText.text = "";
        victoryText.raycastTarget = false; // Makes it non-blocking
    }

    public void ShowVictory()
    {
        if (!isAnimating)
        {
            StartCoroutine(AnimateVictory());
        }
    }
    public void HideVictory() // New!
    {
        victoryText.text = "";
        gameObject.SetActive(false);
    }

    void Update()
    {
        if (testVictory)
        {
            testVictory = false; // Reset the test button
            ShowVictory();
        }
    }
    private IEnumerator AnimateVictory()
    {
        isAnimating = true;
        victoryText.text = "";

        foreach (char letter in finalWord)
        {
            victoryText.text += letter;

            if (gunshotSound != null)
                gunshotSound.Play();

            StartCoroutine(PopEffect());

            yield return new WaitForSeconds(delayBetweenLetters);
        }
        // Wait a bit after showing the full word
        yield return new WaitForSeconds(3f); 

        HideVictory(); 
        isAnimating = false;
    }

    private IEnumerator PopEffect()
    {
        Vector3 originalScale = victoryText.transform.localScale;
        victoryText.transform.localScale = originalScale * popScale;

        yield return new WaitForSeconds(0.1f);

        victoryText.transform.localScale = originalScale;
    }
}
