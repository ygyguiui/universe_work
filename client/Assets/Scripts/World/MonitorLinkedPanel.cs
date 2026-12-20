using UnityEngine;

namespace Starforge
{
    /// <summary>Links the portrait telemetry panel to the same power state as the main monitor.</summary>
    public class MonitorLinkedPanel : MonoBehaviour
    {
        public Renderer screenRenderer;
        public Material offMaterial;
        public Material onMaterial;
        public GameObject overlay;
        public Light glow;
        public float glowIntensity = 1.2f;

        public void SetPowered(bool on)
        {
            if (screenRenderer != null) screenRenderer.sharedMaterial = on ? onMaterial : offMaterial;
            if (overlay != null) overlay.SetActive(on);
            if (glow != null) glow.intensity = on ? glowIntensity : 0f;
        }
    }
}
