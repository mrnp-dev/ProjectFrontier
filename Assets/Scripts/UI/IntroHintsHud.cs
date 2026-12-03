using ProjectFrontier;
using ProjectFrontier.Farm;
using ProjectFrontier.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Loading tip card + once-only first-run hints (#152, fixed for #197 step 5 owner decision #8).
/// Uses <see cref="IntroHintTimerState"/> so timers count down ONLY while the gameplay HUD is active
/// and running — time spent on Home / Save Slots / Map Select or Pause never skips the first-time Loading card.
/// The seen mask lives in PlayerPrefs per save slot (no save-format change). Tap anywhere skips Loading;
/// tap the hint banner dismisses the current hint. One text update per state change, no per-frame allocation.
/// </summary>
public sealed class IntroHintsHud : MonoBehaviour
{
    private static int s_tipCounter;

    private IntroHintTimerState _state;
    private string _key;
    private string _tipLine;
    private int _shownHint = -2;
    private bool _wasRunning;

    private GameObject _loadingRoot;
    private TextMeshProUGUI _loadingTitle;
    private TextMeshProUGUI _loadingBody;
    private GameObject _hintRoot;
    private TextMeshProUGUI _hintBody;

    public IntroHintPhase CurrentPhase => _state.Phase;
    public bool LoadingVisible => _loadingRoot != null && _loadingRoot.activeInHierarchy;
    public bool HintVisible => _hintRoot != null && _hintRoot.activeInHierarchy;

    public static IntroHintsHud Create(Transform parent, int slot)
    {
        var go = new GameObject("IntroHintsHud");
        go.transform.SetParent(parent, false);
        var hud = go.AddComponent<IntroHintsHud>();
        hud.Build(slot);
        return hud;
    }

    /// <summary>Forgets first-run hint progress for a slot, e.g. when that save slot is deleted.</summary>
    public static void ClearSlot(int slot)
    {
        PlayerPrefs.DeleteKey(HintRules.SlotKey(slot));
        PlayerPrefs.Save();
    }

    private void Build(int slot)
    {
        UiKit.Prewarm();
        _key = HintRules.SlotKey(SaveSlots.Clamp(slot));
        int mask = PlayerPrefs.GetInt(_key, 0);
        _state = IntroHintTimerState.Create(mask, IntroHintTimerState.DefaultLoadingSeconds);
        _tipLine = "Tip: " + HintRules.TipAt(HintRules.Tips, s_tipCounter++) + "\n(tap to skip)";

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120; // above GameplayHUD (100) while Loading, below ConnectionManager (500)
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(UiKitMetrics.ReferenceWidth, UiKitMetrics.ReferenceHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        Sprite solid = PixelArtFactory.GetSolidUiSprite();

        // 1. Loading overlay (opaque dark scrim + wood-and-parchment framed card; tap anywhere to skip).
        _loadingRoot = new GameObject("LoadingPanel", typeof(RectTransform), typeof(Image), typeof(Button));
        _loadingRoot.transform.SetParent(transform, false);
        var scrimImg = _loadingRoot.GetComponent<Image>();
        scrimImg.sprite = solid;
        scrimImg.color = FrontierPalette.WithAlpha(FrontierPalette.InkDark, 0.94f);
        var scrimRt = (RectTransform)_loadingRoot.transform;
        scrimRt.anchorMin = Vector2.zero; scrimRt.anchorMax = Vector2.one; scrimRt.offsetMin = scrimRt.offsetMax = Vector2.zero;
        var skipBtn = _loadingRoot.GetComponent<Button>();
        skipBtn.targetGraphic = scrimImg;
        skipBtn.transition = Selectable.Transition.None;
        skipBtn.onClick.AddListener(Skip);

        RectTransform loadSafe = UiKit.SafeRoot(_loadingRoot.transform, "LoadingSafeArea");
        var cardGo = new GameObject("LoadingCard", typeof(RectTransform), typeof(Image));
        cardGo.transform.SetParent(loadSafe, false);
        var cardImg = cardGo.GetComponent<Image>();
        UiKit.StylePanel(cardImg, dark: false);
        cardImg.raycastTarget = false;
        var cardRt = (RectTransform)cardGo.transform;
        cardRt.anchorMin = cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(680f, 210f);
        cardRt.anchoredPosition = Vector2.zero;

        _loadingTitle = MakeText("Title", cardRt, new Vector2(0f, 44f), new Vector2(620f, 48f), 34f, FrontierPalette.TimberDark);
        _loadingTitle.fontStyle = FontStyles.Bold;
        _loadingTitle.text = "Loading...";

        _loadingBody = MakeText("Body", cardRt, new Vector2(0f, -26f), new Vector2(620f, 96f), 20f, FrontierPalette.InkDark);
        _loadingBody.text = _tipLine;

        // 2. First-run hint toast banner (non-blocking framed strip at top-centre, below HUD top clusters; tap to dismiss).
        RectTransform hintSafe = UiKit.SafeRoot(transform, "HintSafeArea");
        _hintRoot = new GameObject("HintBanner", typeof(RectTransform), typeof(Image), typeof(Button));
        _hintRoot.transform.SetParent(hintSafe, false);
        var hintImg = _hintRoot.GetComponent<Image>();
        UiKit.StylePanel(hintImg, dark: true);
        var hintRt = (RectTransform)_hintRoot.transform;
        hintRt.anchorMin = hintRt.anchorMax = new Vector2(0.5f, 1f);
        hintRt.pivot = new Vector2(0.5f, 1f);
        hintRt.anchoredPosition = new Vector2(0f, -140f);
        hintRt.sizeDelta = new Vector2(640f, 68f);
        var hintBtn = _hintRoot.GetComponent<Button>();
        hintBtn.targetGraphic = hintImg;
        hintBtn.onClick.AddListener(Skip);

        _hintBody = MakeText("HintBody", hintRt, Vector2.zero, new Vector2(600f, 52f), 18f, FrontierPalette.CreamParchment);

        ApplyVisuals();
    }

    private void OnEnable() => ApplyVisuals();

    private void OnDisable() => _wasRunning = false;

    private void Skip()
    {
        if (!IsGameplayRunning()) return;
        if (_state.Advance(out bool maskChanged))
        {
            if (maskChanged) PersistMask();
            ApplyVisuals();
        }
    }

    private void Update()
    {
        bool running = IsGameplayRunning();
        if (!running)
        {
            _wasRunning = false;
            SetPanelsVisible(false, false);
            return;
        }

        // Restore the active phase panel when entering Running (e.g. first appearance after Home/Slots/Map, or resuming from Pause).
        if (!_wasRunning)
        {
            _wasRunning = true;
            ApplyVisuals();
        }

        if (_state.Tick(Time.unscaledDeltaTime, isActive: true, out bool maskChanged))
        {
            if (maskChanged) PersistMask();
            ApplyVisuals();
        }
    }

    private bool IsGameplayRunning()
    {
        if (!gameObject.activeInHierarchy) return false;
        var loop = FrontierGameLoop.Instance;
        return loop == null || loop.State == RunState.Running;
    }

    private void PersistMask()
    {
        PlayerPrefs.SetInt(_key, _state.SeenMask);
        PlayerPrefs.Save(); // persist once per marked hint, never per frame
    }

    private void ApplyVisuals()
    {
        if (_state.IsDone)
        {
            SetPanelsVisible(false, false);
            enabled = false;
            return;
        }

        bool running = IsGameplayRunning();
        if (!running)
        {
            SetPanelsVisible(false, false);
            return;
        }

        if (_state.Phase == IntroHintPhase.Loading)
        {
            SetPanelsVisible(loading: true, hint: false);
        }
        else if (_state.Phase == IntroHintPhase.Hint)
        {
            if (_hintBody != null && _shownHint != _state.CurrentHint)
            {
                _shownHint = _state.CurrentHint;
                _hintBody.text = HintRules.HintText(_shownHint) + "  (tap to dismiss)";
            }
            SetPanelsVisible(loading: false, hint: true);
        }
        else
        {
            SetPanelsVisible(loading: false, hint: false);
        }
    }

    private void SetPanelsVisible(bool loading, bool hint)
    {
        if (_loadingRoot != null && _loadingRoot.activeSelf != loading) _loadingRoot.SetActive(loading);
        if (_hintRoot != null && _hintRoot.activeSelf != hint) _hintRoot.SetActive(hint);
    }

    private static TextMeshProUGUI MakeText(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        UiKit.ApplyFont(t);
        t.fontSize = fontSize;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.raycastTarget = false;
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return t;
    }
}
