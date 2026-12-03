using ProjectFrontier;
using ProjectFrontier.Net;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Applies the UI kit look (#197 step 5) to the scene-built top-right HUD cluster: the Day/Time/Gold info box,
/// the PAUSE button beside it and the potion buff badge below. Runs once in Awake, so it adds no per-frame work.
/// Child names are the ones <c>FrontierSceneBuilder</c> creates under <c>GameplayHUD/TopSafeArea</c>.
/// </summary>
public sealed class HudTopRightStyler : MonoBehaviour
{
    private void Awake()
    {
        UiKit.Prewarm();

        Transform info = transform.Find("HudInfoBox");
        if (info != null)
        {
            var img = info.GetComponent<Image>();
            if (img != null) { UiKit.StylePanel(img, dark: true); img.raycastTarget = false; }
            foreach (TextMeshProUGUI t in info.GetComponentsInChildren<TextMeshProUGUI>(true))
                UiKit.ApplyFont(t);
        }

        Transform pause = transform.Find("HudPauseButton");
        if (pause != null)
        {
            var btn = pause.GetComponent<Button>();
            if (btn != null) UiKit.StyleButton(btn, UiButtonStyle.Secondary, enforceTouchHeight: false);
            var rt = pause as RectTransform;
            if (rt != null) rt.sizeDelta = new Vector2(HudLayoutRules.PauseWidth, HudLayoutRules.PauseHeight);
        }

        Transform buff = transform.Find("HudBuffBadge");
        if (buff != null)
        {
            var img = buff.GetComponent<Image>();
            if (img != null) { UiKit.StylePanel(img, dark: true); img.raycastTarget = false; }
            foreach (TextMeshProUGUI t in buff.GetComponentsInChildren<TextMeshProUGUI>(true))
                UiKit.ApplyFont(t);
        }
    }
}
