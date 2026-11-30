using ProjectFrontier.Farm;
using ProjectFrontier.TouchInput;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Placeholder energy bar (#69), built at runtime so no scene regeneration is needed. Redraws only when energy changes.</summary>
public sealed class EnergyHud : MonoBehaviour
{
    private const float BarWidth = 60f;
    private EnergyState _energy;
    private Image _fill;

    public static EnergyHud Create(Transform parent, EnergyState energy)
    {
        var go = new GameObject("EnergyHud");
        go.transform.SetParent(parent, false);
        var hud = go.AddComponent<EnergyHud>();
        hud.Build(energy);
        return hud;
    }

    private void Build(EnergyState energy)
    {
        _energy = energy;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(480f, 270f);
        // #95: the fitter lives on a child, not the Canvas object (the Canvas drives its own RectTransform).
        RectTransform safe = SafeAreaFitter.CreateChild(transform, "EnergySafeArea");
        Sprite solid = ProjectFrontier.PixelArtFactory.GetSolidUiSprite();
        Image back = MakeImage("EnergyBack", safe, solid, new Color(0f, 0f, 0f, 0.55f), new Vector2(BarWidth + 2f, 8f));
        _fill = MakeImage("EnergyFill", back.transform, solid, new Color(0.45f, 0.85f, 0.4f), new Vector2(BarWidth, 6f));
        _fill.rectTransform.anchoredPosition = new Vector2(1f, -1f);
        var rt = back.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(6f, -34f);   // under the top-left status area
        _energy.Changed += Redraw;
        Redraw();
    }

    private void OnDestroy()
    {
        if (_energy != null) _energy.Changed -= Redraw;
    }

    private void Redraw()
    {
        if (_fill == null) return;
        float t = EnergyBarMath.FillFraction(_energy.Current, EnergyRules.MaxEnergy);
        _fill.rectTransform.sizeDelta = new Vector2(EnergyBarMath.FillWidth(BarWidth, t), 6f);
        _fill.color = EnergyBarMath.FillColor(_energy.IsTired, t);
    }

    private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite; img.color = color; img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = size;
        return img;
    }
}
