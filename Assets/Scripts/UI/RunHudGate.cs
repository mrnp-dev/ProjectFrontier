using ProjectFrontier;
using ProjectFrontier.Net;
using UnityEngine;

/// <summary>Hides the farm HUD container unless a run is active or paused (#196). Writes only on change; no allocation.</summary>
public sealed class RunHudGate : MonoBehaviour
{
    private bool _shown = true;

    private void LateUpdate()
    {
        var loop = FrontierGameLoop.Instance;
        bool show = loop != null && MenuPages.GameplayHudVisible(loop.State == RunState.Running, loop.State == RunState.Paused);
        if (show == _shown) return;
        _shown = show;
        for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(show);
    }
}
