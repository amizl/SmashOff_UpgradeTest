// Assets/_Scripts/Tutorial/TutorialManager.cs
using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class TutorialManager : MonoBehaviour
{
    //// bottom-right button and (optional) close button
    //[SerializeField] private Button howToPlayButton;
    //[SerializeField] private Button howToPlayCloseButton;   // optional X/Close on the panel

    [SerializeField] private float turnBannerSeconds = 5.0f; // how long to keep the 'your turn' banner

    [Header("Run Settings")]
    [SerializeField] private bool runOnFirstLaunch = true;
    [SerializeField] private bool forceRunNow = false;
    [SerializeField] private bool blockInput = false;   // let player interact while hints show

    [Header("UI to highlight")]
    [SerializeField] private TutorialCoachmark coach;   // TutorialCanvas → Coach
    [SerializeField] private RectTransform turnClock;   // round "Your Turn" widget
    [SerializeField] private RectTransform btnSoldier;  // Canvas/Tactics_Panel/Spawn_menu/Soldier
    [SerializeField] private RectTransform btnEndTurn;  // Canvas/Tactics_Panel/EndTurnButton

    [Header("Optional Help UI")]
    //[SerializeField] private TMP_Text helpPanelText;    // optional "how to play" body
    //[SerializeField] private GameObject helpPanelRoot;  // optional panel to show after tutorial
    [SerializeField] private Button skipButton;         // optional Skip Tutorial button
    //private bool _panelOpenedByTutorial = false;         // NEW
    // progression flags
    bool gotTurn, gotCell, spawnedSoldier, pressedEnd, movedOnce;
    Coroutine flow;

    void OnEnable()
    {
        //if (howToPlayButton) howToPlayButton.onClick.AddListener(ShowHowToPlay);   // NEW
        //if (howToPlayCloseButton) howToPlayCloseButton.onClick.AddListener(HideHowToPlay); // NEW

        TutorialEvents.TurnBegan += OnTurn;
        TutorialEvents.CellSelected += OnCell;
        TutorialEvents.UnitSpawned += OnUnit;
        TutorialEvents.UnitMoved += OnMove;
        TutorialEvents.EndTurnPressed += OnEndPressed;

        if (skipButton) skipButton.onClick.AddListener(SkipAll);
    }

    void OnDisable()
    {
        //if (howToPlayButton) howToPlayButton.onClick.RemoveListener(ShowHowToPlay);   // NEW
        //if (howToPlayCloseButton) howToPlayCloseButton.onClick.RemoveListener(HideHowToPlay); // NEW

        TutorialEvents.TurnBegan -= OnTurn;
        TutorialEvents.CellSelected -= OnCell;
        TutorialEvents.UnitSpawned -= OnUnit;
        TutorialEvents.UnitMoved -= OnMove;
        TutorialEvents.EndTurnPressed -= OnEndPressed;

        if (skipButton) skipButton.onClick.RemoveListener(SkipAll);
    }
    void Awake()
    {
        if (coach) coach.Hide();
     //   if (helpPanelRoot) helpPanelRoot.SetActive(false);   // NEW: keep panel hidden at boot
    }

    IEnumerator Start()
    {
        // Only run for a local client (host counts as client)
        if (NetworkManager.Singleton && !NetworkManager.Singleton.IsClient)
            yield break;

        if (!forceRunNow)
        {
            if (!runOnFirstLaunch) yield break;
            if (PlayerPrefs.GetInt("tutorial_done", 0) == 1) yield break;
        }

        flow = StartCoroutine(RunFlow());
    }

    IEnumerator RunFlow()
    {
        coach.Hide(); // start clean
        yield return StartCoroutine(WaitForClockReady(turnClock));   // NEW

        // NEW: if it's already our turn at game start, show YOUR TURN immediately
        if (IsMyTurnNow())                                           // NEW
        {
            gotTurn = true;                                          // NEW
            if (turnClock)
                coach.ShowOver(turnClock,
                    "IT'S YOUR TURN!\nYOU HAVE LIMITED TIME.",
                    blockInput,
                    extraPadding: 6f);                               // NEW
            yield return new WaitForSecondsRealtime(turnBannerSeconds); // NEW
        }
        else                                                         // NEW
        {
            // NEW: not our turn yet → show WAIT banner and follow until TurnBegan fires
            if (turnClock)
                coach.ShowOver(turnClock,
                    "WAIT FOR YOUR TURN…",
                    blockInput,
                    extraPadding: 6f);                               // NEW

            while (!gotTurn) yield return null;                      // NEW

            if (turnClock)
                coach.ShowOver(turnClock,
                    "IT'S YOUR TURN!\nYOU HAVE LIMITED TIME.",
                    blockInput,
                    extraPadding: 6f);                               // NEW

            yield return new WaitForSecondsRealtime(turnBannerSeconds); // NEW
        }

        // Step 2 — Ask the player to pick a starting cell (use size)
        var gm = GridManager.Instance;
        var hint = GetSuggestedSpawnCell();
        var world = gm.GetWorldPosition(hint.x, hint.y);
        var size = new Vector2(gm.cellSize, gm.cellSize);

        coach.ShowAtWorld(world, size,
            "PICK A STARTING CELL.\nIT WILL TURN GREEN.",
            blockInput);

        while (!gotCell) yield return null;

        // Step 3 — Highlight the Soldier button
        if (btnSoldier) coach.ShowOver(btnSoldier, "NOW TAP SOLDIER (COST 1).", blockInput, extraPadding: 4f);
        while (!spawnedSoldier) yield return null;

        // Step 4 — End Turn
        if (btnEndTurn) coach.ShowOver(btnEndTurn, "GREAT! END YOUR TURN.", blockInput, extraPadding: 4f);
        while (!pressedEnd) yield return null;

        Finish();
    }

    void Finish()
    {
        coach.Hide();
        PlayerPrefs.SetInt("tutorial_done", 1);
        PlayerPrefs.Save();
    }

    void SkipAll()
    {
        if (flow != null) { StopCoroutine(flow); flow = null; }
        Finish();
    }

    // -------------------- Event handlers --------------------
    void OnTurn() => gotTurn = true;
    void OnCell(Vector2Int _) => gotCell = true;
    void OnUnit(string t) { if (t.ToLowerInvariant().Contains("soldier")) spawnedSoldier = true; }
    void OnMove(Vector2Int _, Vector2Int __) => movedOnce = true;
    void OnEndPressed() => pressedEnd = true;

    // ------------------------ Helpers -----------------------
    Vector2Int GetSuggestedSpawnCell()
    {
        var gm = GridManager.Instance;
        if (gm == null) return new Vector2Int(0, 0);

        bool isHost = NetworkManager.Singleton == null || NetworkManager.Singleton.IsHost;
        int col = isHost ? 0 : (gm.columns - 1);   // back rank for each side
        int row = gm.rows / 2;                     // middle row looks natural
        return new Vector2Int(col, row);
    }

    // Wait until a UI element is active and fully laid out before measuring it
    IEnumerator WaitForClockReady(RectTransform target)
    {
        if (!target) yield break;

        while (!target.gameObject.activeInHierarchy ||
               target.rect.width <= 1f || target.rect.height <= 1f)
            yield return null;

        yield return new WaitForEndOfFrame(); // (note: parentheses)
        Canvas.ForceUpdateCanvases();
        yield return null;
    }
    bool IsMyTurnNow()
    {
        // If networking isn’t up yet, assume Host = P1 and Client = P2
        bool isHost = NetworkManager.Singleton == null || NetworkManager.Singleton.IsHost;
        var me = isHost ? GamePlayer.Player1 : GamePlayer.Player2;

        var tm = TurnManager.Instance;
        if (tm == null) return false;                 // be safe during boot
        return tm.CurrentPlayer == me;                // we only need who’s up now
    }

}
