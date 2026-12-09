using UnityEngine;

//-- on the spider's Legs object so the attack hitboxes keep working
public sealed class SpiderLegVisibility : MonoBehaviour
{
    private Renderer[] legRenderers;

    private void Awake() => legRenderers = GetComponentsInChildren<Renderer>(true);

    private void OnEnable()
    {
        AccessibilitySettings.ArachnophobiaChanged += SetHidden;
        SetHidden(AccessibilitySettings.Arachnophobia);
    }

    private void OnDisable() => AccessibilitySettings.ArachnophobiaChanged -= SetHidden;

    private void SetHidden(bool hidden)
    {
        foreach (Renderer leg in legRenderers)
            leg.forceRenderingOff = hidden;
    }
}
