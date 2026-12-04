using ProjectFrontier;
using ProjectFrontier.Farm;
using ProjectFrontier.Net;
using ProjectFrontier.TouchInput;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bottom 9-cell hotbar (#96, reworked for #197 step 5): 8 tool slots + BAG toggle styled on <see cref="UiKit"/>
/// with procedural pixel-art icons and gold selection outline. Hosted inside the shell's <c>TouchSafeArea</c>
/// right after <c>TouchJoystickZone</c> so all 9 cells win raycasts over the floating joystick zone while staying
/// underneath modals and Pause. Dynamically sized via <see cref="HudLayoutRules.HotbarSlotSize"/> (wrapping
/// <see cref="UiKitMetrics.HotbarSlotSize"/>) to stay &gt;= 84 px across 16:9 and ~20:9. Repaints only on selection change.
/// </summary>
public sealed class ToolbarHud : MonoBehaviour
{
    public static ToolbarHud Instance { get; private set; }

    private static readonly Color EmptySlotTint = new Color(0.75f, 0.75f, 0.78f, 0.85f);

    private ToolbarState _toolbar;
    private readonly Image[] _slotImages = new Image[ToolbarState.SlotCount];
    private readonly RectTransform[] _buttonRects = new RectTransform[HudLayoutRules.HotbarCellCount];
    private readonly Image[] _iconImages = new Image[ToolbarState.SlotCount];
    private RectTransform _safeRect;
    private RectTransform _trayRect;
    private GameObject _root;
    private bool _hostedInShell;
    private bool _leftHand;
    private bool _combatHidden;
    private float _lastSafeWidth = -1f;
    private bool _lastLeftHand;

    private sealed class RectChangeRelay : MonoBehaviour
    {
        public ToolbarHud Owner;
        private void OnRectTransformDimensionsChange() => Owner?.RefreshLayout(force: false);
    }

    public static ToolbarHud Create(Transform parent, ToolbarState toolbar)
    {
        var go = new GameObject("ToolbarHud");
        go.transform.SetParent(parent, false);
        var hud = go.AddComponent<ToolbarHud>();
        hud.Build(toolbar);
        return hud;
    }

    /// <summary>Called by the combat HUD: the toolbar hides while combat buttons show.</summary>
    public static void SetCombatVisible(bool combat)
    {
        if (Instance == null) return;
        Instance._combatHidden = combat;
        if (Instance._root != null && Instance._root.activeSelf == combat)
            Instance._root.SetActive(!combat);
    }

    /// <summary>Mirrors the whole bottom toolbar to the opposite side (#159).</summary>
    public static void SetLeftHand(bool leftHand)
    {
        if (Instance == null) return;
        Instance._leftHand = leftHand;
        Instance.RefreshLayout(force: true);
    }

    private void Build(ToolbarState toolbar)
    {
        Instance = this;
        _toolbar = toolbar;
        _leftHand = FrontierShellUI.LeftHandLayoutEnabled;
        UiKit.Prewarm();

        Transform hostParent = TryFindShellTouchSafeArea();
        if (hostParent != null)
        {
            _hostedInShell = true;
            var rootGo = new GameObject("HotbarRoot", typeof(RectTransform));
            rootGo.transform.SetParent(hostParent, false);
            var rootRt = (RectTransform)rootGo.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            Transform joy = hostParent.Find("TouchJoystickZone");
            if (joy != null) rootRt.SetSiblingIndex(joy.GetSiblingIndex() + 1);
            var relay = rootGo.AddComponent<RectChangeRelay>();
            relay.Owner = this;
            _safeRect = rootRt;
            _root = rootGo;
        }
        else
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 29;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(UiKitMetrics.ReferenceWidth, UiKitMetrics.ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            _safeRect = UiKit.SafeRoot(transform, "ToolbarSafeArea");
            var relay = _safeRect.gameObject.AddComponent<RectChangeRelay>();
            relay.Owner = this;
            _root = _safeRect.gameObject;
        }

        // Slim wood-framed tray sitting bottom-centre inside the safe area.
        var trayGo = new GameObject("HotbarTray", typeof(RectTransform), typeof(Image));
        trayGo.transform.SetParent(_safeRect, false);
        var trayImg = trayGo.GetComponent<Image>();
        UiKit.StylePanel(trayImg, dark: true);
        trayImg.raycastTarget = false;
        _trayRect = (RectTransform)trayGo.transform;
        _trayRect.anchorMin = _trayRect.anchorMax = new Vector2(0.5f, 0f);
        _trayRect.pivot = new Vector2(0.5f, 0f);

        for (int i = 0; i < ToolbarState.SlotCount; i++)
        {
            int slot = i;
            bool empty = ToolbarState.IsEmpty(i);
            Button b = MakeSlotButton(_trayRect, "ToolSlot" + (i + 1), i + 1, empty ? null : PixelArtFactory.GetToolIconSprite(ToolbarState.ToolId(i)), out Image slotImg, out Image iconImg);
            _slotImages[i] = slotImg;
            _iconImages[i] = iconImg;
            _buttonRects[i] = (RectTransform)b.transform;
            b.onClick.AddListener(() =>
            {
                if (_toolbar.Select(slot)) SynthAudioManager.Instance?.PlayUiClick();
            });
        }

        Button bag = MakeBagButton(_trayRect);
        _buttonRects[ToolbarState.SlotCount] = (RectTransform)bag.transform;
        bag.onClick.AddListener(() => { if (FrontierFarmUI.Instance != null) FrontierFarmUI.Instance.ToggleBag(); });

        _toolbar.Changed += Repaint;
        RefreshLayout(force: true);
        Repaint();
    }

    private void Start() => RefreshLayout(force: true);

    private void OnDestroy()
    {
        if (_toolbar != null) _toolbar.Changed -= Repaint;
        if (_hostedInShell && _root != null) Destroy(_root);
        if (Instance == this) Instance = null;
    }

    private void RefreshLayout(bool force)
    {
        if (_trayRect == null) return;
        float safeWidth = _safeRect != null && _safeRect.rect.width > 10f
            ? _safeRect.rect.width
            : CombatButtonLayout.CanvasWidth;
        if (!force && Mathf.Approximately(safeWidth, _lastSafeWidth) && _leftHand == _lastLeftHand) return;
        _lastSafeWidth = safeWidth;
        _lastLeftHand = _leftHand;

        float slot = HudLayoutRules.HotbarSlotSize(safeWidth);
        if (slot < UiKitMetrics.MinTouch) slot = UiKitMetrics.MinTouch;
        float stripW = HudLayoutRules.HotbarCellCount * slot + (HudLayoutRules.HotbarCellCount - 1) * HudLayoutRules.HotbarGap;
        float pad = HudLayoutRules.HotbarTrayPad;

        _trayRect.anchoredPosition = new Vector2(0f, HudLayoutRules.HotbarBottom - pad);
        _trayRect.sizeDelta = new Vector2(stripW + pad * 2f, slot + pad * 2f);

        int count = _buttonRects.Length;
        for (int i = 0; i < count; i++)
        {
            RectTransform rt = _buttonRects[i];
            if (rt == null) continue;
            int visualIndex = _leftHand ? (count - 1 - i) : i;
            rt.anchoredPosition = new Vector2(pad + visualIndex * (slot + HudLayoutRules.HotbarGap), pad);
            rt.sizeDelta = new Vector2(slot, slot);
        }
    }

    private void Repaint()
    {
        if (_toolbar == null) return;
        for (int i = 0; i < _slotImages.Length; i++)
        {
            Image img = _slotImages[i];
            if (img == null) continue;
            bool empty = ToolbarState.IsEmpty(i);
            bool selected = !empty && i == _toolbar.SelectedSlot;
            UiKit.StyleSlot(img, selected);
            img.color = empty ? EmptySlotTint : Color.white;
        }
    }

    private static Transform TryFindShellTouchSafeArea()
    {
        var shell = Object.FindFirstObjectByType<FrontierShellUI>(FindObjectsInactive.Include);
        if (shell == null || shell.hudRoot == null) return null;
        return shell.hudRoot.transform.Find("TouchSafeArea");
    }

    private static Button MakeSlotButton(Transform parent, string name, int slotNumber, Sprite icon, out Image slotImg, out Image iconImg)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        slotImg = go.GetComponent<Image>();
        UiKit.StyleSlot(slotImg, selected: false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = slotImg;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        colors.selectedColor = Color.white;
        btn.colors = colors;

        // Slot index badge in top-left corner.
        var numGo = new GameObject("Index", typeof(RectTransform));
        numGo.transform.SetParent(go.transform, false);
        var numTmp = numGo.AddComponent<TextMeshProUGUI>();
        UiKit.ApplyFont(numTmp);
        numTmp.text = slotNumber.ToString();
        numTmp.fontSize = 13f;
        numTmp.alignment = TextAlignmentOptions.TopLeft;
        numTmp.color = FrontierPalette.WithAlpha(FrontierPalette.CreamParchment, 0.72f);
        numTmp.raycastTarget = false;
        var nrt = numTmp.rectTransform;
        nrt.anchorMin = Vector2.zero;
        nrt.anchorMax = Vector2.one;
        nrt.offsetMin = new Vector2(7f, 4f);
        nrt.offsetMax = new Vector2(-5f, -4f);

        // Procedural tool icon (hidden when slot is empty).
        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(go.transform, false);
        iconImg = iconGo.GetComponent<Image>();
        iconImg.sprite = icon;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        iconGo.SetActive(icon != null);
        var irt = iconImg.rectTransform;
        irt.anchorMin = new Vector2(0.16f, 0.14f);
        irt.anchorMax = new Vector2(0.84f, 0.82f);
        irt.offsetMin = irt.offsetMax = Vector2.zero;

        return btn;
    }

    private static Button MakeBagButton(Transform parent)
    {
        var go = new GameObject("ToolbarBag", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;

        var btn = go.GetComponent<Button>();

        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(go.transform, false);
        var iconImg = iconGo.GetComponent<Image>();
        iconImg.sprite = PixelArtFactory.GetBagIconSprite();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        var irt = iconImg.rectTransform;
        irt.anchorMin = new Vector2(0.20f, 0.30f);
        irt.anchorMax = new Vector2(0.80f, 0.88f);
        irt.offsetMin = irt.offsetMax = Vector2.zero;

        var lblGo = new GameObject("Label", typeof(RectTransform));
        lblGo.transform.SetParent(go.transform, false);
        var lbl = lblGo.AddComponent<TextMeshProUGUI>();
        lbl.text = "BAG";
        lbl.fontSize = 13f;
        lbl.fontStyle = FontStyles.Bold;
        lbl.alignment = TextAlignmentOptions.Bottom;
        lbl.color = FrontierPalette.CreamParchment;
        lbl.raycastTarget = false;
        var lrt = lbl.rectTransform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(4f, 6f);
        lrt.offsetMax = new Vector2(-4f, -4f);

        UiKit.StyleButton(btn, UiButtonStyle.Primary, enforceTouchHeight: false);
        return btn;
    }
}
