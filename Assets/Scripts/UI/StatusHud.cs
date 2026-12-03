using ProjectFrontier;
using ProjectFrontier.Farm;
using ProjectFrontier.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Unified top-left gameplay HUD cluster (#143, reworked for #197 step 5): Farmer Name, HP bar, and Energy bar
/// in one wood-and-parchment 1280x720 UI-kit card inside <see cref="UiKit.SafeRoot"/>. HP polls at 4 Hz and
/// Energy redraws on <see cref="EnergyState.Changed"/>; text and fills only update when values change (zero per-frame alloc).
/// </summary>
public sealed class StatusHud : MonoBehaviour
{
    public static StatusHud Instance { get; private set; }

    private const float Interval = 0.25f;

    private EnergyState _energy;
    private Image _hpFill, _enFill;
    private TextMeshProUGUI _name, _hpText, _enText;
    private int _shownHp = -1, _shownMax = -1;
    private int _shownEnergy = -1;
    private bool _shownTired;
    private float _next;
    private string _shownName;

    public static StatusHud Create(Transform parent, EnergyState energy = null)
    {
        var go = new GameObject("StatusHud");
        go.transform.SetParent(parent, false);
        var hud = go.AddComponent<StatusHud>();
        hud.Build(energy);
        return hud;
    }

    /// <summary>Binds an <see cref="EnergyState"/> to the unified top-left card (also used by legacy <c>EnergyHud</c> callers).</summary>
    public void BindEnergy(EnergyState energy)
    {
        if (_energy == energy) return;
        if (_energy != null) _energy.Changed -= RedrawEnergy;
        _energy = energy;
        _shownEnergy = -1;
        if (_energy != null)
        {
            _energy.Changed += RedrawEnergy;
            RedrawEnergy();
        }
    }

    private void Build(EnergyState energy)
    {
        Instance = this;
        UiKit.Prewarm();

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(UiKitMetrics.ReferenceWidth, UiKitMetrics.ReferenceHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform safe = UiKit.SafeRoot(transform, "StatusSafeArea");
        Sprite solid = PixelArtFactory.GetSolidUiSprite();

        // Framed wood-and-parchment top-left cluster card.
        var cardGo = new GameObject("StatusCard", typeof(RectTransform), typeof(Image));
        cardGo.transform.SetParent(safe, false);
        var cardImg = cardGo.GetComponent<Image>();
        UiKit.StylePanel(cardImg, dark: false);
        cardImg.raycastTarget = false;
        var cardRt = (RectTransform)cardGo.transform;
        cardRt.anchorMin = cardRt.anchorMax = new Vector2(0f, 1f);
        cardRt.pivot = new Vector2(0f, 1f);
        cardRt.anchoredPosition = new Vector2(HudLayoutRules.ScreenMargin, -HudLayoutRules.ScreenMargin);
        cardRt.sizeDelta = new Vector2(HudLayoutRules.TopLeftWidth, HudLayoutRules.TopLeftHeight);

        float innerWidth = HudLayoutRules.TopLeftWidth - HudLayoutRules.TopLeftPadX * 2f;

        // Row 1: Farmer Name
        _name = MakeText("PlayerName", cardRt, new Vector2(HudLayoutRules.TopLeftPadX, -10f), new Vector2(innerWidth, 28f), 20f, FrontierPalette.InkDark, TextAlignmentOptions.Left);
        _name.fontStyle = FontStyles.Bold;

        // Row 2: HP bar
        BuildBarRow(cardRt, solid, "Hp", "HP", -44f, StatusHudMath.HpColor(1f), out _hpFill, out _hpText);

        // Row 3: Energy bar
        BuildBarRow(cardRt, solid, "Energy", "EN", -76f, EnergyBarMath.FillColor(false, 1f), out _enFill, out _enText);

        RefreshStatus(force: true);
        if (energy != null) BindEnergy(energy);
        else if (_enText != null) _enText.text = EnergyRules.MaxEnergy + "/" + EnergyRules.MaxEnergy;
    }

    private void OnDestroy()
    {
        if (_energy != null) _energy.Changed -= RedrawEnergy;
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Interval;
        RefreshStatus(force: false);
    }

    private void RefreshStatus(bool force)
    {
        int hp, max;
        var combat = FrontierCombatManager.Instance;
        if (combat != null && combat.Player != null) { hp = combat.Player.Hp; max = combat.Player.MaxHp; }
        else { hp = _shownMax > 0 ? _shownMax : 100; max = hp; }

        if (force || StatusHudMath.Changed(_shownHp, _shownMax, hp, max))
        {
            _shownHp = hp; _shownMax = max;
            float f = StatusHudMath.HpFraction(hp, max);
            if (_hpFill != null)
            {
                UiKit.SetBar(_hpFill, f);
                _hpFill.color = StatusHudMath.HpColor(f);
            }
            if (_hpText != null) _hpText.text = Mathf.Clamp(hp, 0, Mathf.Max(1, max)) + "/" + Mathf.Max(1, max);
        }

        var farm = FrontierFarmManager.Instance;
        string n = farm != null ? farm.PlayerName : null;
        if (force || n != _shownName)
        {
            _shownName = n;
            if (_name != null) _name.text = StatusHudMath.DisplayName(n, PlayerProfileRules.DefaultName);
        }
    }

    private void RedrawEnergy()
    {
        if (_energy == null || _enFill == null) return;
        int cur = _energy.Current;
        bool tired = _energy.IsTired;
        if (cur == _shownEnergy && tired == _shownTired) return;
        _shownEnergy = cur;
        _shownTired = tired;
        float t = EnergyBarMath.FillFraction(cur, EnergyRules.MaxEnergy);
        UiKit.SetBar(_enFill, t);
        _enFill.color = EnergyBarMath.FillColor(tired, t);
        if (_enText != null) _enText.text = Mathf.Clamp(cur, 0, EnergyRules.MaxEnergy) + "/" + EnergyRules.MaxEnergy;
    }

    private static void BuildBarRow(RectTransform cardRt, Sprite solid, string prefix, string tag, float y, Color initialFill, out Image fillImg, out TextMeshProUGUI valueText)
    {
        const float tagW = 30f, gap = 6f, valW = 68f, rowH = 22f;
        float barX = HudLayoutRules.TopLeftPadX + tagW + gap;
        float barW = HudLayoutRules.TopLeftBarWidth;
        float barH = HudLayoutRules.TopLeftBarHeight;
        float valX = barX + barW + gap;

        var tagTmp = MakeText(prefix + "Tag", cardRt, new Vector2(HudLayoutRules.TopLeftPadX, y), new Vector2(tagW, rowH), 14f, FrontierPalette.TimberDark, TextAlignmentOptions.MidlineLeft);
        tagTmp.text = tag;
        tagTmp.fontStyle = FontStyles.Bold;

        // Dark pixel border + trough
        var border = MakeImage(prefix + "Back", cardRt, solid, FrontierPalette.InkDark, new Vector2(barW, barH), new Vector2(barX, y - 2f));
        var inner = MakeImage(prefix + "Trough", border.transform, solid, FrontierPalette.SlatePanel, new Vector2(barW - 4f, barH - 4f), new Vector2(2f, -2f));
        fillImg = MakeImage(prefix + "Fill", inner.transform, solid, initialFill, new Vector2(barW - 4f, barH - 4f), Vector2.zero);
        UiKit.SetBar(fillImg, 1f);

        // Crisp 2px top sheen on the bar
        var sheen = MakeImage(prefix + "Sheen", fillImg.transform, solid, FrontierPalette.WithAlpha(Color.white, 0.25f), new Vector2(barW - 4f, 2f), Vector2.zero);
        var srt = sheen.rectTransform;
        srt.anchorMin = new Vector2(0f, 1f); srt.anchorMax = new Vector2(1f, 1f);
        srt.pivot = new Vector2(0.5f, 1f);
        srt.offsetMin = new Vector2(0f, -2f); srt.offsetMax = Vector2.zero;

        valueText = MakeText(prefix + "Label", cardRt, new Vector2(valX, y), new Vector2(valW, rowH), 14f, FrontierPalette.InkDark, TextAlignmentOptions.MidlineRight);
    }

    private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color, Vector2 size, Vector2 pos)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return img;
    }

    private static TextMeshProUGUI MakeText(string name, Transform parent, Vector2 pos, Vector2 size, float fontSize, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        UiKit.ApplyFont(t);
        t.fontSize = fontSize;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Truncate;
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return t;
    }
}
