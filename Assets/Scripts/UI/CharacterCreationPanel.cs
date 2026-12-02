using System;
using ProjectFrontier;
using ProjectFrontier.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Character creation (#149), shown after NEW GAME on an empty slot: name field (system on-screen keyboard on Android), four
/// placeholder look swatches, CREATE and BACK. Validation lives in PlayerProfileRules. Built once; the message text is rewritten
/// only when the checked result changes.
/// </summary>
public sealed class CharacterCreationPanel : MonoBehaviour
{
    private static readonly Color[] LookColors =
    {
        new Color(0.85f, 0.62f, 0.45f), new Color(0.55f, 0.75f, 0.95f), new Color(0.65f, 0.85f, 0.55f), new Color(0.9f, 0.7f, 0.9f)
    };

    private TMP_InputField _input;
    private TextMeshProUGUI _message;
    private Button _create;
    private readonly Image[] _swatch = new Image[PlayerProfileRules.LookCount];
    private int _look;
    private NameCheck _shown = (NameCheck)(-1);
    private Action<string, int> _onConfirm;

    public bool IsOpen => gameObject.activeSelf;

    public static CharacterCreationPanel Create(Transform parent, Action<string, int> onConfirm)
    {
        var go = new GameObject("CharacterCreationPanel", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.09f, 1f);
        var p = go.AddComponent<CharacterCreationPanel>();
        p._onConfirm = onConfirm;
        p.Build();
        go.SetActive(false);
        return p;
    }

    public void Open()
    {
        _input.text = string.Empty; _look = 0; _shown = (NameCheck)(-1);
        gameObject.SetActive(true);
        transform.SetAsLastSibling();   // always the topmost sibling: nothing may sit over CREATE (#194)
        Validate();
        RefreshLook();
    }

    public void Close() => gameObject.SetActive(false);

    private void Build()
    {
        Sprite solid = PixelArtFactory.GetSolidUiSprite();
        Text("Title", new Vector2(0.5f, 0.88f), new Vector2(600f, 50f), 34f, "CREATE YOUR FARMER", transform);
        Text("NameLabel", new Vector2(0.5f, 0.74f), new Vector2(400f, 30f), 22f, "Name", transform);

        var fieldGo = new GameObject("NameField", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
        fieldGo.transform.SetParent(transform, false);
        var frt = (RectTransform)fieldGo.transform;
        frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0.64f); frt.pivot = new Vector2(0.5f, 0.5f); frt.sizeDelta = new Vector2(420f, 60f);
        fieldGo.GetComponent<Image>().color = new Color(0.14f, 0.16f, 0.24f, 1f);
        var vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        vp.transform.SetParent(fieldGo.transform, false);
        var vrt = (RectTransform)vp.transform; vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = new Vector2(12f, 4f); vrt.offsetMax = new Vector2(-12f, -4f);
        var txt = Text("Text", Vector2.zero, Vector2.zero, 26f, string.Empty, vp.transform);
        var trt = txt.rectTransform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        txt.alignment = TextAlignmentOptions.Left; txt.raycastTarget = true;
        var ph = Text("Placeholder", Vector2.zero, Vector2.zero, 24f, "Tap to type...", vp.transform);
        var prt = ph.rectTransform; prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = prt.offsetMax = Vector2.zero;
        ph.alignment = TextAlignmentOptions.Left; ph.color = new Color(1f, 1f, 1f, 0.4f);
        _input = fieldGo.GetComponent<TMP_InputField>();
        _input.textViewport = vrt; _input.textComponent = txt; _input.placeholder = ph;
        _input.lineType = TMP_InputField.LineType.SingleLine;
        _input.contentType = TMP_InputField.ContentType.Standard;
        _input.characterLimit = PlayerProfileRules.MaxNameLength + 4;   // trim slack; the rule enforces the real limit
        _input.onValueChanged.AddListener(_ => Validate());

        _message = Text("Message", new Vector2(0.5f, 0.55f), new Vector2(700f, 30f), 20f, string.Empty, transform);
        _message.color = new Color(1f, 0.75f, 0.5f);

        Text("LookLabel", new Vector2(0.5f, 0.45f), new Vector2(400f, 30f), 22f, "Look", transform);
        for (int i = 0; i < _swatch.Length; i++)
        {
            int look = i;
            var go = new GameObject("Look" + i, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f + (i - 1.5f) * 0.1f, 0.35f); rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(76f, 76f);
            _swatch[i] = go.GetComponent<Image>(); _swatch[i].sprite = solid;
            go.GetComponent<Button>().onClick.AddListener(() => { _look = look; RefreshLook(); });
        }

        _create = MakeButton("Create", solid, new Vector2(0.5f, 0.2f), new Vector2(260f, 62f), new Color(0.30f, 0.62f, 0.55f, 0.95f), "CREATE");
        _create.onClick.AddListener(() => { if (PlayerProfileRules.IsValid(_input.text)) _onConfirm?.Invoke(PlayerProfileRules.Trim(_input.text), _look); });
        var back = MakeButton("Back", solid, new Vector2(0.5f, 0.1f), new Vector2(260f, 52f), new Color(0.16f, 0.18f, 0.26f, 0.9f), "BACK");
        back.onClick.AddListener(() => Back());
    }

    /// <summary>Closes the panel. Returns false when it was not open.</summary>
    public bool Back()
    {
        if (!IsOpen) return false;
        Close();
        return true;
    }

    private void Validate()
    {
        NameCheck c = PlayerProfileRules.Check(_input.text);
        if (c == _shown) return;
        _shown = c;
        // Empty is not an error yet: no message until the player typed something.
        _message.text = c == NameCheck.Empty ? string.Empty : PlayerProfileRules.Message(c);
        _create.interactable = c == NameCheck.Ok;
    }

    private void RefreshLook()
    {
        for (int i = 0; i < _swatch.Length; i++)
        {
            _swatch[i].color = i == _look ? LookColors[i] : LookColors[i] * 0.55f;
            _swatch[i].transform.localScale = i == _look ? Vector3.one * 1.12f : Vector3.one;
        }
    }

    private TextMeshProUGUI Text(string name, Vector2 anchor, Vector2 size, float font, string text, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = font; t.alignment = TextAlignmentOptions.Center; t.color = Color.white; t.raycastTarget = false; t.text = text;
        t.enableWordWrapping = false;
        var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = size;
        return t;
    }

    private Button MakeButton(string name, Sprite solid, Vector2 anchor, Vector2 size, Color color, string label)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(transform, false);
        var img = go.GetComponent<Image>(); img.sprite = solid; img.color = color;
        var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = size;
        var l = Text("Label", Vector2.zero, size, 22f, label, go.transform);
        var lr = l.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
        return go.GetComponent<Button>();
    }
}
