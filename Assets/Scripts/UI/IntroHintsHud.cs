using ProjectFrontier.Farm;
using ProjectFrontier.Net;
using ProjectFrontier.TouchInput;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Loading tip card + once-only first-run hints (#152). Runtime-built, placeholder art. The seen mask lives in PlayerPrefs per save slot
/// (device-local, outside the cloud save, so no save-format change). Tap anywhere skips the loading card or the current hint; hints
/// also time out. One text update per state change, no per-frame allocation.
/// </summary>
public sealed class IntroHintsHud : MonoBehaviour
{
    private const float LoadingSeconds = 1.6f, HintSeconds = 5f, GapSeconds = 1.5f;
    private static int s_tipCounter;
    private GameObject _panel;
    private TextMeshProUGUI _title, _body;
    private Button _skip;
    private int _mask, _current = -1;
    private float _until;
    private bool _loading = true;
    private string _key;

    public static IntroHintsHud Create(Transform parent, int slot)
    {
        var go = new GameObject("IntroHintsHud");
        go.transform.SetParent(parent, false);
        var hud = go.AddComponent<IntroHintsHud>();
        hud.Build(slot);
        return hud;
    }

    private void Build(int slot)
    {
        _key = HintRules.SlotKey(SaveSlots.Clamp(slot));
        _mask = PlayerPrefs.GetInt(_key, 0);
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(480f, 270f);
        gameObject.AddComponent<GraphicRaycaster>();
        Sprite solid = ProjectFrontier.PixelArtFactory.GetSolidUiSprite();

        _panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(Button));
        _panel.transform.SetParent(transform, false);
        var img = _panel.GetComponent<Image>();
        img.sprite = solid;
        var rt = (RectTransform)_panel.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        _skip = _panel.GetComponent<Button>();
        _skip.targetGraphic = img;
        _skip.onClick.AddListener(Skip);
        _title = MakeText("Title", new Vector2(0f, 20f), 16f);
        _body = MakeText("Body", new Vector2(0f, -8f), 11f);
        ShowLoading();
    }

    private void ShowLoading()
    {
        _loading = true;
        _panel.GetComponent<Image>().color = new Color(0.08f, 0.1f, 0.14f, 1f);
        _title.text = "Loading...";
        _body.text = "Tip: " + HintRules.TipAt(HintRules.Tips, s_tipCounter++) + "\n(tap to skip)";
        _panel.SetActive(true);
        _until = Time.unscaledTime + LoadingSeconds;
    }

    private void ShowNextHint()
    {
        _current = HintRules.NextUnseen(_mask);
        if (_current < 0) { _panel.SetActive(false); enabled = false; return; }
        _loading = false;
        _panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.0f);
        _title.text = string.Empty;
        _body.text = HintRules.HintText(_current) + "  (tap to dismiss)";
        _panel.SetActive(true);
        _until = Time.unscaledTime + HintSeconds;
    }

    private void Skip() => Advance();

    /// <summary>Forgets first-run hint progress for a slot, e.g. when that save slot is deleted.</summary>
    public static void ClearSlot(int slot)
    {
        PlayerPrefs.DeleteKey(HintRules.SlotKey(slot));
        PlayerPrefs.Save();
    }

    private void Advance()
    {
        if (_loading) { ShowNextHint(); return; }
        _mask = HintRules.MarkSeen(_mask, _current);
        PlayerPrefs.SetInt(_key, _mask);
        PlayerPrefs.Save();   // persist once per marked hint, never per frame
        _panel.SetActive(false);
        _until = Time.unscaledTime + GapSeconds;
        _current = -2;   // waiting between hints
    }

    private void Update()
    {
        if (Time.unscaledTime < _until) return;
        if (_current == -2) { ShowNextHint(); return; }
        // The 5 s timeout intentionally marks the hint seen through Advance(), so it does not reappear next run.
        Advance();
    }

    private TextMeshProUGUI MakeText(string name, Vector2 pos, float font)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(_panel.transform, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = font; t.alignment = TextAlignmentOptions.Center; t.color = Color.white; t.raycastTarget = false;
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(400f, 40f);
        rt.anchoredPosition = pos;
        return t;
    }
}
