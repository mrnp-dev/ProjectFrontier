using ProjectFrontier;
using ProjectFrontier.Net;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu stage (#208): a full-screen runtime-built sky (gradient, drifting clouds, two hill silhouettes) that sits behind Home, the slot
/// list, character creation, the map picker and Home settings. While it is active the world camera draws nothing (culling mask 0) and the
/// world scripts skip their per-frame work (FrontierGameLoop.AtMenuStage), so the farm, NPCs and gameplay HUD are neither visible nor updating.
/// The GameObject is activated by FrontierShellUI for RunState.Ready only; OnEnable/OnDisable swap the camera mask, so a run restores it.
/// Cost: 3 small textures built once, 5 anchoredPosition writes per frame, no allocation.
/// </summary>
public sealed class MenuStage : MonoBehaviour
{
    private static Sprite _sky, _cloud, _hillFar, _hillNear;

    private RectTransform _root;
    private readonly RectTransform[] _clouds = new RectTransform[MenuStageRules.CloudCount];
    private Camera _cam;
    private int _savedMask;
    private bool _masked;

    /// <summary>Finds or builds the stage as the first (backmost) child of the canvas. <paramref name="visible"/> is the current RunState.Ready.</summary>
    public static MenuStage EnsureFor(Transform canvas, bool visible)
    {
        var existing = canvas.GetComponentInChildren<MenuStage>(true);
        if (existing != null) { existing.gameObject.SetActive(visible); return existing; }
        var go = new GameObject("MenuStage", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        go.transform.SetAsFirstSibling();
        var stage = go.AddComponent<MenuStage>();
        stage.Build();
        go.SetActive(visible);
        return stage;
    }

    private void Build()
    {
        _root = (RectTransform)transform;
        Stretch(_root, 0f, 1f);

        Sprite sky = MenuArt.Load(MenuStageRules.ArtSky) ?? (_sky != null ? _sky : (_sky = MakeSky()));
        MakeImage("Sky", _root, sky, Color.white, 0f, 1f);

        Sprite cloud = MenuArt.Load(MenuStageRules.ArtClouds) ?? (_cloud != null ? _cloud : (_cloud = MakeCloud()));
        for (int i = 0; i < _clouds.Length; i++)
        {
            Image img = MakeImage("Cloud" + i, _root, cloud, Color.white, 0f, 0f);
            var rt = img.rectTransform;
            float k = MenuStageRules.CloudSizeScale(i);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, MenuStageRules.CloudYFraction(i));
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(MenuStageRules.CloudWidth * k, MenuStageRules.CloudHeight * k);
            _clouds[i] = rt;
        }

        Sprite far = MenuArt.Load(MenuStageRules.ArtHillsFar) ?? (_hillFar != null ? _hillFar : (_hillFar = MakeHills(0, new Color(0.44f, 0.66f, 0.58f), new Color(0.55f, 0.76f, 0.66f))));
        MakeImage("HillsFar", _root, far, Color.white, 0f, MenuStageRules.HillScreenFraction(0));
        Sprite near = MenuArt.Load(MenuStageRules.ArtHillsNear) ?? (_hillNear != null ? _hillNear : (_hillNear = MakeHills(1, new Color(0.25f, 0.45f, 0.33f), new Color(0.34f, 0.57f, 0.38f))));
        MakeImage("HillsNear", _root, near, Color.white, 0f, MenuStageRules.HillScreenFraction(1));
    }

    private void OnEnable()
    {
        if (_masked) return;
        _cam = Camera.main;
        if (_cam == null) return;
        _savedMask = _cam.cullingMask;
        _cam.cullingMask = 0;   // the world draws nothing behind the stage
        _masked = true;
    }

    private void OnDisable() => Unmask();

    private void OnDestroy() => Unmask();

    private void Unmask()
    {
        if (!_masked) return;
        _masked = false;
        if (_cam != null) _cam.cullingMask = _savedMask;
    }

    private void Update()
    {
        if (_root == null) return;
        float w = _root.rect.width;
        float t = Time.unscaledTime;
        for (int i = 0; i < _clouds.Length; i++)
        {
            RectTransform c = _clouds[i];
            if (c == null) continue;
            c.anchoredPosition = new Vector2(MenuStageRules.CloudX(i, t, w, MenuStageRules.CloudWidth), 0f);
        }
    }

    // ----- procedural placeholders: built once per process, point filtered (pixel art) except the sky gradient -----

    private static Sprite MakeSky()
    {
        const int h = 64;
        var tex = new Texture2D(1, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "MenuSky" };
        var px = new Color32[h];
        for (int y = 0; y < h; y++)
        {
            MenuStageRules.SkyAt(y / (float)(h - 1), out float r, out float g, out float b);
            px[y] = new Color(r, g, b, 1f);
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, 1, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    private static Sprite MakeCloud()
    {
        const int w = 48, h = 14;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "MenuCloud" };
        var px = new Color32[w * h];
        // three overlapping discs: a flat-bottomed puffy cloud
        float[] cx = { 14f, 24f, 34f }, cy = { 5f, 7f, 5f }, cr = { 6f, 7f, 5.5f };
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool inside = false;
                for (int k = 0; k < 3 && !inside; k++)
                {
                    float dx = x + 0.5f - cx[k], dy = y + 0.5f - cy[k];
                    inside = dx * dx + dy * dy <= cr[k] * cr[k];
                }
                if (y < 2 && x > 6 && x < 41) inside = true;   // flat base
                px[y * w + x] = inside ? (y < 3 ? new Color(0.86f, 0.92f, 0.97f, 0.95f) : new Color(1f, 1f, 1f, 0.95f)) : new Color(0f, 0f, 0f, 0f);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    private static Sprite MakeHills(int layer, Color body, Color rim)
    {
        const int w = 128, h = 40;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "MenuHills" + layer };
        var px = new Color32[w * h];
        for (int x = 0; x < w; x++)
        {
            int top = Mathf.RoundToInt(MenuStageRules.HillHeight01(layer, x / (float)(w - 1)) * (h - 1));
            for (int y = 0; y < h; y++)
            {
                Color c = y > top ? new Color(0f, 0f, 0f, 0f) : (y >= top - 1 ? rim : body);
                px[y * w + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    private static Image MakeImage(string name, RectTransform parent, Sprite sprite, Color color, float anchorMinY, float anchorMaxY)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite; img.color = color; img.raycastTarget = false;
        Stretch(img.rectTransform, anchorMinY, anchorMaxY);
        return img;
    }

    private static void Stretch(RectTransform rt, float minY, float maxY)
    {
        rt.anchorMin = new Vector2(0f, minY); rt.anchorMax = new Vector2(1f, maxY);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
