
using UnityEngine;                          
using UnityEngine.UI;                       
using TMPro;                                
using Unity.Netcode;                        
using System.Collections;                   


public class ResourceTugOfWarUI : MonoBehaviour
{
    [SerializeField] private bool invertAssignedFills = true; // tick in Inspector if left/right were dragged in backwards


    private int lastYou = 1, lastOpp = 1; // defaults avoid /0
    [Header("Bar Pieces")]
    [SerializeField] private RectTransform Bar;            // frame/background (ResourceMonitor)
    [SerializeField] private RectTransform FillLeft;       // Opponent fill (anchor L, pivot 0,0.5)
    [SerializeField] private RectTransform FillRight;      // You fill (anchor R, pivot 1,0.5)

    [Header("Animation")]
    [SerializeField, Min(0f)] private float tweenDuration = 2.0f;  // quick, snappy
    [SerializeField]
    private AnimationCurve easing =              
        AnimationCurve.EaseInOut(0, 0, 1, 1);                     

    private Coroutine tweenCo;

    [SerializeField] private Color youColor = new Color(0.3f, 0.8f, 0.3f);
    [SerializeField] private Color oppColor = new Color(0.85f, 0.25f, 0.25f);
    private bool youOnLeft; // Host/P1 left, Client/P2 right

    public void RefreshFromManager()                                
    {
        if (ResourceManager.Instance == null || Bar == null) return; 

        var local = NetworkManager.Singleton.IsHost ? GamePlayer.Player1 : GamePlayer.Player2; 
        var opp = (local == GamePlayer.Player1) ? GamePlayer.Player2 : GamePlayer.Player1;   

        int myRes = ResourceManager.Instance.GetResources(local);   
        int oppRes = ResourceManager.Instance.GetResources(opp);     

        SetBar(myRes, oppRes);                                      
    }

    public void SetBar(int you, int opp)
    {
        if (!Bar) return;

        float total = you + opp;
        float pYou = (total <= 0f) ? 0.5f : (you / total);
        pYou = Mathf.Clamp01(pYou);
        float pOpp = 1f - pYou;

        float barW = Mathf.Max(0f, Bar.rect.width);
        float youW = barW * pYou;
        float oppW = barW * pOpp;

        // Compute desired widths for the *visual* left/right sides
        float leftW = youOnLeft ? youW : oppW;
        float rightW = youOnLeft ? oppW : youW;

        // If the references were dragged in backwards, swap the targets
        if (invertAssignedFills)
            (leftW, rightW) = (rightW, leftW);

        StartTween(leftW, rightW);
    }

    public void SetSide(bool youLeft)
    {
        youOnLeft = youLeft;

        // Respect the invert flag when deciding which is visually "left"/"right"
        var leftRT = invertAssignedFills ? FillRight : FillLeft;
        var rightRT = invertAssignedFills ? FillLeft : FillRight;

        var li = (leftRT != null) ? leftRT.GetComponent<Image>() : null;   // New!
        var ri = (rightRT != null) ? rightRT.GetComponent<Image>() : null;   // New!

        if (li && ri)
        {
            li.color = youOnLeft ? youColor : oppColor; // left side color
            ri.color = youOnLeft ? oppColor : youColor; // right side color
        }
    }


    private void OnEnable()
    {
        SetSide(Unity.Netcode.NetworkManager.Singleton.IsHost); // New! single source of truth for side + colors
        SnapHeightsToBar();                                     // (unchanged)
        StartCoroutine(RefreshNextFrame());                     // (unchanged) wait a frame so Bar.rect is valid
    }

    private void OnDisable()
    {
        if (tweenCo != null)
        {
            StopCoroutine(tweenCo);
            tweenCo = null;
        }
    }

    private IEnumerator RefreshNextFrame()
    {
        yield return null;           // wait one frame for layout
        RefreshFromManager();
    }
    private void OnRectTransformDimensionsChange()                    
    {
        SnapHeightsToBar();                                           
    }

    private void SnapHeightsToBar()
    {
        if (!Bar) return;
        float h = Bar.rect.height * 0.8f;
        if (FillLeft) FillLeft.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
        if (FillRight) FillRight.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
    }

    // === Tween (runs only when values change) ===
    private void StartTween(float leftW, float rightW)                
    {
        if (tweenCo != null) StopCoroutine(tweenCo);                  
        tweenCo = StartCoroutine(TweenWidths(leftW, rightW));         
    }

    private IEnumerator TweenWidths(float leftW, float rightW)        
    {
        float d = Mathf.Max(0.0001f, tweenDuration);                  

        float startL = FillLeft.sizeDelta.x;                          
        float startR = FillRight.sizeDelta.x;                         

        float t = 0f;                                                 
        while (t < d)                                                 
        {
            t += Time.unscaledDeltaTime;                              
            float k = easing.Evaluate(Mathf.Clamp01(t / d));         

            if (FillLeft) FillLeft.sizeDelta = new Vector2(Mathf.Lerp(startL, leftW, k), FillLeft.sizeDelta.y);   
            if (FillRight) FillRight.sizeDelta = new Vector2(Mathf.Lerp(startR, rightW, k), FillRight.sizeDelta.y);  

            yield return null;                                        
        }

        if (FillLeft) FillLeft.sizeDelta = new Vector2(leftW, FillLeft.sizeDelta.y);   
        if (FillRight) FillRight.sizeDelta = new Vector2(rightW, FillRight.sizeDelta.y);  
        tweenCo = null;                                               
    }
}
