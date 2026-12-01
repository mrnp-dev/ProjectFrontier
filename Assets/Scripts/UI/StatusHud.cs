using ProjectFrontier.Farm;
using ProjectFrontier.TouchInput;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Top-left status module (#143): player name plus an always-on HP bar. Built at runtime like EnergyHud. HP is polled at 4 Hz from
/// the combat state (null outside the ruins means full), and the bar and label only redraw when the values change.
/// </summary>
public sealed class StatusHud : MonoBehaviour
{
    private const float BarWidth = 60f, Interval = 0.25f;
    private Image _fill;
    private TextMeshProUGUI _name, _hp;
    private int _shownHp = -1, _shownMax = -1;
    private float _next;
    private string _shownName;

    public static StatusHud Create(Transform parent)
    {
        var go = new GameObject("StatusHud");
        go.transform.SetParent(parent, false);
        var hud = go.AddComponent<StatusHud>();
        hud.Build();
        return hud;
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(480f, 270f);
        RectTransform safe = SafeAreaFitter.CreateChild(transform, "StatusSafeArea");
        Sprite solid = ProjectFrontier.PixelArtFactory.GetSolidUiSprite();

        _name = MakeText("PlayerName", safe, new Vector2(6f, -2f), new Vector2(110f, 12f), 9f);
        Image back = MakeImage("HpBack", safe, solid, new Color(0f, 0f, 0f, 0.55f), new Vector2(BarWidth + 2f, 10f), new Vector2(6f, -15f));
        _fill = MakeImage("HpFill", back.transform, solid, StatusHudMath.HpColor(1f), new Vector2(BarWidth, 8f), new Vector2(1f, -1f));
        _hp = MakeText("HpLabel", safe, new Vector2(70f, -14f), new Vector2(70f, 12f), 8f);
        Refresh(true);
    }

    private void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Interval;
        Refresh(false);
    }

    private void Refresh(bool force)
    {
        int hp, max;
        var combat = ProjectFrontier.FrontierCombatManager.Instance;
        if (combat != null && combat.Player != null) { hp = combat.Player.Hp; max = combat.Player.MaxHp; }
        else { hp = _shownMax > 0 ? _shownMax : 1; max = hp; }
        if (force || StatusHudMath.Changed(_shownHp, _shownMax, hp, max))
        {
            _shownHp = hp; _shownMax = max;
            float f = StatusHudMath.HpFraction(hp, max);
            _fill.rectTransform.sizeDelta = new Vector2(StatusHudMath.HpFillWidth(BarWidth, hp, max), 8f);
            _fill.color = StatusHudMath.HpColor(f);
            _hp.text = StatusHudMath.HpLabel(hp, max);
        }
        var farm = ProjectFrontier.FrontierFarmManager.Instance;
        string n = farm != null ? farm.PlayerName : null;
        if (force || n != _shownName)
        {
            _shownName = n;
            _name.text = StatusHudMath.DisplayName(n, ProjectFrontier.Net.PlayerProfileRules.DefaultName);
        }
    }

    private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color, Vector2 size, Vector2 pos)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite; img.color = color; img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return img;
    }

    private static TextMeshProUGUI MakeText(string name, Transform parent, Vector2 pos, Vector2 size, float font)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = font; t.alignment = TextAlignmentOptions.TopLeft; t.color = Color.white; t.raycastTarget = false;
        t.enableWordWrapping = false;
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return t;
    }
}
