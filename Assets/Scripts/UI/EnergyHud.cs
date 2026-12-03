using ProjectFrontier.Farm;
using UnityEngine;

/// <summary>
/// Compatibility shim for EnergyHud (#69). As of #197 step 5, the Energy bar lives inside the unified
/// 1280x720 top-left <see cref="StatusHud"/> card so HP and Energy never stack or overlap across mixed scalers.
/// </summary>
public sealed class EnergyHud : MonoBehaviour
{
    public static EnergyHud Create(Transform parent, EnergyState energy)
    {
        if (StatusHud.Instance != null)
        {
            StatusHud.Instance.BindEnergy(energy);
        }
        else
        {
            StatusHud.Create(parent, energy);
        }
        var go = new GameObject("EnergyHud");
        go.transform.SetParent(parent, false);
        return go.AddComponent<EnergyHud>();
    }
}
