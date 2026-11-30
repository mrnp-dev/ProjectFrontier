using ProjectFrontier;
using ProjectFrontier.Farm;
using ProjectFrontier.TouchInput;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bottom toolbar (#96): tool slots plus a BAG toggle that opens/closes the inventory panel. Built at runtime like EnergyHud
/// (no scene regeneration), placeholder art. Hidden while the combat buttons show. Repaints only when the selection changes.
/// </summary>
public sealed class ToolbarHud : MonoBehaviour
{
    public static ToolbarHud Instance { get; private set; }

    private static readonly Color Idle = new Color(0.16f, 0.18f, 0.26f, 0.85f);
    private static readonly Color Selected = new Color(0.30f, 0.62f, 0.55f, 0.95f);
    private static readonly Color Empty = new Color(0.10f, 0.10f, 0.14f, 0.45f);

    private ToolbarState _toolbar;
    private readonly Image[] _slotImages = new Image[ToolbarState.SlotCount];
    private GameObject _root;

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
        if (Instance != null && Instance._root != null && Instance._root.activeSelf == combat) Instance._root.SetActive(!combat);
    }

    private void Build(ToolbarState toolbar)
    {
        Instance = this;
        _toolbar = toolbar;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 29;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(CombatButtonLayout.CanvasWidth, CombatButtonLayout.CanvasHeight);
        gameObject.AddComponent<GraphicRaycaster>();
        RectTransform safe = SafeAreaFitter.CreateChild(transform, "ToolbarSafeArea");
        _root = safe.gameObject;
        Sprite solid = ProjectFrontier.PixelArtFactory.GetSolidUiSprite();

        for (int i = 0; i < ToolbarState.SlotCount; i++)
        {
            int slot = i;
            Button b = MakeButton(safe, "ToolSlot" + (i + 1), solid, ToolbarState.Label(i), i);
            _slotImages[i] = b.GetComponent<Image>();
            b.onClick.AddListener(() => _toolbar.Select(slot));
        }
        Button bag = MakeButton(safe, "ToolbarBag", solid, "BAG", ToolbarState.SlotCount);
        bag.GetComponent<Image>().color = new Color(0.2f, 0.45f, 0.5f, 0.95f);
        bag.onClick.AddListener(() => { if (FrontierFarmUI.Instance != null) FrontierFarmUI.Instance.ToggleBag(); });

        _toolbar.Changed += Repaint;
        Repaint();
    }

    private void OnDestroy()
    {
        if (_toolbar != null) _toolbar.Changed -= Repaint;
        if (Instance == this) Instance = null;
    }

    private void Repaint()
    {
        for (int i = 0; i < _slotImages.Length; i++)
            _slotImages[i].color = ToolbarState.IsEmpty(i) ? Empty : (i == _toolbar.SelectedSlot ? Selected : Idle);
    }

    private static Button MakeButton(Transform parent, string name, Sprite solid, string label, int index)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = solid;
        img.color = Idle;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(ToolbarLayout.ButtonLeft(index), ToolbarLayout.Bottom);
        rt.sizeDelta = new Vector2(ToolbarLayout.ButtonSize, ToolbarLayout.ButtonSize);
        var tgo = new GameObject("Label", typeof(RectTransform));
        tgo.transform.SetParent(go.transform, false);
        var t = tgo.AddComponent<TextMeshProUGUI>();
        t.text = label; t.fontSize = 15f; t.alignment = TextAlignmentOptions.Center; t.color = Color.white; t.raycastTarget = false;
        var trt = t.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        return go.GetComponent<Button>();
    }
}
