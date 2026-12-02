using System;
using ProjectFrontier;
using ProjectFrontier.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Map selection (#150), shown after a slot is chosen/created and before the run starts. Rows come from AreaCatalog; locked areas
/// are greyed with their hint. Built once; texts are rewritten only on Open.
/// </summary>
public sealed class MapSelectPanel : MonoBehaviour
{
    private Action<string> _onPick;
    private Action _onBack;
    private Button[] _buttons;
    private TextMeshProUGUI[] _labels;

    public bool IsOpen => gameObject.activeSelf;

    public static MapSelectPanel Create(Transform parent, Action<string> onPick, Action onBack = null)
    {
        var go = new GameObject("MapSelectPanel", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.09f, 1f);
        var p = go.AddComponent<MapSelectPanel>();
        p._onPick = onPick;
        p._onBack = onBack;
        p.Build();
        go.SetActive(false);
        return p;
    }

    public void Open()
    {
        transform.SetAsLastSibling();
        var farm = FrontierFarmManager.Instance;
        int day = farm != null ? farm.CurrentDay : 1;
        for (int i = 0; i < AreaCatalog.All.Length; i++)
        {
            var a = AreaCatalog.All[i];
            bool open = AreaCatalog.IsUnlocked(a, day);
            _buttons[i].interactable = open;
            _labels[i].text = open ? a.Name : a.Name + "\n" + AreaCatalog.Hint(a, day);
            _labels[i].color = open ? Color.white : new Color(1f, 1f, 1f, 0.45f);
        }
        gameObject.SetActive(true);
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
        MakeText("Title", new Vector2(0.5f, 0.88f), new Vector2(600f, 50f), 34f, "CHOOSE A MAP", transform);
        int n = AreaCatalog.All.Length;
        _buttons = new Button[n]; _labels = new TextMeshProUGUI[n];
        for (int i = 0; i < n; i++)
        {
            string id = AreaCatalog.All[i].Id;
            var go = new GameObject("Area_" + id, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.7f - i * 0.17f); rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(420f, 80f);
            var img = go.GetComponent<Image>(); img.sprite = solid; img.color = new Color(0.30f, 0.62f, 0.55f, 0.95f);
            _buttons[i] = go.GetComponent<Button>();
            var cb = _buttons[i].colors; cb.disabledColor = new Color(0.4f, 0.4f, 0.45f, 0.8f); _buttons[i].colors = cb;
            _labels[i] = MakeText("Label", Vector2.zero, Vector2.zero, 24f, string.Empty, go.transform);
            var lr = _labels[i].rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
            _buttons[i].onClick.AddListener(() => { gameObject.SetActive(false); _onPick?.Invoke(id); });
        }
        var back = new GameObject("Back", typeof(RectTransform), typeof(Image), typeof(Button));
        back.transform.SetParent(transform, false);
        var brt = (RectTransform)back.transform;
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.12f); brt.pivot = new Vector2(0.5f, 0.5f); brt.sizeDelta = new Vector2(240f, 56f);
        var bi = back.GetComponent<Image>(); bi.sprite = solid; bi.color = new Color(0.16f, 0.18f, 0.26f, 0.9f);
        var bl = MakeText("Label", Vector2.zero, Vector2.zero, 22f, "BACK", back.transform);
        var blr = bl.rectTransform; blr.anchorMin = Vector2.zero; blr.anchorMax = Vector2.one; blr.offsetMin = blr.offsetMax = Vector2.zero;
        back.GetComponent<Button>().onClick.AddListener(() => Back());
    }

    private static TextMeshProUGUI MakeText(string name, Vector2 anchor, Vector2 size, float font, string text, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = font; t.alignment = TextAlignmentOptions.Center; t.color = Color.white; t.raycastTarget = false; t.text = text;
        t.enableWordWrapping = false;
        var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = anchor; rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = size;
        return t;
    }
}
