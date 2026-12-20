using UnityEngine;

namespace Starforge
{
    /// <summary>Drives the main desktop monitor through a real power-on sequence: black → UEFI POST → boot logo → welcome → usable desktop.</summary>
    public class ScreenDisplay : MonoBehaviour
    {
        public Renderer screenRenderer;
        public Material offMaterial;
        [Tooltip("Legacy final desktop material; also used by older baked scenes.")]
        public Material onMaterial;
        public GameObject[] onOnlyOverlays;
        public Light screenGlow;
        public bool isOn;
        public float glowIntensity = 1.8f;

        [Header("Power-On Display Sequence (editable material / overlay assets)")]
        public Material postMaterial;
        public Material logoMaterial;
        public Material welcomeMaterial;
        public Material desktopMaterial;
        public GameObject[] postOverlays;
        public GameObject[] logoOverlays;
        public GameObject[] welcomeOverlays;
        public GameObject[] desktopOverlays;

        [SerializeField] private float postSeconds = 0.60f;
        [SerializeField] private float logoSeconds = 1.10f;
        [SerializeField] private float welcomeSeconds = 0.72f;
        private float powerOnAt = -100f;
        private int shownStage = -2;

        public int CurrentBootStage { get { return shownStage; } }
        public float SecondsSincePowerOn { get { return isOn ? Time.time - powerOnAt : 0f; } }

        public void SetPowered(bool on)
        {
            isOn = on;
            if (!on)
            {
                shownStage = -1;
                powerOnAt = -100f;
                if (screenRenderer != null) screenRenderer.sharedMaterial = offMaterial;
                ShowGroups(-1);
                if (onOnlyOverlays != null) foreach (var o in onOnlyOverlays) if (o != null) o.SetActive(false);
                if (screenGlow != null) screenGlow.intensity = 0.05f;
                return;
            }
            powerOnAt = Time.time;
            shownStage = -1;
            ApplyStage(0);
        }

        private void Update()
        {
            if (!isOn) return;
            float t = Time.time - powerOnAt;
            int stage;
            if (t < postSeconds) stage = 0;
            else if (t < postSeconds + logoSeconds) stage = 1;
            else if (t < postSeconds + logoSeconds + welcomeSeconds) stage = 2;
            else stage = 3;
            if (stage != shownStage) ApplyStage(stage);
        }

        private void ApplyStage(int stage)
        {
            shownStage = stage;
            Material next = null;
            switch (stage)
            {
                case 0: next = postMaterial ? postMaterial : onMaterial; break;
                case 1: next = logoMaterial ? logoMaterial : onMaterial; break;
                case 2: next = welcomeMaterial ? welcomeMaterial : onMaterial; break;
                default: next = desktopMaterial ? desktopMaterial : onMaterial; break;
            }
            if (screenRenderer != null && next != null) screenRenderer.sharedMaterial = next;
            ShowGroups(stage);
            if (screenGlow != null)
            {
                float[] glows = { 0.75f, 1.05f, 1.35f, glowIntensity };
                screenGlow.intensity = glows[Mathf.Clamp(stage, 0, 3)];
            }
            // Compatibility scenes without stage overlays: keep legacy onOnlyOverlays lit for every on stage.
            if (postOverlays == null && logoOverlays == null && welcomeOverlays == null && desktopOverlays == null && onOnlyOverlays != null && stage >= 0)
                foreach (var o in onOnlyOverlays) if (o != null) o.SetActive(true);
        }

        private void ShowGroups(int stage)
        {
            SetGroup(postOverlays, stage == 0);
            SetGroup(logoOverlays, stage == 1);
            SetGroup(welcomeOverlays, stage == 2);
            SetGroup(desktopOverlays, stage == 3);
        }

        private static void SetGroup(GameObject[] group, bool active)
        {
            if (group == null) return;
            foreach (var o in group) if (o != null) o.SetActive(active);
        }
    }
}
