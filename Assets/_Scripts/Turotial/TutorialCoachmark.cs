// Assets/_Scripts/Tutorial/TutorialCoachmark.cs
using System.Collections;
using TMPro;
using UnityEngine;

public class TutorialCoachmark : MonoBehaviour
{
    [Header("Wiring (Inspector)")]
    public Canvas overlayCanvas;          // The canvas the overlay lives on (usually your TutorialCanvas)
    public CanvasGroup overlay;           // Full-screen dim panel
    public RectTransform halo;            // The green ring/box Image (anchor & pivot = 0.5,0.5)
    public TMP_Text body;                 // Instruction text

    [Header("Behaviour")]
    public float pulseSpeed = 2f;
    public float padding = 16f;           // Extra pixels around the target

    RectTransform _overlayRT;
    Coroutine _pulseCo;

    void Awake()
    {
        if (!overlayCanvas) overlayCanvas = GetComponentInParent<Canvas>();
        _overlayRT = (RectTransform)(overlay ? overlay.transform : overlayCanvas.transform);

        // Ensure the halo draws in the SAME rect we compute positions for
        if (halo && halo.parent != _overlayRT) halo.SetParent(_overlayRT, false);

        // Good defaults so position math is predictable
        if (_overlayRT)
        {
            _overlayRT.anchorMin = Vector2.zero;
            _overlayRT.anchorMax = Vector2.one;
            _overlayRT.pivot = new Vector2(0.5f, 0.5f);
            _overlayRT.sizeDelta = Vector2.zero;
        }
        if (halo)
        {
            halo.anchorMin = halo.anchorMax = halo.pivot = new Vector2(0.5f, 0.5f);
            halo.localScale = Vector3.one;
        }

        Hide();
    }



    public void Hide()
    {
        if (overlay) { overlay.blocksRaycasts = false; overlay.alpha = 0f; }
        if (halo) halo.gameObject.SetActive(false);
        if (body) body.text = "";
        if (_pulseCo != null) { StopCoroutine(_pulseCo); _pulseCo = null; }
    }

    public void ShowOver(
      RectTransform target,
      string text,
      bool blockInput = false,
      float extraPadding = -1f,
      Vector2? nudge = null)
    {
        if (!target) { Hide(); return; }

        if (overlay) { overlay.blocksRaycasts = blockInput; overlay.alpha = 1f; }
        if (body) body.text = text;

        // Cameras for source (target canvas) and destination (overlay canvas)
        var srcCanvas = target.GetComponentInParent<Canvas>();
        Camera srcCam = (srcCanvas && srcCanvas.renderMode != RenderMode.ScreenSpaceOverlay) ? srcCanvas.worldCamera : null;
        Camera dstCam = (overlayCanvas && overlayCanvas.renderMode != RenderMode.ScreenSpaceOverlay) ? overlayCanvas.worldCamera : null;

        // Convert each world corner -> screen -> overlay-local
        Vector3[] wc = new Vector3[4];
        target.GetWorldCorners(wc);

        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);

        for (int i = 0; i < 4; i++)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(srcCam, wc[i]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlayRT, sp, dstCam, out var lp);
            min = Vector2.Min(min, lp);
            max = Vector2.Max(max, lp);
        }

        float pad = (extraPadding >= 0f ? extraPadding : padding);
        Vector2 center = (min + max) * 0.5f;
        Vector2 size = (max - min) + new Vector2(pad * 2f, pad * 2f);

        halo.anchoredPosition = center + (nudge ?? Vector2.zero);
        halo.sizeDelta = size;

        halo.gameObject.SetActive(true);
        if (_pulseCo != null) StopCoroutine(_pulseCo);
        _pulseCo = StartCoroutine(Pulse());
    }

    public void ShowAtWorld(Vector3 worldCenter, Vector2 size, string text, bool blockInput = false, Vector2? nudge = null)
    {
        overlay.blocksRaycasts = blockInput;
        overlay.alpha = 1f;
        if (body) body.text = text;

        var canvas = GetComponentInParent<Canvas>();
        var overlayRt = (RectTransform)overlay.transform;
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

        // world -> screen -> local
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, worldCenter);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(overlayRt, screen, cam, out var local);

        // rect set-up
        var ring = (RectTransform)halo.transform;
        ring.anchorMin = ring.anchorMax = ring.pivot = new Vector2(0.5f, 0.5f);
        ring.sizeDelta = size;

        // NEW: apply caller-provided offset (pixels in this canvas)
        if (nudge.HasValue) local += nudge.Value;

        ring.anchoredPosition = local;

        halo.gameObject.SetActive(true);
        StopAllCoroutines();
        StartCoroutine(Pulse());
    }

    // --- helpers ---
    void Prime(string text, bool block)
    {
        if (overlay) { overlay.blocksRaycasts = block; overlay.alpha = 1f; }
        if (body) body.text = text;
        if (halo) halo.gameObject.SetActive(true);
    }

    void StartPulse()
    {
        if (_pulseCo != null) StopCoroutine(_pulseCo);
        _pulseCo = StartCoroutine(Pulse());
    }

    IEnumerator Pulse()
    {
        float t = 0f;
        Vector3 baseScale = Vector3.one;
        while (true)
        {
            t += Time.unscaledDeltaTime * pulseSpeed;
            float s = 1f + 0.08f * Mathf.Sin(t);
            halo.localScale = baseScale * s;
            yield return null;
        }
    }
}
