using System;
using ProjectFrontier;
using ProjectFrontier.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Character creation (#149, UI kit #197), shown after NEW GAME on an empty slot: wood-and-parchment framed card inside
/// SafeRoot with a live procedural farmer preview on the left, name field + validation message and &lt; / &gt; colour look picker on
/// the right, and BACK / CREATE along the bottom. Validation and look stepping live in PlayerProfileRules; layout constants live
/// in CharacterCreationRules. Built once; labels and preview sprites are updated only when inputs change.
/// </summary>
public sealed class CharacterCreationPanel : MonoBehaviour
{
    private static readonly Color[] LookColors =
    {
        new Color(0.85f, 0.62f, 0.45f), new Color(0.55f, 0.75f, 0.95f), new Color(0.65f, 0.85f, 0.55f), new Color(0.9f, 0.7f, 0.9f)
    };

    private const float PreviewPixelScale = 8f;

    private TMP_InputField _input;
    private TextMeshProUGUI _message;
    private TextMeshProUGUI _previewName;
    private TextMeshProUGUI _lookName;
    private TextMeshProUGUI _lookIndex;
    private Image _lookSwatch;
    private Image _previewBody;
    private Image _previewHead;
    private Sprite[] _lookBodies;
    private Sprite[] _lookHeads;
    private Button _create;
    private TextMeshProUGUI _createLabel;
    private int _look;
    private NameCheck _shown = (NameCheck)(-1);
    private string _shownPreview;
    private Action<string, int> _onConfirm;

    public bool IsOpen => gameObject.activeSelf;

    public static CharacterCreationPanel Create(Transform parent, Action<string, int> onConfirm)
    {
        var go = new GameObject("CharacterCreationPanel", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var scrim = go.GetComponent<Image>();
        scrim.color = FrontierPalette.WithAlpha(FrontierPalette.InkDark, MenuStageRules.PanelScrimAlpha);   // translucent: the menu stage backdrop shows through (#208)
        scrim.raycastTarget = true;
        UiKit.Prewarm();
        var p = go.AddComponent<CharacterCreationPanel>();
        p._onConfirm = onConfirm;
        p.Build();
        go.SetActive(false);
        return p;
    }

    public void Open()
    {
        _input.text = string.Empty; _look = 0; _shown = (NameCheck)(-1); _shownPreview = null;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();   // always the topmost sibling: nothing may sit over CREATE (#194)
        Validate();
        RefreshLook();
    }

    public void Close() => gameObject.SetActive(false);

    private void Build()
    {
        Sprite solid = PixelArtFactory.GetSolidUiSprite();
        RectTransform safe = UiKit.SafeRoot(transform);

        var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image));
        cardGo.transform.SetParent(safe, false);
        Place((RectTransform)cardGo.transform, Vector2.zero, new Vector2(CharacterCreationRules.CardWidth, CharacterCreationRules.CardHeight));
        UiKit.StylePanel(cardGo.GetComponent<Image>(), dark: false);
        MenuArt.ApplyPanelFrame(cardGo.GetComponent<Image>());   // swappable art slot (#208)
        Transform card = cardGo.transform;

        Text("Title", new Vector2(0f, CharacterCreationRules.TitleY), new Vector2(CharacterCreationRules.InnerWidth, CharacterCreationRules.TitleHeight),
            34f, "CREATE YOUR FARMER", card, FrontierPalette.InkDark, TextAlignmentOptions.Center);

        var divider = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        divider.transform.SetParent(card, false);
        Place((RectTransform)divider.transform, new Vector2(0f, CharacterCreationRules.DividerY), new Vector2(CharacterCreationRules.InnerWidth, CharacterCreationRules.DividerHeight));
        var divImg = divider.GetComponent<Image>();
        divImg.sprite = solid; divImg.color = FrontierPalette.BrassBorder; divImg.raycastTarget = false;

        BuildPreview(card);
        BuildNameControls(card);
        BuildLookControls(card, solid);
        BuildBottomButtons(card);
    }

    private void BuildPreview(Transform card)
    {
        _lookBodies = new Sprite[PlayerProfileRules.LookCount];
        _lookHeads = new Sprite[PlayerProfileRules.LookCount];
        for (int i = 0; i < PlayerProfileRules.LookCount; i++)
        {
            Color c = LookColors[i % LookColors.Length];
            _lookBodies[i] = PixelArtFactory.GetCharacterBodySprite("creation_look_" + i, c, FrontierPalette.TimberDark);
            _lookHeads[i] = PixelArtFactory.GetCharacterHeadSprite("creation_look_" + i, FrontierPalette.TimberDark, Color.Lerp(c, FrontierPalette.InkDark, 0.18f));
        }

        var boxGo = new GameObject("PreviewBox", typeof(RectTransform), typeof(Image));
        boxGo.transform.SetParent(card, false);
        Place((RectTransform)boxGo.transform, new Vector2(CharacterCreationRules.PreviewX, CharacterCreationRules.PreviewY),
            new Vector2(CharacterCreationRules.PreviewWidth, CharacterCreationRules.PreviewHeight));
        var boxImg = boxGo.GetComponent<Image>();
        UiKit.StylePanel(boxImg, dark: true);
        boxImg.raycastTarget = false;

        // Layered 16-PPU farmer sprite matching FrontierSceneBuilder.BuildCharacter proportions.
        var rig = new GameObject("FarmerPreview", typeof(RectTransform));
        rig.transform.SetParent(boxGo.transform, false);
        Place((RectTransform)rig.transform, new Vector2(8f, -12f), Vector2.zero);

        Sprite foot = PixelArtFactory.GetCharacterFootSprite();
        MakePreviewPart(rig.transform, "Shadow", PixelArtFactory.GetGroundShadowSprite(), 14f, 6f, 0f, -7f);
        MakePreviewPart(rig.transform, "LeftFoot", foot, 6f, 5f, -3f, -5.5f);
        MakePreviewPart(rig.transform, "RightFoot", foot, 6f, 5f, 3f, -5.5f);
        MakePreviewPart(rig.transform, "Scarf", PixelArtFactory.GetScarfSprite(FrontierPalette.Terracotta), 8f, 6f, -5.5f, 2.5f);
        _previewBody = MakePreviewPart(rig.transform, "Body", _lookBodies[0], 14f, 12f, 0f, 0f);
        _previewHead = MakePreviewPart(rig.transform, "Head", _lookHeads[0], 14f, 12f, 0f, 9f);

        _previewName = Text("PreviewName", new Vector2(0f, -118f), new Vector2(CharacterCreationRules.PreviewWidth - 24f, 32f),
            24f, PlayerProfileRules.DefaultName, boxGo.transform, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
        _previewName.enableAutoSizing = true; _previewName.fontSizeMin = 16f; _previewName.fontSizeMax = 24f;
    }

    private static Image MakePreviewPart(Transform parent, string name, Sprite sprite, float texW, float texH, float texX, float texY)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, new Vector2(texX * PreviewPixelScale, texY * PreviewPixelScale),
            new Vector2(texW * PreviewPixelScale, texH * PreviewPixelScale));
        var img = go.GetComponent<Image>();
        img.sprite = sprite; img.color = Color.white; img.preserveAspect = true; img.raycastTarget = false;
        return img;
    }

    private void BuildNameControls(Transform card)
    {
        Vector2 rightSize = new Vector2(CharacterCreationRules.RightColWidth, CharacterCreationRules.LabelHeight);
        Text("NameLabel", new Vector2(CharacterCreationRules.RightColX, CharacterCreationRules.NameLabelY), rightSize,
            22f, "NAME", card, FrontierPalette.InkDark, TextAlignmentOptions.MidlineLeft);

        var fieldGo = new GameObject("NameField", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
        fieldGo.transform.SetParent(card, false);
        Place((RectTransform)fieldGo.transform, new Vector2(CharacterCreationRules.RightColX, CharacterCreationRules.NameFieldY),
            new Vector2(CharacterCreationRules.RightColWidth, CharacterCreationRules.NameFieldHeight));
        UiKit.StylePanel(fieldGo.GetComponent<Image>(), dark: true);

        var vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        vp.transform.SetParent(fieldGo.transform, false);
        var vrt = (RectTransform)vp.transform;
        vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one;
        vrt.offsetMin = new Vector2(18f, 10f); vrt.offsetMax = new Vector2(-18f, -10f);

        var txt = Text("Text", Vector2.zero, Vector2.zero, 28f, string.Empty, vp.transform, FrontierPalette.CreamParchment, TextAlignmentOptions.MidlineLeft);
        StretchFill(txt.rectTransform);
        txt.raycastTarget = true;

        var ph = Text("Placeholder", Vector2.zero, Vector2.zero, 26f, "Tap to type...", vp.transform,
            FrontierPalette.WithAlpha(FrontierPalette.CreamParchment, 0.55f), TextAlignmentOptions.MidlineLeft);
        StretchFill(ph.rectTransform);

        _input = fieldGo.GetComponent<TMP_InputField>();
        _input.textViewport = vrt; _input.textComponent = txt; _input.placeholder = ph;
        _input.caretColor = FrontierPalette.HearthGold;
        _input.selectionColor = FrontierPalette.WithAlpha(FrontierPalette.FrontierTeal, 0.45f);
        _input.lineType = TMP_InputField.LineType.SingleLine;
        _input.contentType = TMP_InputField.ContentType.Standard;
        _input.characterLimit = PlayerProfileRules.MaxNameLength + 4;   // trim slack; the rule enforces the real limit
        _input.onValueChanged.AddListener(_ => Validate());

        _message = Text("Message", new Vector2(CharacterCreationRules.RightColX, CharacterCreationRules.MessageY),
            new Vector2(CharacterCreationRules.RightColWidth, CharacterCreationRules.MessageHeight),
            20f, string.Empty, card, FrontierPalette.DuelistCrimson, TextAlignmentOptions.MidlineLeft);
    }

    private void BuildLookControls(Transform card, Sprite solid)
    {
        Text("LookLabel", new Vector2(CharacterCreationRules.RightColX, CharacterCreationRules.LookLabelY),
            new Vector2(CharacterCreationRules.RightColWidth, CharacterCreationRules.LabelHeight),
            22f, "LOOK COLOUR", card, FrontierPalette.InkDark, TextAlignmentOptions.MidlineLeft);

        var prev = MakeButton("LookPrev", new Vector2(CharacterCreationRules.LookPrevX, CharacterCreationRules.LookRowY),
            new Vector2(CharacterCreationRules.LookArrowWidth, CharacterCreationRules.LookRowHeight), "<", 30f, UiButtonStyle.Secondary, card);
        prev.onClick.AddListener(() => StepLook(-1));

        var displayGo = new GameObject("LookDisplay", typeof(RectTransform), typeof(Image));
        displayGo.transform.SetParent(card, false);
        Place((RectTransform)displayGo.transform, new Vector2(CharacterCreationRules.LookDisplayX, CharacterCreationRules.LookRowY),
            new Vector2(CharacterCreationRules.LookDisplayWidth, CharacterCreationRules.LookRowHeight));
        var displayImg = displayGo.GetComponent<Image>();
        UiKit.StylePanel(displayImg, dark: true);
        displayImg.raycastTarget = false;

        var swatchFrame = new GameObject("LookSwatchFrame", typeof(RectTransform), typeof(Image));
        swatchFrame.transform.SetParent(displayGo.transform, false);
        Place((RectTransform)swatchFrame.transform, new Vector2(-138f, 0f), new Vector2(44f, 44f));
        var sfImg = swatchFrame.GetComponent<Image>();
        sfImg.sprite = solid; sfImg.color = FrontierPalette.InkDark; sfImg.raycastTarget = false;

        var swatchGo = new GameObject("LookSwatch", typeof(RectTransform), typeof(Image));
        swatchGo.transform.SetParent(swatchFrame.transform, false);
        Place((RectTransform)swatchGo.transform, Vector2.zero, new Vector2(36f, 36f));
        _lookSwatch = swatchGo.GetComponent<Image>();
        _lookSwatch.sprite = solid; _lookSwatch.raycastTarget = false;

        _lookName = Text("LookName", new Vector2(4f, 0f), new Vector2(180f, 44f),
            28f, string.Empty, displayGo.transform, FrontierPalette.CreamParchment, TextAlignmentOptions.MidlineLeft);
        _lookIndex = Text("LookIndex", new Vector2(132f, 0f), new Vector2(72f, 36f),
            20f, string.Empty, displayGo.transform, FrontierPalette.WithAlpha(FrontierPalette.CreamParchment, 0.72f), TextAlignmentOptions.MidlineRight);

        var next = MakeButton("LookNext", new Vector2(CharacterCreationRules.LookNextX, CharacterCreationRules.LookRowY),
            new Vector2(CharacterCreationRules.LookArrowWidth, CharacterCreationRules.LookRowHeight), ">", 30f, UiButtonStyle.Secondary, card);
        next.onClick.AddListener(() => StepLook(1));
    }

    private void BuildBottomButtons(Transform card)
    {
        var back = MakeButton("Back", new Vector2(CharacterCreationRules.BackX, CharacterCreationRules.BottomRowY),
            new Vector2(CharacterCreationRules.ActionButtonWidth, CharacterCreationRules.ActionButtonHeight), "BACK", 24f, UiButtonStyle.Secondary, card);
        back.onClick.AddListener(() => { SynthAudioManager.Instance?.PlayUiClick(); Back(); });

        _create = MakeButton("Create", new Vector2(CharacterCreationRules.CreateX, CharacterCreationRules.BottomRowY),
            new Vector2(CharacterCreationRules.ActionButtonWidth, CharacterCreationRules.ActionButtonHeight), "CREATE", 24f, UiButtonStyle.Primary, card);
        _createLabel = _create.GetComponentInChildren<TextMeshProUGUI>();
        _create.onClick.AddListener(() =>
        {
            if (!PlayerProfileRules.IsValid(_input.text)) return;
            SynthAudioManager.Instance?.PlayUiClick();
            _onConfirm?.Invoke(PlayerProfileRules.Trim(_input.text), _look);
        });
    }

    /// <summary>Closes the panel. Returns false when it was not open.</summary>
    public bool Back()
    {
        if (!IsOpen) return false;
        Close();
        return true;
    }

    private void StepLook(int delta)
    {
        SynthAudioManager.Instance?.PlayUiClick();
        _look = PlayerProfileRules.StepLook(_look, delta);
        RefreshLook();
    }

    private void Validate()
    {
        string preview = PlayerProfileRules.PreviewName(_input.text);
        if (preview != _shownPreview)
        {
            _shownPreview = preview;
            _previewName.text = preview;
        }

        NameCheck c = PlayerProfileRules.Check(_input.text);
        if (c == _shown) return;
        _shown = c;
        // Empty is not an error yet: no message until the player typed something.
        _message.text = c == NameCheck.Empty ? string.Empty : PlayerProfileRules.Message(c);
        bool ok = c == NameCheck.Ok;
        _create.interactable = ok;
        if (_createLabel != null)
            _createLabel.color = ok ? FrontierPalette.CreamParchment : FrontierPalette.WithAlpha(FrontierPalette.CreamParchment, 0.72f);
    }

    private void RefreshLook()
    {
        int clamped = PlayerProfileRules.ClampLook(_look);
        _look = clamped;
        _lookSwatch.color = LookColors[clamped % LookColors.Length];
        _lookName.text = PlayerProfileRules.LookName(clamped);
        _lookIndex.text = (clamped + 1) + " / " + PlayerProfileRules.LookCount;
        _previewBody.sprite = _lookBodies[clamped];
        _previewHead.sprite = _lookHeads[clamped];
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

    private static TextMeshProUGUI Text(string name, Vector2 pos, Vector2 size, float font, string text, Transform parent, Color color, TextAlignmentOptions align)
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

    private static Button MakeButton(string name, Vector2 pos, Vector2 size, string label, float font, UiButtonStyle style, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, pos, size);
        var l = Text("Label", Vector2.zero, size, font, label, go.transform, FrontierPalette.CreamParchment, TextAlignmentOptions.Center);
        StretchFill(l.rectTransform);
        var btn = go.GetComponent<Button>();
        UiKit.StyleButton(btn, style, enforceTouchHeight: true);
        return btn;
    }
}
