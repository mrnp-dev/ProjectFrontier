using System;
using ProjectFrontier;
using ProjectFrontier.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Map selection (#150, UI kit #197), shown after a slot is chosen/created and before the run starts: wood-and-parchment
/// framed card inside SafeRoot with three location cards driven by AreaCatalog and a BACK button. Unlocked areas are inviting
/// clickable cards; locked areas are greyed/muted and non-clickable with their catalog hint. Layout constants live in
/// MapSelectRules. Built once; states and texts are updated only on Open().
/// </summary>
public sealed class MapSelectPanel : MonoBehaviour
{
    private static readonly Color LockedCardTint = new Color(0.73f, 0.75f, 0.77f, 1f);
    private static readonly Color LockedIconTint = new Color(0.55f, 0.57f, 0.60f, 0.75f);
    private static readonly Color LockedNameColor = Color.Lerp(FrontierPalette.InkDark, FrontierPalette.ForgeSoot, 0.45f);
    private static readonly Color CardPressedTint = new Color(0.78f, 0.78f, 0.78f, 1f);

    private Action<string> _onPick;
    private Action _onBack;
    private Button[] _buttons;
    private Image[] _cardImages;
    private Image[] _vignetteImages;
    private Image[] _iconImages;
    private TextMeshProUGUI[] _nameLabels;
    private Image[] _statusImages;
    private TextMeshProUGUI[] _statusLabels;

    public bool IsOpen => gameObject.activeSelf;

    public static MapSelectPanel Create(Transform parent, Action<string> onPick, Action onBack = null)
    {
        var go = new GameObject("MapSelectPanel", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var scrim = go.GetComponent<Image>();
        scrim.color = FrontierPalette.WithAlpha(FrontierPalette.InkDark, MenuStageRules.PanelScrimAlpha);   // translucent: the menu stage backdrop shows through (#208)
        scrim.raycastTarget = true;
        UiKit.Prewarm();
        var p = go.AddComponent<MapSelectPanel>();
        p._onPick = onPick;
        p._onBack = onBack;
        p.Build();
        go.SetActive(false);
        return p;
    }

    public void Open()
    {
        var farm = FrontierFarmManager.Instance;
        int day = farm != null ? farm.CurrentDay : 1;
        for (int i = 0; i < AreaCatalog.All.Length; i++)
        {
            var a = AreaCatalog.All[i];
            bool open = AreaCatalog.IsUnlocked(a, day);
            _buttons[i].interactable = open;

            UiKit.StylePanel(_cardImages[i], dark: open);
            _cardImages[i].color = open ? Color.white : LockedCardTint;

            UiKit.StyleSlot(_vignetteImages[i], selected: open);
            _iconImages[i].color = open ? Color.white : LockedIconTint;

            _nameLabels[i].text = a.Name;
            _nameLabels[i].color = open ? FrontierPalette.HearthGold : LockedNameColor;

            if (open)
            {
                _statusImages[i].sprite = UiKit.ButtonSprite(UiButtonStyle.Primary);
                _statusImages[i].type = Image.Type.Sliced;
                _statusImages[i].pixelsPerUnitMultiplier = 0.5f;
                _statusImages[i].color = Color.white;
            }
            else
            {
                UiKit.StyleSlot(_statusImages[i], selected: false);
            }

            _statusLabels[i].text = MapSelectRules.StatusText(a, day);
            _statusLabels[i].color = FrontierPalette.CreamParchment;
        }
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    public bool Back()
    {
        if (!IsOpen) return false;
        gameObject.SetActive(false);
        _onBack?.Invoke();   // return to the slots screen
        return true;
    }

    private void Build()
    {
        Sprite solid = PixelArtFactory.GetSolidUiSprite();
        RectTransform safe = UiKit.SafeRoot(transform);

        var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image));
        cardGo.transform.SetParent(safe, false);
        Place((RectTransform)cardGo.transform, Vector2.zero, new Vector2(MapSelectRules.CardWidth, MapSelectRules.CardHeight));
        UiKit.StylePanel(cardGo.GetComponent<Image>(), dark: false);
        Transform card = cardGo.transform;

        MakeText("Title", new Vector2(0f, MapSelectRules.TitleY), new Vector2(MapSelectRules.InnerWidth, MapSelectRules.TitleHeight),
            34f, MapSelectRules.TitleText, card, FrontierPalette.InkDark, TextAlignmentOptions.Center);

        var divider = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        divider.transform.SetParent(card, false);
        Place((RectTransform)divider.transform, new Vector2(0f, MapSelectRules.DividerY), new Vector2(MapSelectRules.InnerWidth, MapSelectRules.DividerHeight));
        var divImg = divider.GetComponent<Image>();
        divImg.sprite = solid; divImg.color = FrontierPalette.BrassBorder; divImg.raycastTarget = false;

        BuildAreaCards(card);
        BuildBackButton(card);
    }

    private void BuildAreaCards(Transform card)
    {
        int n = AreaCatalog.All.Length;
        float cardW = MapSelectRules.AreaCardWidthFor(n);
        _buttons = new Button[n];
        _cardImages = new Image[n];
        _vignetteImages = new Image[n];
        _iconImages = new Image[n];
        _nameLabels = new TextMeshProUGUI[n];
        _statusImages = new Image[n];
        _statusLabels = new TextMeshProUGUI[n];

        for (int i = 0; i < n; i++)
        {
            int idx = i;
            var area = AreaCatalog.All[i];
            string id = area.Id;
            float cx = MapSelectRules.AreaCardX(i, n);

            var go = new GameObject("Area_" + id, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(card, false);
            Place((RectTransform)go.transform, new Vector2(cx, MapSelectRules.AreaCardY), new Vector2(cardW, MapSelectRules.AreaCardHeight));

            var bg = go.GetComponent<Image>();
            UiKit.StylePanel(bg, dark: true);
            _cardImages[i] = bg;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = CardPressedTint;
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;   // locked visuals are styled explicitly in Open()
            btn.colors = colors;
            btn.onClick.AddListener(() =>
            {
                if (!_buttons[idx].interactable) return;
                SynthAudioManager.Instance?.PlayUiClick();
                gameObject.SetActive(false);
                _onPick?.Invoke(id);
            });
            _buttons[i] = btn;

            // Art vignette box
            var vignetteGo = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
            vignetteGo.transform.SetParent(go.transform, false);
            Place((RectTransform)vignetteGo.transform, new Vector2(0f, MapSelectRules.AreaVignetteY),
                new Vector2(MapSelectRules.AreaVignetteWidth, MapSelectRules.AreaVignetteHeight));
            var vigImg = vignetteGo.GetComponent<Image>();
            UiKit.StyleSlot(vigImg, selected: false);
            vigImg.raycastTarget = false;
            _vignetteImages[i] = vigImg;

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(vignetteGo.transform, false);
            var iconImg = iconGo.GetComponent<Image>();
            Sprite sprite = AreaSprite(id);
            iconImg.sprite = sprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            Place((RectTransform)iconGo.transform, Vector2.zero, ScaledSpriteSize(sprite));
            _iconImages[i] = iconImg;

            // Area title
            _nameLabels[i] = MakeText("Name", new Vector2(0f, MapSelectRules.AreaNameY),
                new Vector2(MapSelectRules.AreaNameWidth, MapSelectRules.AreaNameHeight),
                26f, area.Name, go.transform, FrontierPalette.HearthGold, TextAlignmentOptions.Center);

            // Bottom action CTA (unlocked) / hint pill (locked)
            var statusGo = new GameObject("Status", typeof(RectTransform), typeof(Image));
            statusGo.transform.SetParent(go.transform, false);
            Place((RectTransform)statusGo.transform, new Vector2(0f, MapSelectRules.AreaStatusY),
                new Vector2(MapSelectRules.AreaStatusWidth, MapSelectRules.AreaStatusHeight));
            var statusImg = statusGo.GetComponent<Image>();
            UiKit.StyleSlot(statusImg, selected: false);
            statusImg.raycastTarget = false;
            _statusImages[i] = statusImg;

            var statusText = MakeText("Label", Vector2.zero,
                new Vector2(MapSelectRules.AreaStatusWidth, MapSelectRules.AreaStatusHeight),
                22f, string.Empty, statusGo.transform, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
            StretchFill(statusText.rectTransform);
            _statusLabels[i] = statusText;
        }
    }

    private void BuildBackButton(Transform card)
    {
        var go = new GameObject("Back", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(card, false);
        Place((RectTransform)go.transform, new Vector2(MapSelectRules.BackX, MapSelectRules.BackY),
            new Vector2(MapSelectRules.BackButtonWidth, MapSelectRules.BackButtonHeight));
        var label = MakeText("Label", Vector2.zero, new Vector2(MapSelectRules.BackButtonWidth, MapSelectRules.BackButtonHeight),
            24f, MapSelectRules.BackLabel, go.transform, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
        StretchFill(label.rectTransform);
        var btn = go.GetComponent<Button>();
        UiKit.StyleButton(btn, UiButtonStyle.Secondary, enforceTouchHeight: true);
        btn.onClick.AddListener(() => { SynthAudioManager.Instance?.PlayUiClick(); Back(); });
    }

    private static Sprite AreaSprite(string id)
    {
        switch (id)
        {
            case AreaCatalog.FarmId: return PixelArtFactory.GetCottageSprite();
            case "dungeon": return PixelArtFactory.GetRuinsGateSprite();
            case "woods": return PixelArtFactory.GetPineTreeSprite();
            default: return PixelArtFactory.GetLanternPostSprite();
        }
    }

    private static Vector2 ScaledSpriteSize(Sprite sprite)
    {
        if (sprite == null || sprite.rect.width <= 0f || sprite.rect.height <= 0f)
            return new Vector2(MapSelectRules.IconMaxHeight, MapSelectRules.IconMaxHeight);
        float scale = Mathf.Max(1f, Mathf.Floor(Mathf.Min(
            MapSelectRules.IconMaxWidth / sprite.rect.width,
            MapSelectRules.IconMaxHeight / sprite.rect.height)));
        return new Vector2(sprite.rect.width * scale, sprite.rect.height * scale);
    }

    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void StretchFill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static TextMeshProUGUI MakeText(string name, Vector2 pos, Vector2 size, float font, string text, Transform parent, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = font; t.alignment = align; t.color = color; t.raycastTarget = false; t.text = text;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.ApplyFont(t);
        Place(t.rectTransform, pos, size);
        return t;
    }
}
