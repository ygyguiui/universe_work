using System.Collections.Generic;
using UnityEngine;

namespace Starforge
{
    /// <summary>Builds the hero mid-tower and swaps the seven real hardware models as parts are installed.</summary>
    public class CaseController : MonoBehaviour
    {
        public const float Width = 0.48f;
        public const float Height = 0.86f;
        public const float Depth = 0.82f;
        /// <summary>Uniform shrink of the whole installed-hardware cluster so it sits inside the glass with clearance.</summary>
        public const float HardwareFrameScale = 0.70f;
        /// <summary>
        /// Local transform of the glass-facing hardware frame relative to the case root. Pushed 0.09 frame units toward
        /// the glass (+Z) so the A70 shell's own cable-cover column / display housing sink behind the installed board face.
        /// </summary>
        public static readonly Vector3 HardwareFrameLocalPosition = new Vector3(0.02f - 0.09f * HardwareFrameScale, 0.07f, 0.17f);
        public static readonly Vector3 HardwareFrameLocalEuler = new Vector3(0f, -90f, 0f);
        /// <summary>
        /// Whole-rig scale chosen by fitting the hardware: at this scale the installed parts land on their real-world
        /// dimensions (ATX board ~32 cm wide, RTX 4090 ~28 cm long, PSU ~15 cm) and the tower reads as a full-size
        /// mid-tower (~67 cm tall) on the studio desk.
        /// </summary>
        public const float WorldScale = 0.78f;

        // ── Real board seat planes (frame-local z) ───────────────────────────────────────────────────────
        // Measured on the imported Motherboard_Z790_PRO at its installed pose: the PCB face is at z = -0.079,
        // the painted LGA frame lip at -0.0695 (pin bed -0.081), the DIMM / PCIe slot ridges at -0.072, the
        // socket keep-out plate and the four mounting holes at -0.084 and the 8-pin EPS header shroud at -0.046.
        // Every board-mounted part used to be anchored to z = +0.0066, which is actually the tip of the board's
        // own rear I/O stack, so the CPU, latches, brackets and headers all hovered ~85 mm in front of the
        // visible board face. Each group below now drops by the delta that lands its underside on its real
        // board feature (no part is moved sideways; only the depth axis changes).
        private const float BoardFaceSeat = -0.0795f;   // underside plane for plate-like parts: GPU PCB, RAM, M.2, latches, 24-pin
        private const float BoardRecessZ = -0.0840f;    // socket keep-out plate right of the LGA frame + four mounting holes
        private const float CpuDz = -0.07709f;   // CPU underside 0.00659 -> -0.0705 (sits just inside the LGA frame lip)
        private const float GpuDz = -0.08600f;   // GPU PCB underside 0.0065 -> -0.0795 (edge connector inserted into the PCIe slot ridge)
        private const float RamDz = -0.08609f;   // RAM gold fingers 0.00659 -> -0.0795 (inserted into the DIMM slot ridge)
        private const float M2Dz = -0.08586f;    // M.2 underside 0.00636 -> -0.0795 (on the PCB face)

        /// <summary>Names shared with the editor mesh builder so the baking pipeline can wire the real side panel up.</summary>
        public const string SidePanelHingeName = "Side Panel Hinge";
        public const string SidePanelFocusName = "Side Panel Focus";
        public const string SidePanelGlassName = "Side Panel Glass";

        [SerializeField] private Transform partsFrame;
        [SerializeField] private Transform buttonAnchor;
        [SerializeField] private HardwareDynamic shellDyn;
        [SerializeField] private GameObject[] partRoots = new GameObject[7];
        [SerializeField] private HardwareDynamic[] partDyn = new HardwareDynamic[7];
        [SerializeField] private int[] renderedTier = new int[7];
        [SerializeField] private float[] installStart = new float[7];
        [SerializeField] private Vector3[] targetScales = new Vector3[7];
        [SerializeField] private bool[] activeLast = new bool[7];
        [SerializeField] private GameObject ramSecondStick;
        [SerializeField] private HardwareDynamic ramSecondDyn;
        [SerializeField] private Material powerLensMat;
        [SerializeField] private Material powerRingMat;
        [SerializeField] private Light internalLight;
        [SerializeField] private float powerVisual;
        [SerializeField] private GameObject[] bayMarkers = new GameObject[7];
        [SerializeField] private Material[] bayMarkerMats = new Material[7];
        [SerializeField] private bool assemblyVisualsActive;
        [SerializeField] private int assemblyHeldCategory = -1;
        [SerializeField] private int assemblyHoveredCategory = -1;
        [SerializeField] private bool assemblyHoverCorrect;
        [SerializeField] private int flashCategory = -1;
        [SerializeField] private float flashUntil;
        [SerializeField] private Color flashColor = UITheme.Danger;
        [SerializeField] private GameObject cableAtxPrompt;
        [SerializeField] private GameObject cableEpsPrompt;
        [SerializeField] private GameObject cableAtxDone;
        [SerializeField] private GameObject cableEpsDone;
        [SerializeField] private Transform sidePanelHinge;
        [SerializeField] private Transform sidePanelRoot;
        [SerializeField] private Interactable sidePanelInteractable;
        [SerializeField] private Vector3 sidePanelLocalPos;
        [SerializeField] private bool sidePanelHeld;

        /// <summary>Procedural hands-on anchor (load lever, DIMM latch, tool-less clip, mounting screw, press point).</summary>
        [System.Serializable]
        public class ActionAnchor
        {
            public string key;
            public PartCategory category;
            public int kind;                 // 0 = pose (lever / latch), 1 = screw, 2 = press point
            public Transform mover;
            public Transform focus;
            public Interactable target;
            public GameObject ring;
            public Quaternion restRot = Quaternion.identity;
            public Quaternion activeRot = Quaternion.identity;
            public Vector3 restPos;
            public Vector3 activePos;
            public Renderer[] screwRenderers;
            public Material screwBaseMat;
            public string title;
        }

        [SerializeField] private ActionAnchor[] actionAnchors = new ActionAnchor[0];
        [SerializeField] private Material actionRingMat;
        [SerializeField] private Color actionRingColor = new Color(0.20f, 0.92f, 1f);
        [SerializeField] private Material screwDoneMat;
        [SerializeField] private GameObject cableAtxModel;
        [SerializeField] private GameObject cableEpsModel;
        // Static socket frame under the CPU lever; hidden until the motherboard is in the bay like the other fixings.
        [System.NonSerialized] private GameObject cpuSocketBracket;
        [SerializeField] private Transform cableAtxPlug;
        [SerializeField] private Transform cableEpsPlug;

        private float[] anchorAnim;
        private readonly Dictionary<string, ActionAnchor> anchorByKey = new Dictionary<string, ActionAnchor>();
        private int pendingSeatCategory = -1;
        private int pendingSeatRamStick;
        private float cableAtxInsert = 0f;
        private float cableEpsInsert = 0f;
        private float cableAtxAnimFrom = 0f;
        private float cableEpsAnimFrom = 0f;
        private float cableAtxAnimStart = -100f;
        private float cableEpsAnimStart = -100f;
        private bool cableAtxWasConnected;
        private bool cableEpsWasConnected;
        private const float CablePullOut = 0.040f;

        public Vector3 PowerButtonWorld { get { return buttonAnchor != null ? buttonAnchor.position : transform.position; } }
        public Vector3 InteriorWorld { get { return partsFrame != null ? partsFrame.TransformPoint(new Vector3(0.01f, 0.02f, 0.14f)) : transform.position; } }
        public Transform CaseTransform { get { return transform; } }
        /// <summary>True once a downloaded chassis with a removable glass side panel has been attached.</summary>
        public bool HasSidePanel { get { return sidePanelHinge != null && sidePanelRoot != null; } }
        public bool IsSidePanelOff { get { return HasSidePanel && sidePanelHeld; } }
        public Transform SidePanelRoot { get { return sidePanelRoot; } }
        /// <summary>Where the cover has to be lined up when it is put back on the chassis.</summary>
        public Vector3 SidePanelAttachWorld { get { return sidePanelHinge != null ? sidePanelHinge.position : transform.position; } }
        /// <summary>The sealed glass panel blocks the bays until the player lifts it off.</summary>
        public bool IsSidePanelBlocking { get { return HasSidePanel && !sidePanelHeld; } }

        public static CaseController Build(Transform parent, Vector3 localPos, Vector3 localEuler)
        {
            var go = new GameObject("AURORA-X // Host Rig");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = Vector3.one * WorldScale;
            var controller = go.AddComponent<CaseController>();
            controller.Construct();
            return controller;
        }

        private void Construct()
        {
            var root = transform;
            for (int i = 0; i < 7; i++) { renderedTier[i] = -1; installStart[i] = -100f; }
            shellDyn = gameObject.AddComponent<HardwareDynamic>();
            shellDyn.pulseEmissive = true;

            Material frameMat = Kit.Solid("case_frame", new Color(0.075f, 0.10f, 0.14f), 0.82f, 0.62f);
            Material panelMat = Kit.Solid("case_panel", new Color(0.040f, 0.055f, 0.082f), 0.68f, 0.56f);
            Material trimMat = Kit.Solid("case_trim", new Color(0.24f, 0.31f, 0.40f), 0.90f, 0.76f);
            Material trayMat = Kit.Solid("case_tray", new Color(0.060f, 0.085f, 0.12f), 0.72f, 0.50f);
            Material rubberMat = Kit.Solid("case_rubber", new Color(0.015f, 0.020f, 0.028f), 0.05f, 0.25f);
            Material glassMat = Kit.Solid("case_glass", new Color(0.035f, 0.075f, 0.115f), 0.16f, 0.96f, UITheme.Cyan, 0.018f, 0.030f);
            Material armorMat = Kit.Solid("case_forged_armor", new Color(0.085f, 0.11f, 0.15f), 0.90f, 0.66f);
            Material brushedMat = Kit.Solid("case_brushed_trim", new Color(0.30f, 0.37f, 0.45f), 0.94f, 0.72f);
            Material meshMat = Kit.Solid("case_mesh_dark", new Color(0.055f, 0.072f, 0.098f), 0.72f, 0.50f);

            // Feet and chassis shell.
            Kit.Box(root, "Foot FL", new Vector3(-0.17f, -0.4525f, -0.30f), new Vector3(0.075f, 0.045f, 0.11f), rubberMat);
            Kit.Box(root, "Foot FR", new Vector3(0.17f, -0.4525f, -0.30f), new Vector3(0.075f, 0.045f, 0.11f), rubberMat);
            Kit.Box(root, "Foot BL", new Vector3(-0.17f, -0.4525f, 0.30f), new Vector3(0.075f, 0.045f, 0.11f), rubberMat);
            Kit.Box(root, "Foot BR", new Vector3(0.17f, -0.4525f, 0.30f), new Vector3(0.075f, 0.045f, 0.11f), rubberMat);
            Kit.Box(root, "Bottom Plate", new Vector3(0f, -0.425f, 0f), new Vector3(Width, 0.032f, Depth), frameMat);
            Kit.Box(root, "Top Plate", new Vector3(0f, 0.426f, 0f), new Vector3(Width, 0.036f, Depth), frameMat);
            Kit.Box(root, "Right Solid Panel", new Vector3(0.236f, 0f, 0f), new Vector3(0.022f, Height - 0.035f, Depth - 0.035f), panelMat);
            Kit.Box(root, "Back Panel", new Vector3(0f, 0f, 0.402f), new Vector3(Width - 0.048f, Height - 0.06f, 0.026f), panelMat);
            Kit.Box(root, "Motherboard Tray", new Vector3(0.194f, 0.045f, 0.015f), new Vector3(0.022f, 0.62f, 0.61f), trayMat);
            Kit.Box(root, "Bottom Basement", new Vector3(0f, -0.401f, 0.015f), new Vector3(Width - 0.055f, 0.035f, Depth - 0.085f), panelMat);

            // Back corner rails framing the glass side.
            Kit.Box(root, "Glass Rail Top", new Vector3(-0.229f, 0.407f, 0f), new Vector3(0.032f, 0.032f, Depth), frameMat);
            Kit.Box(root, "Glass Rail Bottom", new Vector3(-0.229f, -0.407f, 0f), new Vector3(0.032f, 0.032f, Depth), frameMat);
            Kit.Box(root, "Glass Rail Front", new Vector3(-0.229f, 0f, -0.404f), new Vector3(0.034f, Height - 0.03f, 0.038f), frameMat);
            Kit.Box(root, "Glass Rail Rear", new Vector3(-0.229f, 0f, 0.404f), new Vector3(0.034f, Height - 0.03f, 0.038f), frameMat);
            var glass = Kit.Box(root, "Tinted Tempered Glass", new Vector3(-0.238f, 0f, 0.005f), new Vector3(0.008f, Height - 0.085f, Depth - 0.085f), glassMat, null, false);
            glass.GetComponent<MeshRenderer>().receiveShadows = false;
            // Glass mounting thumbscrews and a tiny corner highlight.
            for (int i = 0; i < 4; i++)
            {
                float y = i < 2 ? 0.373f : -0.373f;
                float z = i % 2 == 0 ? -0.365f : 0.365f;
                HardwareModels.Coin(root, "Glass Thumbscrew", new Vector3(-0.253f, y, z), 0.024f, 0.012f, trimMat);
            }

            // Front fascia: top control bezel, chassis rails, and a geometric vent grille.
            Kit.Box(root, "Front Top Bezel", new Vector3(0f, 0.367f, -0.407f), new Vector3(Width, 0.112f, 0.036f), panelMat);
            Kit.Box(root, "Front Bottom Bezel", new Vector3(0f, -0.401f, -0.407f), new Vector3(Width, 0.048f, 0.036f), panelMat);
            Kit.Box(root, "Front Left Rail", new Vector3(-0.212f, -0.018f, -0.401f), new Vector3(0.036f, 0.70f, 0.036f), frameMat);
            Kit.Box(root, "Front Right Rail", new Vector3(0.212f, -0.018f, -0.401f), new Vector3(0.036f, 0.70f, 0.036f), frameMat);
            Kit.Box(root, "Front Vent Backing", new Vector3(0f, -0.018f, -0.384f), new Vector3(0.385f, 0.70f, 0.01f), Kit.Solid("case_vent_back", new Color(0.012f, 0.018f, 0.028f, 1f), 0.1f, 0.3f), null, false);
            for (int i = 0; i < 10; i++)
            {
                float y = -0.326f + i * 0.066f;
                Kit.Box(root, "Vent Fin " + (i + 1), new Vector3(0f, y, -0.405f), new Vector3(0.402f, 0.014f, 0.028f), trimMat, new Vector3(18f, 0f, 0f), false);
            }
            // Layered exterior armour, intake mesh matrix and machined corner brackets make the AURORA-X read as a real mid-tower.
            for (int i = 0; i < 9; i++)
            {
                float x = -0.172f + i * 0.043f;
                Kit.Box(root, "Diamond Intake Mesh " + i, new Vector3(x, -0.018f, -0.420f), new Vector3(0.012f, 0.683f, 0.012f), meshMat, new Vector3(0f, 0f, i % 2 == 0 ? 8f : -8f), false);
            }
            Kit.Box(root, "Intake Top Rail", new Vector3(0f, 0.332f, -0.409f), new Vector3(Width - 0.018f, 0.026f, 0.028f), brushedMat);
            Kit.Box(root, "Intake Bottom Rail", new Vector3(0f, -0.373f, -0.409f), new Vector3(Width - 0.018f, 0.028f, 0.028f), armorMat);
            for (int s = -1; s <= 1; s += 2)
            {
                Kit.Box(root, "Front Armor Shoulder", new Vector3(s * 0.188f, 0.337f, -0.426f), new Vector3(0.058f, 0.058f, 0.014f), armorMat, new Vector3(0f, 0f, s * 45f), false);
                Kit.Box(root, "Side Armor Rail", new Vector3(s * 0.223f, -0.015f, -0.343f), new Vector3(0.027f, 0.72f, 0.078f), armorMat);
                Kit.Box(root, "Side Rail Bevel", new Vector3(s * 0.239f, 0.015f, -0.367f), new Vector3(0.008f, 0.60f, 0.012f), brushedMat, null, false);
                Kit.Box(root, "Top Roof Shoulder", new Vector3(s * 0.192f, 0.442f, -0.02f), new Vector3(0.060f, 0.030f, Depth - 0.12f), armorMat);
            }
            Kit.Box(root, "Front Badge Plate", new Vector3(0f, -0.392f, -0.430f), new Vector3(0.178f, 0.026f, 0.012f), armorMat);
            Kit.WorldText(root, "Front Badge Etch", "AURORA-X   //   ORBITAL EDITION", new Vector3(0f, -0.392f, -0.4368f), 0.016f, new Color(0.67f, 0.84f, 0.92f), TextAnchor.MiddleCenter, true, true, false, 0f);
            Kit.Box(root, "Roof Deck Panel", new Vector3(0f, 0.447f, 0.03f), new Vector3(0.315f, 0.010f, 0.57f), meshMat, null, false);
            for (int i = 0; i < 2; i++)
                HardwareModels.BuildFan(root, new Vector3(-0.030f, 0.457f, -0.13f + i * 0.285f), 0.100f, i == 0 ? UITheme.Cyan : UITheme.Violet, shellDyn, i == 0 ? 610f : -610f, null, new Vector3(90f, 0f, 0f));
            Kit.Box(root, "Roof Front Trim", new Vector3(0f, 0.447f, -0.268f), new Vector3(0.345f, 0.018f, 0.026f), brushedMat);
            Kit.Box(root, "Roof Rear Trim", new Vector3(0f, 0.447f, 0.315f), new Vector3(0.345f, 0.018f, 0.026f), brushedMat);
            // Rear 120 mm exhaust fan and ventilated expansion-slot brackets.
            HardwareModels.BuildFan(root, new Vector3(0.015f, 0.205f, 0.414f), 0.102f, UITheme.Violet, shellDyn, 640f, null, Vector3.zero);
            for (int i = 0; i < 6; i++)
                Kit.Box(root, "Rear PCIe Bracket " + i, new Vector3(0.035f, -0.135f - i * 0.038f, 0.421f), new Vector3(0.305f, 0.021f, 0.012f), i == 0 ? brushedMat : armorMat, null, false);
            Kit.Torus(root, "Rear Exhaust Guard", new Vector3(0.015f, 0.205f, 0.435f), 0.079f, 0.0035f, meshMat, null, 28, 5);
            // Interior tray grommets and a rubber GPU anti-sag support stand out through the tempered glass.
            Kit.Torus(root, "Cable Grommet A", new Vector3(0.162f, -0.085f, 0.245f), 0.049f, 0.012f, rubberMat, new Vector3(0f, 90f, 0f), 24, 6);
            Kit.Torus(root, "Cable Grommet B", new Vector3(0.162f, -0.085f, -0.260f), 0.049f, 0.012f, rubberMat, new Vector3(0f, 90f, 0f), 24, 6);
            Kit.Box(root, "GPU Sag Support Bracket", new Vector3(0.045f, -0.274f, 0.145f), new Vector3(0.075f, 0.135f, 0.038f), armorMat);
            Kit.Box(root, "GPU Sag Support Pad", new Vector3(0.045f, -0.202f, 0.145f), new Vector3(0.092f, 0.020f, 0.060f), rubberMat, null, false);
            // Vent openings across the power-supply shroud.
            for (int i = 0; i < 5; i++)
                Kit.Box(root, "PSU Shroud Vent " + i, new Vector3(-0.055f, -0.287f, -0.170f + i * 0.075f), new Vector3(0.130f, 0.010f, 0.030f), rubberMat, null, false);
            // Subtle bevel strips across top.
            Kit.Box(root, "Top Trim Inlay", new Vector3(-0.20f, 0.445f, 0f), new Vector3(0.025f, 0.007f, Depth - 0.08f), trimMat);
            Kit.Box(root, "Top I/O Strip", new Vector3(-0.06f, 0.448f, -0.24f), new Vector3(0.23f, 0.012f, 0.105f), rubberMat);
            Kit.Box(root, "Top USB A", new Vector3(-0.11f, 0.456f, -0.24f), new Vector3(0.042f, 0.007f, 0.064f), trimMat);
            Kit.Box(root, "Top USB C", new Vector3(-0.045f, 0.456f, -0.24f), new Vector3(0.027f, 0.007f, 0.035f), trimMat);
            Kit.Box(root, "Top Audio Jack", new Vector3(0.025f, 0.456f, -0.24f), new Vector3(0.028f, 0.007f, 0.028f), Kit.Solid("case_jack", new Color(0.08f, 0.78f, 0.48f), 0.5f, 0.50f));

            // Real, focusable power key: a glowing lens + halo ring mounted on the front bezel.
            buttonAnchor = Kit.Node("POWER BUTTON // Focus Anchor", root, new Vector3(0.145f, 0.368f, -0.429f), new Vector3(0f, 180f, 0f));
            powerLensMat = Kit.NewSolid("runtime_power_lens", new Color(0.12f, 0.025f, 0.035f), 0.42f, 0.82f, new Color(1f, 0.22f, 0.32f), 1.6f);
            powerRingMat = Kit.NewSolid("runtime_power_ring", new Color(0.12f, 0.08f, 0.09f), 0.6f, 0.75f, new Color(1f, 0.22f, 0.32f), 1.2f);
            Kit.Torus(buttonAnchor, "Power Ring Housing", new Vector3(0f, 0f, 0.004f), 0.038f, 0.009f, trimMat, null, 28, 8);
            Kit.Torus(buttonAnchor, "Power Halo", new Vector3(0f, 0f, 0.018f), 0.032f, 0.0055f, powerRingMat, null, 28, 6);
            HardwareModels.Coin(buttonAnchor, "Power Lens", new Vector3(0f, 0f, 0.018f), 0.050f, 0.020f, powerLensMat);
            HardwareModels.Coin(buttonAnchor, "Power Symbol Stem", new Vector3(0f, 0.005f, 0.030f), 0.007f, 0.004f, Kit.Solid("power_symbol", new Color(0.72f, 0.85f, 0.93f), 0.6f, 0.7f, UITheme.Text, 0.35f));
            Kit.Arc(buttonAnchor, "Power Symbol Arc", new Vector3(0f, 0f, 0.031f), 0.012f, 0.0023f, -52f, 232f, Kit.Solid("power_symbol", new Color(0.72f, 0.85f, 0.93f), 0.6f, 0.7f, UITheme.Text, 0.35f), null, 18, 5);

            // Branding + micro typography on the front face. Root front is local -Z, so yaw=0 faces a customer.
            Kit.WorldText(root, "Front Wordmark", "STARFORGE", new Vector3(-0.187f, 0.378f, -0.4262f), 0.036f, new Color(0.84f, 0.92f, 1f), TextAnchor.MiddleLeft, true, false, true, 0f);
            Kit.WorldText(root, "Front Submark", "AURORA-X  //  SF-07", new Vector3(-0.187f, 0.344f, -0.4262f), 0.017f, UITheme.Cyan, TextAnchor.MiddleLeft, true, true, false, 0f);
            Kit.WorldText(root, "Power Label", "PWR", new Vector3(0.145f, 0.319f, -0.4262f), 0.017f, UITheme.Dim, TextAnchor.MiddleCenter, true, true, false, 0f);

            // Front intake fans live in the shell and illuminate on boot.
            Color[] fanColors = { UITheme.Cyan, UITheme.Pink, UITheme.Violet };
            for (int i = 0; i < 3; i++)
            {
                HardwareModels.BuildFan(root, new Vector3(0f, -0.238f + i * 0.247f, -0.355f), 0.106f, fanColors[i], shellDyn, (i % 2 == 0 ? 1f : -1f) * 780f, null, new Vector3(0f, 180f, 0f));
            }
            var shellCyan = shellDyn.AddEmissive("Chassis Edge Cyan", UITheme.Cyan, 2.5f);
            var shellPink = shellDyn.AddEmissive("Chassis Edge Pink", UITheme.Pink, 2.1f);
            Kit.Box(root, "Interior Top Light Bar", new Vector3(-0.204f, 0.399f, -0.015f), new Vector3(0.014f, 0.018f, 0.62f), shellCyan, null, false);
            Kit.Box(root, "Interior Front Accent", new Vector3(-0.22f, 0.085f, -0.366f), new Vector3(0.018f, 0.55f, 0.014f), shellCyan, null, false);
            Kit.Box(root, "Interior Lower Light Bar", new Vector3(-0.085f, -0.405f, -0.02f), new Vector3(0.20f, 0.010f, 0.055f), shellPink, null, false);
            Kit.Box(root, "Front Bezel Light", new Vector3(0f, 0.302f, -0.428f), new Vector3(0.32f, 0.011f, 0.012f), shellPink, null, false);

            // Empty PSU basement bay: the power supply itself is a purchasable part that seats here later.
            Kit.Box(root, "PSU Bay Floor", new Vector3(0.047f, -0.401f, 0.075f), new Vector3(0.30f, 0.010f, 0.44f), meshMat, null, false);
            Kit.Box(root, "PSU Bay Rear Panel", new Vector3(0.198f, -0.342f, 0.075f), new Vector3(0.014f, 0.134f, 0.44f), panelMat);
            Kit.Box(root, "PSU Bay Cable Grommet", new Vector3(0.035f, -0.269f, 0.288f), new Vector3(0.10f, 0.014f, 0.055f), rubberMat, null, false);

            // Everything inside the glass-facing assembly frame uses local XY = the board plane, +Z toward the glass.
            // The board is pushed toward the glass so the tray side behind it stays free for cable routing.
            // The frame sits toward the rear wall (+X = rear, +Y = up) so the board's rear I/O lines up with the back
            // panel like a real tower and the floor below the board is deep enough for the power-supply basement.
            partsFrame = Kit.Node("Mounted Hardware Frame", root, HardwareFrameLocalPosition, HardwareFrameLocalEuler);
            // The imported hardware is authored at the procedural prototype's size, which is noticeably larger than this
            // chassis. Squash the whole cluster uniformly so the board/GPU/cooler sit inside the glass with real clearance.
            partsFrame.localScale = Vector3.one * HardwareFrameScale;
            // The real A70 shell already models its own eight standoff pads on the tray (flat, flush with the tray
            // surface at z = -0.097), so no procedural standoff posts are added on top of them.
            // Empty PSU bay lettering etched on the basement wall in the same glass-facing frame.
            Kit.WorldText(partsFrame, "PSU Bay Etch", "PSU BAY  //  ATX 3.0", new Vector3(0.073f, -0.575f, 0.300f), 0.026f, new Color(0.30f, 0.42f, 0.52f), TextAnchor.MiddleCenter, true, true, false);
            Kit.WorldText(partsFrame, "Tray Etching", "LGA 1700  //  PCIe 5.0 READY", new Vector3(0.0f, 0.372f, -0.015f), 0.026f, new Color(0.24f, 0.39f, 0.50f), TextAnchor.MiddleCenter, true, true, false);
            BuildBayMarkers();
            BuildPowerCableTargets();
            BuildSubActionHardware();

            // Physical power-key hit target for mouse picking inside the workshop (UI button also remains available).
            var powerHit = Kit.Node("Power Button Hit Area", buttonAnchor, new Vector3(0f, 0f, 0.028f));
            var powerHitCollider = powerHit.gameObject.AddComponent<BoxCollider>();
            powerHitCollider.size = new Vector3(0.11f, 0.11f, 0.085f);
            powerHit.gameObject.AddComponent<PowerButtonHit>();

            // Point lights are used sparingly: one soft fill for assembling while off, one reactive glow once booted.
            // Their root offsets follow the hardware frame shift (frame +X = root +Z, frame +Y = root +Y).
            var fill = Kit.PointLight(root, "Assembly Fill Light", new Vector3(-0.56f, 0.15f, -0.04f), new Color(0.78f, 0.86f, 1f), 1.55f, 4.0f);
            fill.transform.localPosition = new Vector3(-0.54f, 0.23f, -0.04f);
            internalLight = Kit.PointLight(root, "Reactive Interior Light", new Vector3(-0.28f, 0.12f, 0.19f), new Color(0.26f, 0.75f, 1f), 0f, 1.55f);
            // Soft neutral fill in the air gap between the glass and the board face, so the motherboard never reads as a
            // featureless black slab. It has to sit in FRONT of the installed parts (frame z > 0.22) or the cooler swallows it.
            // Widened range + slightly higher power so the far corners (rear column, cable cover) are no longer pitch black
            // under the VR two-light profile; the matte low-metallic parts stay well below clipping.
            Kit.PointLight(root, "Interior Fill Light", new Vector3(-0.25f, 0.29f, 0.31f), new Color(1f, 0.95f, 0.90f), 1.10f, 1.5f);

            shellDyn.SetImmediate(0f);
            powerVisual = 0f;
            ApplyPowerButton(0f);
        }

        /// <summary>
        /// Swaps the procedural shell for a downloaded real chassis at bake time. Interior mounting frame, power button
        /// anchor and cable prompts stay where they are, so installation gameplay is unaffected.
        /// </summary>
        public void ApplyExternalShell(GameObject shellPrefab)
        {
            if (shellPrefab == null) return;
            GameObject shell = Instantiate(shellPrefab, transform, false);
            shell.name = "External Case Shell";
            // Keep the prefab's own orientation/scale; only make sure it sits on the case origin.
            shell.transform.localPosition = Vector3.zero;
            foreach (Transform child in transform)
            {
                if (child == partsFrame || child == buttonAnchor || child == shell.transform) continue;
                if (child.GetComponent<Light>() != null) continue;
                child.gameObject.SetActive(false);
            }
            BindSidePanel(shell);

            // The real chassis front is bare perforated mesh with nothing behind it, so the interior reads as a hole
            // straight through to the room. Seat a dark backing plate just inside the mesh: the pattern stays, the void goes.
            var backing = new Material(Kit.StandardShader);
            backing.name = "Mesh Backing";
            backing.SetColor("_Color", new Color(0.068f, 0.075f, 0.088f));
            backing.SetFloat("_Metallic", 0.08f);
            backing.SetFloat("_Glossiness", 0.22f);
            Kit.Box(transform, "Front Mesh Backing", new Vector3(0f, 0.02f, -0.365f), new Vector3(0.42f, 0.76f, 0.010f), backing, null, false);
        }

        /// <summary>Name of the runtime-built motherboard tray so it is only ever created once.</summary>
        private const string ShellTrayName = "Chassis Tray Backplate";
        /// <summary>Frame-local Z of the tray surface the backplate presents to the glass: the board back sits at z = -0.0946.</summary>
        public const float TraySurfaceZ = -0.098f;

        /// <summary>
        /// The downloaded A70 shell is only an outer skin: it carries no motherboard tray, no standoff posts and no
        /// grommets, and its interior is a closed black cavity. Without this the installed motherboard hovered in empty
        /// space the moment the glass came off, so every part now sits on a tray built inside the hardware frame:
        /// backplate, stamped lip, the 3x3 brass standoff grid and two cable grommets. Built at runtime (like the
        /// hardware prefabs) so it also works against the already baked Main scene.
        /// </summary>
        public void BuildShellTray()
        {
            if (partsFrame == null) return;
            if (partsFrame.Find(ShellTrayName) != null) return;

            Material trayMat = Kit.NewSolid("runtime_shell_tray", new Color(0.042f, 0.050f, 0.064f), 0.58f, 0.45f);
            Material lipMat = Kit.NewSolid("runtime_shell_tray_lip", new Color(0.078f, 0.092f, 0.115f), 0.65f, 0.52f);
            Material brassMat = Kit.NewSolid("runtime_shell_standoff", new Color(0.33f, 0.22f, 0.065f), 0.72f, 0.50f);
            Material rubberMat = Kit.NewSolid("runtime_shell_grommet", new Color(0.022f, 0.026f, 0.034f), 0.05f, 0.32f);
            Material boreMat = Kit.NewSolid("runtime_shell_bore", new Color(0.010f, 0.012f, 0.016f), 0.05f, 0.30f);

            Transform tray = Kit.Node(ShellTrayName, partsFrame);

            // Backplate spans the whole side-window opening and meets the shell's inner top/bottom/front/rear walls
            // (measured shell AABB in frame coords: x -0.830..0.344, y -0.714..0.514), so the tray is bolted into
            // the chassis rather than hovering as a loose slab inside the cavity.
            const float xMin = -0.825f, xMax = 0.340f, yMin = -0.700f, yMax = 0.510f, plateThickness = 0.026f;
            float cx = (xMin + xMax) * 0.5f;
            float cy = (yMin + yMax) * 0.5f;
            Kit.Box(tray, "Tray Plate", new Vector3(cx, cy, TraySurfaceZ - plateThickness * 0.5f),
                new Vector3(xMax - xMin, yMax - yMin, plateThickness), trayMat);

            // Four stamped brackets tie the tray back to the chassis rear wall (frame z = -0.19), removing the
            // visible air gap between the motherboard assembly and the rear panel.
            float[] bx = { xMin + 0.045f, xMax - 0.045f };
            float[] by = { yMin + 0.045f, yMax - 0.045f };
            for (int i = 0; i < bx.Length; i++)
            {
                for (int j = 0; j < by.Length; j++)
                {
                    Kit.Box(tray, "Tray Chassis Bracket " + i + "-" + j,
                        new Vector3(bx[i], by[j], (TraySurfaceZ - 0.19f) * 0.5f),
                        new Vector3(0.055f, 0.055f, 0.110f), lipMat);
                }
            }

            // Raised lip so the plate reads as a stamped steel tray instead of a flat card.
            const float lipW = 0.030f, lipT = 0.016f;
            float lipZ = TraySurfaceZ + lipT * 0.5f - 0.006f;
            Kit.Box(tray, "Tray Lip Top", new Vector3(cx, yMax - lipW * 0.5f, lipZ), new Vector3(xMax - xMin, lipW, lipT), lipMat);
            Kit.Box(tray, "Tray Lip Bottom", new Vector3(cx, yMin + lipW * 0.5f, lipZ), new Vector3(xMax - xMin, lipW, lipT), lipMat);
            Kit.Box(tray, "Tray Lip Front", new Vector3(xMin + lipW * 0.5f, cy, lipZ), new Vector3(lipW, yMax - yMin, lipT), lipMat);
            Kit.Box(tray, "Tray Lip Rear", new Vector3(xMax - lipW * 0.5f, cy, lipZ), new Vector3(lipW, yMax - yMin, lipT), lipMat);

            // ATX standoff grid, same columns / rows the bay markers and mounting screws use.
            float[] cols = { 0.262f, 0.006f, -0.272f };
            float[] rows = { 0.320f, 0.008f, -0.305f };
            for (int c = 0; c < cols.Length; c++)
            {
                for (int r = 0; r < rows.Length; r++)
                {
                    Kit.Cylinder(tray, "Standoff " + c + "-" + r, new Vector3(cols[c], rows[r], TraySurfaceZ + 0.006f),
                        new Vector3(0.040f, 0.008f, 0.040f), brassMat, new Vector3(90f, 0f, 0f), true);
                    // Dark threaded bore in the middle of every brass standoff: without it the stands read as flat
                    // tan decals once the VR profile drops shadows.
                    HardwareModels.Coin(tray, "Standoff Bore " + c + "-" + r, new Vector3(cols[c], rows[r], TraySurfaceZ + 0.0145f),
                        0.017f, 0.004f, boreMat, false);
                }
            }

            // Cable grommets between the board edge and the front of the chassis.
            Kit.Torus(tray, "Cable Grommet Upper", new Vector3(-0.385f, 0.155f, TraySurfaceZ + 0.002f), 0.042f, 0.011f, rubberMat, null, 32, 6);
            Kit.Torus(tray, "Cable Grommet Lower", new Vector3(-0.385f, -0.155f, TraySurfaceZ + 0.002f), 0.042f, 0.011f, rubberMat, null, 32, 6);

            // PSU bay shelf / shroud: the real chassis bottom sits at y = -0.64..-0.65, so the power supply rests on
            // this shelf (top y = -0.640) instead of hovering above an empty dark chamber.
            Kit.Box(tray, "PSU Bay Shelf", new Vector3(0.152f, -0.648f, 0.078f),
                new Vector3(0.295f, 0.016f, 0.315f), lipMat);
            Kit.Box(tray, "PSU Bay Shroud Front", new Vector3(0.152f, -0.620f, 0.232f),
                new Vector3(0.295f, 0.044f, 0.010f), trayMat);
            Kit.Box(tray, "PSU Bay Shroud Side", new Vector3(0.006f, -0.620f, 0.078f),
                new Vector3(0.010f, 0.044f, 0.315f), trayMat);

            // GPU anti-sag support rail under the outer edge of the graphics card, carried by a post to the floor so
            // the long card no longer cantilevers visibly in mid-air.
            Kit.Box(tray, "GPU Support Rail", new Vector3(0.040f, -0.174f, 0.213f),
                new Vector3(0.500f, 0.012f, 0.022f), lipMat);
            Kit.Box(tray, "GPU Support Post", new Vector3(0.260f, -0.411f, 0.213f),
                new Vector3(0.022f, 0.474f, 0.022f), brassMat);

            // Rear cable column: a solid slab bolted along the tray's rear edge from the tray face out to the glass
            // plane. Without it, any oblique view past the motherboard's rear edge looks straight onto the shell's
            // unlit black inner wall, which reads as a hollow cut-out next to the installed hardware.
            Kit.Box(tray, "Rear Cable Column", new Vector3(0.3225f, cy, 0.095f),
                new Vector3(0.035f, yMax - yMin, 0.39f), lipMat);

            // The A70 shell ships its built-in LCD strip hovering ~5 cm in front of the backplate plane; with the
            // tray now behind it that air gap shows as a hollow slot from oblique angles, so the strip is slid back
            // until the bezel sits flush on the tray.
            float lcdFront = SeatShellLcdOnTray();

            // The baked tray lettering was authored to float just above the old surface; re-seat it just proud of
            // the LCD glass (or the plate top when the chassis has no LCD) so it stays readable.
            Transform etch = partsFrame.Find("Tray Etching");
            if (etch != null)
                etch.localPosition = new Vector3(0f, 0.372f, float.IsNaN(lcdFront) ? TraySurfaceZ + 0.006f : lcdFront + 0.0015f);
        }

        /// <summary>Bounds of a mesh renderer expressed in the hardware frame's local space (all eight mesh corners).</summary>
        private Bounds FrameBoundsOf(Renderer r)
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            Bounds b = new Bounds();
            if (mesh == null || partsFrame == null) return b;
            Vector3 mn = mesh.bounds.min;
            Vector3 mx = mesh.bounds.max;
            bool init = false;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = new Vector3((i & 1) == 0 ? mn.x : mx.x, (i & 2) == 0 ? mn.y : mx.y, (i & 4) == 0 ? mn.z : mx.z);
                Vector3 f = partsFrame.InverseTransformPoint(r.transform.TransformPoint(p));
                if (!init) { b = new Bounds(f, Vector3.zero); init = true; }
                else b.Encapsulate(f);
            }
            return b;
        }

        /// <summary>
        /// Slides the external chassis' own LCD strip (bezel housing + screen glass) back so the housing rests on
        /// the tray plate (z = TraySurfaceZ) and the glass sits 1.5 mm proud of it. Returns the frame-local Z of the
        /// glass front, or NaN when the shell carries no LCD meshes.
        /// </summary>
        private float SeatShellLcdOnTray()
        {
            Transform shell = transform.Find("External Case Shell");
            if (shell == null || partsFrame == null) return float.NaN;
            Renderer housing = null, glassA = null, glassB = null;
            foreach (Renderer r in shell.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.name;
                if (n.IndexOf("LCD_housing", System.StringComparison.Ordinal) >= 0) housing = r;
                else if (n.IndexOf("official_gallery_hero_LCD", System.StringComparison.Ordinal) >= 0) glassA = r;
                else if (n == "LCD_dark_surface") glassB = r;
            }
            if (housing == null) return float.NaN;

            Bounds hb = FrameBoundsOf(housing);
            float dzHousing = TraySurfaceZ - hb.min.z;
            housing.transform.position += partsFrame.TransformVector(new Vector3(0f, 0f, dzHousing));
            float housingFront = hb.max.z + dzHousing;

            float glassMin = float.MaxValue;
            if (glassA != null) glassMin = Mathf.Min(glassMin, FrameBoundsOf(glassA).min.z);
            if (glassB != null) glassMin = Mathf.Min(glassMin, FrameBoundsOf(glassB).min.z);
            if (glassMin == float.MaxValue) return housingFront;

            float dzGlass = (housingFront + 0.0015f) - glassMin;
            if (glassA != null) glassA.transform.position += partsFrame.TransformVector(new Vector3(0f, 0f, dzGlass));
            if (glassB != null) glassB.transform.position += partsFrame.TransformVector(new Vector3(0f, 0f, dzGlass));
            return housingFront + 0.0015f + 0.003f; // 3 mm display glass
        }

        private void Start()
        {
            // Only the external shell leaves the hardware without a tray; the procedural rig ships its own.
            if (HasSidePanel || transform.Find("External Case Shell") != null) BuildShellTray();
        }

        /// <summary>Wires the removable glass side panel of the real chassis: its mount transform plus the reticle-focus anchor.</summary>
        private void BindSidePanel(GameObject shell)
        {
            Transform mount = null;
            Transform focus = null;
            foreach (Transform t in shell.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == SidePanelHingeName) mount = t;
                else if (t.name == SidePanelFocusName) focus = t;
            }
            sidePanelHinge = mount;
            sidePanelHeld = false;
            sidePanelRoot = mount != null ? mount.Find(SidePanelGlassName) : null;
            if (sidePanelRoot != null) sidePanelLocalPos = sidePanelRoot.localPosition;
            sidePanelInteractable = focus != null ? focus.GetComponent<Interactable>() : null;
            if (focus == null) return;
            Interactable it = sidePanelInteractable;
            if (it == null) it = focus.gameObject.AddComponent<Interactable>();
            it.kind = InteractionKind.SidePanel;
            it.title = "侧板  //  TEMPERED GLASS";
            it.actionHint = "握住侧板  ·  点击左键或按 E 取下 / 装回";
            it.accent = UITheme.Cyan;
            it.range = 3.5f;
            it.focusAngle = 14f;
            it.available = true;
            sidePanelInteractable = it;
        }

        /// <summary>Takes the cover off the chassis; the caller owns it from here (carried or placed down).</summary>
        public bool DetachSidePanel()
        {
            if (!HasSidePanel || sidePanelHeld || sidePanelRoot == null) return false;
            sidePanelHeld = true;
            sidePanelRoot.SetParent(null, true);
            MarkPanelAvailable("拿起侧板  ·  走到机箱旁点击左键或按 E 装回");
            return true;
        }

        /// <summary>Hands the detached cover to the player so it can be carried around.</summary>
        public Transform GrabSidePanel()
        {
            if (!HasSidePanel || !sidePanelHeld || sidePanelRoot == null) return null;
            if (sidePanelInteractable != null) sidePanelInteractable.available = false;
            return sidePanelRoot;
        }

        /// <summary>Sets the carried cover down on whatever surface the player aimed at, still grabbable afterwards.</summary>
        public void PlaceSidePanel(Transform panel, Vector3 worldPosition, Quaternion worldRotation)
        {
            if (panel == null) return;
            sidePanelHeld = true;
            panel.SetParent(null, true);
            panel.position = worldPosition;
            panel.rotation = worldRotation;
            panel.localScale = Vector3.one;
            MarkPanelAvailable("拿起侧板  ·  点击左键或按 E 拿在手里");
        }

        private void MarkPanelAvailable(string hint)
        {
            if (sidePanelInteractable == null) return;
            sidePanelInteractable.available = true;
            sidePanelInteractable.title = "侧板  //  TEMPERED GLASS";
            sidePanelInteractable.actionHint = hint;
        }

        /// <summary>Snaps a carried cover back onto the chassis.</summary>
        public void AttachSidePanel(Transform panel)
        {
            sidePanelHeld = false;
            if (sidePanelInteractable != null)
            {
                sidePanelInteractable.available = true;
                sidePanelInteractable.title = "侧板  //  TEMPERED GLASS";
                sidePanelInteractable.actionHint = "取下侧板  ·  点击左键或按 E";
            }
            if (sidePanelHinge == null || panel == null) return;
            panel.SetParent(sidePanelHinge, false);
            panel.localPosition = sidePanelLocalPos;
            panel.localRotation = Quaternion.identity;
            panel.localScale = Vector3.one;
        }

        /// <summary>PRD FR-13: restarting a run puts the glass cover back on, wherever it was left.</summary>
        public void ResetSidePanel()
        {
            if (!HasSidePanel || sidePanelRoot == null) return;
            sidePanelHeld = false;
            sidePanelRoot.SetParent(sidePanelHinge, false);
            sidePanelRoot.localPosition = sidePanelLocalPos;
            sidePanelRoot.localRotation = Quaternion.identity;
            sidePanelRoot.localScale = Vector3.one;
            MarkPanelAvailable("取下侧板  ·  点击左键或按 E");
        }

        /// <summary>Reconciles the live 3D rig with GameState. Call after selection, installation, power or reset changes.</summary>
        public void RefreshFromState(bool animateNewInstall = true)
        {
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                PartCategory cat = Catalog.Categories[i];
                // A part that has been dropped into its bay but still waits for its fixing sub-actions stays visible too.
                bool pending = pendingSeatCategory == i;
                bool shouldShow = (cat == PartCategory.RAM ? GameState.RamSticks > 0 : GameState.IsInstalled(cat)) || pending;
                int tier = GameState.GetSelectedIndex(cat);
                if (shouldShow)
                {
                    if (partRoots[i] == null || renderedTier[i] != tier)
                    {
                        if (partRoots[i] != null) Destroy(partRoots[i]);
                        BuildPart(i, cat, tier);
                    }
                    if (!partRoots[i].activeSelf)
                    {
                        partRoots[i].SetActive(true);
                        if (partDyn[i] != null) partDyn[i].SetImmediate(GameState.Powered ? 1f : 0f);
                        if (animateNewInstall)
                        {
                            installStart[i] = Time.time;
                            partRoots[i].transform.localScale = targetScales[i] * 0.28f;
                        }
                        else
                        {
                            installStart[i] = -100f;
                            partRoots[i].transform.localScale = targetScales[i];
                        }
                    }
                }
                else
                {
                    if (partRoots[i] != null) partRoots[i].SetActive(false);
                    if (partRoots[i] != null && tier >= 0 && renderedTier[i] != tier)
                    {
                        // A new part was selected for this bay: rebuild lazily on the next install.
                        Destroy(partRoots[i]);
                        partRoots[i] = null;
                        partDyn[i] = null;
                        renderedTier[i] = -1;
                    }
                    activeLast[i] = false;
                }
            }
            shellDyn.SetTarget(GameState.Powered ? 1f : 0f);
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                if (partDyn[i] != null) partDyn[i].SetTarget(GameState.Powered && GameState.IsInstalled(Catalog.Categories[i]) ? 1f : 0f);
            }
            if (ramSecondStick != null)
            {
                bool showSecond = GameState.RamSticks >= GameState.RamSticksRequired
                    || (pendingSeatCategory == (int)PartCategory.RAM && pendingSeatRamStick >= 1);
                if (ramSecondStick.activeSelf != showSecond) ramSecondStick.SetActive(showSecond);
            }
            if (ramSecondDyn != null) ramSecondDyn.SetTarget(GameState.Powered && GameState.IsInstalled(PartCategory.RAM) ? 1f : 0f);
            SeatCoolerScrews();
        }

        /// <summary>
        /// Re-seats the four cooler bolts onto the actually installed cooler: corner positions inset from its
        /// bounding footprint and node z on its glass-facing top surface, so the heads sit flat on the block rather
        /// than floating beside or above it whichever cooler model the player picked.
        /// </summary>
        private void SeatCoolerScrews()
        {
            if (actionAnchors == null || actionAnchors.Length == 0) return;
            float minX = -0.096f, maxX = 0.084f, minY = 0.052f, maxY = 0.220f, topZ = 0.200f;
            int ci = (int)PartCategory.Cooler;
            if (partRoots != null && ci < partRoots.Length && partRoots[ci] != null && partRoots[ci].activeSelf)
            {
                Bounds b = new Bounds();
                bool init = false;
                foreach (Renderer r in partRoots[ci].GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    Bounds rb = FrameBoundsOf(r);
                    if (rb.size.sqrMagnitude < 1e-12f) continue;
                    if (!init) { b = rb; init = true; } else b.Encapsulate(rb);
                }
                if (init && b.size.x > 0.04f && b.size.y > 0.04f)
                {
                    const float inset = 0.022f;
                    minX = b.min.x + inset; maxX = b.max.x - inset;
                    minY = b.min.y + inset; maxY = b.max.y - inset;
                    topZ = b.max.z;
                }
            }
            // Diagonal cross in player view (TL → BR → TR → BL).
            Vector3[] corners =
            {
                new Vector3(maxX, maxY, topZ),
                new Vector3(minX, minY, topZ),
                new Vector3(minX, maxY, topZ),
                new Vector3(maxX, minY, topZ)
            };
            for (int i = 0; i < 4; i++)
            {
                ActionAnchor a = FindAnchor("cooler.screw." + i);
                if (a == null || a.mover == null) continue;
                float descend = Mathf.Max(0f, a.restPos.z - a.activePos.z);
                Vector3 p = corners[i];
                p.z += 0.0006f;   // hair of clearance so the flange never z-fights the cooler top
                a.restPos = p;
                a.activePos = p + new Vector3(0f, 0f, -descend);
            }
        }

        private void BuildPart(int index, PartCategory cat, int tier)
        {
            if (tier < 0) return;
            GameObject partGo = HardwareModels.InstantiateHardware(cat, tier, partsFrame);
            if (partGo == null) return;
            Transform root = partGo.transform;
            root.name = "Installed // " + Catalog.CategoryEnglish(cat) + " // " + partGo.name;
            // The imported board uses near-white albedo for its armour; under the interior fill lights it clips to a
            // white blob and buries the socket / DIMM detail, so installed boards are toned down to read as steel.
            if (cat == PartCategory.Motherboard) ToneDownBrightSurfaces(root, 0.40f);
            var dyn = partGo.GetComponent<HardwareDynamic>();
            if (dyn == null) dyn = partGo.AddComponent<HardwareDynamic>();
            dyn.pulseEmissive = cat == PartCategory.RAM || cat == PartCategory.GPU;
            float scale;
            Vector3 pos;
            Vector3 euler = Vector3.zero;
            // Frame-local placement measured against the real Thermalright A70 shell that now wraps the build:
            // tray surface (standoff pads) at z = -0.097, standoff grid columns x = {+0.27, +0.01, -0.26} and rows
            // y = {+0.285, +0.008, -0.27}; the imported board's PCB face is at z = -0.079 (NOT +0.0066 — that plane
            // is the tip of the board's rear I/O stack); PSU bay shelf top at y = -0.640; glass inner face at
            // z = 0.30; rear expansion-slot wall at x ~ +0.28. +X = case rear, -X = front, +Y = up.
            switch (cat)
            {
                case PartCategory.Motherboard:
                    // PCB back rests on the eight standoff pads (z = -0.097) and is centred on their 3x3 grid;
                    // ATX rear I/O faces the case rear (+X).
                    scale = 0.64f; pos = new Vector3(0.005f, 0.008f, -0.044f); break;
                case PartCategory.CPU:
                    // LGA1700 socket: the board's painted LGA frame lip stands at z = -0.0695 and its pin bed at
                    // -0.081. The package now drops onto the frame (underside -0.0705, 1 mm tucked inside the lip)
                    // instead of hovering at +0.0088 in front of the painted socket. The i9 package is thicker in
                    // raw units, so its root sits 1 mm closer to the board to keep the same underside plane.
                    scale = 0.105f; pos = new Vector3(-0.006f, 0.136f, (tier == 2 ? 0.0078f : 0.0088f) + CpuDz); break;
                case PartCategory.GPU:
                    // Primary PCIe x16 slot centreline measured off the board render: y = -0.057. The model's PCB
                    // sits 0.054 above the card's bounding-box centre, so the root drops to y = -0.111 to seat the
                    // fingers in the slot. The PCB's finger edge sits on the board face (z = -0.0795, inside the
                    // painted slot ridge at -0.072) and the card rises toward the glass; the rear bracket
                    // (x = 0.292, y < -0.054) stays below the board's rear I/O stack (y >= 0.009).
                    scale = 0.40f; pos = new Vector3(0.032f, -0.111f, 0.1287f + GpuDz); euler = new Vector3(0f, 0f, 180f); break;
                case PartCategory.RAM:
                    // DIMM A2 slot (x = -0.155); the stick is scaled to the 0.250 slot length so it seats flush in the
                    // connector. Gold fingers sit at the board face plane (z = -0.0795, i.e. pressed into the painted
                    // DIMM slot ridge instead of floating in front of the board), heat spreader reaching toward the
                    // glass, long axis vertical; the B2 stick rides 0.044 further along -X (parent local +Z, parent
                    // scale 0.23).
                    scale = 0.23f; pos = new Vector3(-0.155f, 0.111f, 0.0363f + RamDz); euler = new Vector3(0f, -90f, 0f); break;
                case PartCategory.Cooler:
                    // Contact-seated on the CPU heat spreader instead of the board: every cooler component follows the
                    // CPU die. The block is also shifted 32 mm toward -X so its right-hand heat-pipe rods / fin-band
                    // steps (which reach board level at x up to 0.072) end left of the socket retention bracket
                    // (x >= 0.042) and load lever arm (x >= 0.0515); before the shift the rods passed straight
                    // through bracket, lever and CPU.
                    scale = 0.24f; pos = new Vector3(-0.038f, 0.136f, 0.1106f + CpuDz); break;
                case PartCategory.PSU:
                    // Stands on the PSU bay shelf (top y = -0.640), flipped fan-down over the floor vents, AC inlet
                    // facing the rear (x = 0.284, flush with the rear wall), modular panel facing the case front.
                    scale = 0.145f; pos = new Vector3(0.149f, -0.5625f, 0.072f); euler = new Vector3(180f, 90f, 0f); break;
                default:
                    // M.2 2280: flat on the board between the CPU socket and the first PCIe slot.
                    // The 1TB model is authored shorter in raw units, so normalise it to the same 2280 footprint.
                    scale = tier == 0 ? 0.086f * (1.567f / 0.912f) : 0.086f;
                    pos = new Vector3(-0.005f, -0.025f, 0.0065f + M2Dz); euler = Vector3.zero; break;
            }
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(euler);
            Vector3 scaleVec = Vector3.one * scale;
            root.localScale = scaleVec;
            if (cat == PartCategory.Cooler) BuildCoolerBasePlate(root);
            if (cat == PartCategory.RAM)
            {
                // The second DIMM (B2, x = -0.199 -> 0.035 from A2) rides along with the first so both sticks share
                // the install animation. The parent is yawed -90 deg, so the frame -X offset maps to local +Z.
                ramSecondStick = HardwareModels.InstantiateHardware(PartCategory.RAM, tier, root);
                if (ramSecondStick != null)
                {
                    ramSecondStick.name = "Installed // MEMORY // B2";
                    ramSecondStick.transform.localPosition = new Vector3(0f, 0f, 0.044f / 0.23f);
                    ramSecondStick.transform.localRotation = Quaternion.identity;
                    ramSecondStick.transform.localScale = Vector3.one;
                    ramSecondDyn = ramSecondStick.GetComponent<HardwareDynamic>();
                    if (ramSecondDyn != null) ramSecondDyn.SetImmediate(0f);
                }
            }
            dyn.SetImmediate(0f);
            partRoots[index] = partGo;
            partDyn[index] = dyn;
            renderedTier[index] = tier;
            targetScales[index] = scaleVec;
        }

        /// <summary>
        /// Fills the step under the cooler tower with a solid base block so the tower reads as one continuous body
        /// down to the board instead of ending at CPU height. The tower's own underside rides on the CPU heat spreader
        /// (z = -0.0661), so it can never be lowered without sinking into the CPU; this block instead runs from the
        /// board's socket keep-out plate (z = -0.086, 2 mm into the -0.084 recess so no light shows under it) up to
        /// the tower underside across the tower's footprint, with a cut-out for the CPU package and a notch that
        /// leaves the socket retention bracket / load lever clear. Geometry is authored in frame space and converted
        /// into the cooler root's local space (root is scaled 0.24 and sits at `pos`).
        /// </summary>
        private void BuildCoolerBasePlate(Transform coolerRoot)
        {
            const float X_L = -0.14840f, X_A = -0.04840f, X_B = 0.03640f, X_BR = 0.04050f, X_R = 0.07240f;
            const float Y_F = 0.03240f, Y_A = 0.08560f, Y_B = 0.18640f, Y_BR = 0.20750f, Y_LATCH = 0.23000f, Y_K = 0.23960f;
            const float Z0 = -0.08600f, Z1 = -0.06610f;
            // x0, x1, y0, y1 — cpu cut-out [X_A,X_B]x[Y_A,Y_B]; retention plate / lever notch x>X_BR for y<Y_BR;
            // top-left corner trimmed at X=-0.134 above Y_LATCH to stay clear of the RAM A2 upper latch clip.
            float[,] tiles =
            {
                { X_L,  X_A,  Y_F,     Y_LATCH },
                { -0.13400f, X_A, Y_LATCH, Y_K },
                { X_A,  X_B,  Y_F,     Y_A },
                { X_A,  X_B,  Y_B,     Y_K },
                { X_B,  X_BR, Y_F,     Y_K },
                { X_BR, X_R,  Y_BR,    Y_K },
            };
            Material plateMat = Kit.Solid("ctl_cooler_base", new Color(0.040f, 0.043f, 0.050f), 0.30f, 0.50f);
            Vector3 rootPos = coolerRoot.localPosition;
            float s = coolerRoot.localScale.x;
            Transform plateRoot = Kit.Node("Cooler Base Plate", coolerRoot, -rootPos / s);
            plateRoot.localScale = Vector3.one / s;
            for (int i = 0; i < tiles.GetLength(0); i++)
            {
                float x0 = tiles[i, 0], x1 = tiles[i, 1], y0 = tiles[i, 2], y1 = tiles[i, 3];
                Vector3 center = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (Z0 + Z1) * 0.5f);
                Vector3 size = new Vector3(x1 - x0, y1 - y0, Z1 - Z0);
                Kit.Box(plateRoot, "Base Plate " + i, center, size, plateMat);
            }
        }

        /// <summary>Clamps over-bright albedo on instanced materials so white surfaces do not blow out under the case lights.</summary>
        public static void ToneDownBrightSurfaces(Transform root, float maxChannel)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                if (renderers[r] == null) continue;
                Material[] mats = renderers[r].materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null || !mat.HasProperty("_Color")) continue;
                    Color c = mat.GetColor("_Color");
                    float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                    if (peak <= maxChannel) continue;
                    float k = maxChannel / peak;
                    mat.SetColor("_Color", new Color(c.r * k, c.g * k, c.b * k, c.a));
                    if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", Mathf.Max(mat.GetFloat("_Glossiness"), 0.42f));
                }
            }
        }

        private void BuildBayMarkers()
        {
            Transform markerRoot = Kit.Node("Bay Target Holograms", partsFrame);
            Vector3[] positions =
            {
                new Vector3(-0.006f, 0.136f, 0.150f),   // CPU socket
                new Vector3(0.032f, -0.111f, 0.330f),  // GPU primary PCIe x16 slot
                new Vector3(-0.177f, 0.111f, 0.180f),   // RAM slots (A2 / B2 pair)
                new Vector3(-0.005f, -0.025f, 0.105f),  // M.2 bay
                new Vector3(0.005f, 0.008f, 0.140f),    // Motherboard tray
                new Vector3(-0.038f, 0.136f, 0.290f),  // Cooler over the CPU
                new Vector3(0.149f, -0.540f, 0.270f)    // PSU chamber bay
            };
            float[] majors = { 0.078f, 0.060f, 0.064f, 0.050f, 0.054f, 0.084f, 0.062f };
            float[] tubes = { 0.0062f, 0.0052f, 0.0052f, 0.0045f, 0.0052f, 0.0060f, 0.0052f };
            Vector2[] ellipse = { new Vector2(1.12f, 1.12f), new Vector2(1.95f, 0.84f), new Vector2(0.88f, 1.47f), new Vector2(1.65f, 0.80f), new Vector2(1f, 1f), new Vector2(1.10f, 1.10f), new Vector2(1.75f, 0.90f) };
            string[] labels = { "CPU", "GPU", "RAM", "SSD", "MB", "COOL", "PSU" };
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                PartCategory cat = Catalog.Categories[i];
                Color accent = Catalog.CategoryColor(cat);
                Material mat = Kit.NewSolid("runtime_bay_target_" + cat, new Color(accent.r * 0.2f, accent.g * 0.2f, accent.b * 0.2f), 0.3f, 0.65f, accent, 1.3f);
                bayMarkerMats[i] = mat;
                var node = Kit.Node("Bay Target Hologram // " + cat, markerRoot, positions[i]);
                var halo = Kit.Torus(node, "Halo", Vector3.zero, majors[i], tubes[i], mat, null, 56, 6);
                halo.transform.localScale = new Vector3(ellipse[i].x, ellipse[i].y, 1f);
                var inner = Kit.Torus(node, "Inner Reticle", new Vector3(0f, 0f, 0.003f), majors[i] * 0.30f, tubes[i] * 1.15f, mat, null, 26, 5);
                inner.transform.localScale = new Vector3(ellipse[i].x, ellipse[i].y, 1f);
                Kit.Box(node, "Cross Tick V", new Vector3(0f, 0f, 0.004f), new Vector3(majors[i] * ellipse[i].x * 0.36f, 0.0048f, 0.004f), mat, null, false);
                Kit.Box(node, "Cross Tick H", new Vector3(0f, 0f, 0.004f), new Vector3(0.0048f, majors[i] * ellipse[i].y * 0.36f, 0.004f), mat, null, false);
                float labelY = -(majors[i] * ellipse[i].y + 0.032f);
                Kit.WorldText(node, "Bay Label", labels[i], new Vector3(0f, labelY, 0.004f), 0.036f, Color.Lerp(accent, Color.white, 0.28f), TextAnchor.MiddleCenter, true, true, false);
                node.gameObject.SetActive(false);
                bayMarkers[i] = node.gameObject;
            }
        }

        /// <summary>Called by the drag controller to show / light the seven target holos. hovered may equal held when aligned.</summary>
        public void SetAssemblyVisuals(bool active, int heldCategory = -1, int hoveredCategory = -1, bool hoverCorrect = false)
        {
            assemblyVisualsActive = active;
            assemblyHeldCategory = heldCategory;
            assemblyHoveredCategory = hoveredCategory;
            assemblyHoverCorrect = hoverCorrect;
        }

        /// <summary>PRD FR-10 / FR-11: pulses one bay red so a rejected part or a failed POST points at the culprit.</summary>
        public void FlashBay(PartCategory cat, float seconds)
        {
            flashCategory = (int)cat;
            flashUntil = Time.time + Mathf.Max(0.1f, seconds);
        }

        public void ClearBayFlash()
        {
            flashCategory = -1;
            flashUntil = 0f;
        }

        public Vector3 GetInstallWorldPosition(PartCategory cat)
        {
            Vector3 local;
            switch (cat)
            {
                case PartCategory.Motherboard: local = new Vector3(0.005f, 0.008f, -0.044f); break;
                case PartCategory.CPU: local = new Vector3(-0.006f, 0.136f, 0.0095f + CpuDz); break;
                case PartCategory.GPU: local = new Vector3(0.032f, -0.111f, 0.129f + GpuDz); break;
                case PartCategory.RAM: local = new Vector3(-0.155f, 0.111f, 0.045f + RamDz); break;
                case PartCategory.Cooler: local = new Vector3(-0.038f, 0.136f, 0.1106f + CpuDz); break;
                case PartCategory.PSU: local = new Vector3(0.149f, -0.570f, 0.072f); break;
                default: local = new Vector3(-0.005f, -0.025f, 0.0065f + M2Dz); break;
            }
            return partsFrame.TransformPoint(local);
        }

        public Quaternion GetInstallWorldRotation() { return partsFrame.rotation; }

        public float GetInstallScale(PartCategory cat)
        {
            switch (cat)
            {
                case PartCategory.Motherboard: return 0.64f;
                case PartCategory.CPU: return 0.105f;
                case PartCategory.GPU: return 0.40f;
                case PartCategory.RAM: return 0.23f;
                case PartCategory.Cooler: return 0.24f;
                case PartCategory.PSU: return 0.145f;
                default: return 0.086f;
            }
        }

        /// <summary>Seated / in-hand scale vector (kept as a vector in case a part needs an anisotropic fit).</summary>
        public Vector3 GetInstallScaleVector(PartCategory cat)
        {
            return Vector3.one * GetInstallScale(cat);
        }

        public Vector3 GetBayMarkerWorld(PartCategory cat) { return bayMarkers[(int)cat].transform.position; }

        /// <summary>Two physical power leads that must be connected after all eight installs are seated. They are real reticle-targetable sockets in the glass-facing hardware frame.</summary>
        private void BuildPowerCableTargets()
        {
            // Both sockets sit on the board's real connector footprints: the 24-pin on the right-hand board edge
            // (frame x = -0.250, y = -0.145) and the 8-pin EPS on the top edge beside the rear I/O (x = +0.165, y = +0.315).
            // The connector shell is authored 0.021 in front of its node (local z -0.021..-0.003), so the node z is the
            // real header seat + 0.021: the 24-pin sits on the PCB face (-0.0795 -> node -0.0585) and the 8-pin EPS
            // rides on the board's painted EPS header shroud (-0.0465 -> node -0.0255). The halo ring / pins therefore
            // lie on the connector top instead of hovering in front of the board.
            // 24-pin sits on the open board strip below the graphics card (y = -0.284) at x = -0.215: its old spot at
            // y = -0.145 buried its right end 14 mm inside the GPU end and collided with the PCIe latch, and x = -0.243
            // put the shell corner over mb.screw.1's head (the corner clip 1 mm into the flange). Label parked to its
            // side so the text never crosses the ring or the PCIe latch.
            BuildCableSocket("24-pin ATX", "24-PIN ATX", "连接 24-pin 主板供电线", new Vector3(-0.215f, -0.284f, -0.0585f), UITheme.Cyan, true, new Vector2(0.120f, 0f), out cableAtxPrompt, out cableAtxDone);
            // 8-pin EPS dropped 15 mm so its halo ring stays inside the board outline (top edge = 0.350); label to its
            // side, clear of the cooler corner.
            BuildCableSocket("8-pin EPS", "8-PIN CPU", "连接 8-pin CPU 供电线", new Vector3(0.165f, 0.285f, -0.0255f), UITheme.Amber, false, new Vector2(-0.118f, 0f), out cableEpsPrompt, out cableEpsDone);
            SetPowerCableVisuals(false, false, false, false);
        }

        private void BuildCableSocket(string id, string label, string hint, Vector3 localPos, Color accent, bool atx, Vector2 labelOffset, out GameObject prompt, out GameObject done)
        {
            Material glowMat = Kit.NewSolid("runtime_cable_socket_" + (atx ? "atx24" : "eps8"), new Color(accent.r * 0.16f, accent.g * 0.16f, accent.b * 0.16f), 0.35f, 0.65f, accent, 1.40f);
            Material bodyMat = Kit.Solid("case_cable_connector", new Color(0.10f, 0.13f, 0.17f), 0.70f, 0.55f);
            Material okMat = Kit.Solid("case_cable_connected", new Color(0.05f, 0.16f, 0.12f), 0.35f, 0.60f, UITheme.Good, 1.50f);
            float radius = atx ? 0.042f : 0.056f;

            var p = Kit.Node("Power Connector // " + id, partsFrame, localPos);
            Kit.Torus(p, "Connector Halo", Vector3.zero, radius, 0.0055f, glowMat, null, 44, 6);
            Kit.Torus(p, "Connector Reticle", new Vector3(0f, 0f, 0.004f), radius * 0.34f, 0.0042f, glowMat, null, 26, 5);
            Kit.Box(p, "Connector Shell", new Vector3(0f, 0f, -0.012f), atx ? new Vector3(0.076f, 0.024f, 0.018f) : new Vector3(0.034f, 0.056f, 0.018f), bodyMat);
            Kit.Box(p, "Connector Pins", new Vector3(0f, 0f, 0.001f), atx ? new Vector3(0.054f, 0.010f, 0.009f) : new Vector3(0.014f, 0.034f, 0.009f), glowMat, null, false);
            Kit.WorldText(p, "Cable Label", label, new Vector3(labelOffset.x, labelOffset.y, 0.010f), 0.031f, Color.Lerp(accent, Color.white, 0.28f), TextAnchor.MiddleCenter, true, true, false);
            var it = p.gameObject.AddComponent<Interactable>();
            it.kind = atx ? InteractionKind.CableAtx : InteractionKind.CableEps;
            it.title = id + " 供电接头";
            it.actionHint = hint + "  ·  点击左键 / 按 E";
            it.accent = accent;
            it.range = 3.9f;
            it.focusAngle = 6.2f;
            it.available = false;
            prompt = p.gameObject;

            var d = Kit.Node("Power Connected // " + id, partsFrame, localPos);
            Kit.Torus(d, "Connected Ring", Vector3.zero, radius * 0.82f, 0.0046f, okMat, null, 40, 6);
            Kit.Box(d, "Connected Tick A", new Vector3(-0.012f, -0.004f, 0.004f), new Vector3(0.018f, 0.0055f, 0.005f), okMat, new Vector3(0f, 0f, 42f), false);
            Kit.Box(d, "Connected Tick B", new Vector3(0.007f, 0.003f, 0.004f), new Vector3(0.032f, 0.0055f, 0.005f), okMat, new Vector3(0f, 0f, -48f), false);
            Kit.WorldText(d, "Connected Label", label + "  OK", new Vector3(labelOffset.x, labelOffset.y, 0.010f), 0.030f, UITheme.Good, TextAnchor.MiddleCenter, true, true, false);
            d.gameObject.SetActive(false);
            done = d.gameObject;
        }

        public Vector3 GetPowerCableWorld(bool atx24)
        {
            if (atx24 && cableAtxPrompt != null) return cableAtxPrompt.transform.position;
            if (!atx24 && cableEpsPrompt != null) return cableEpsPrompt.transform.position;
            return InteriorWorld + Vector3.up * 0.1f;
        }

        /// <summary>Hologram sockets only appear once every hardware bay is filled, then switch from pulsing cue to green connected ticks.</summary>
        public void SetPowerCableVisuals(bool hardwareComplete, bool atxConnected, bool epsConnected, bool powered)
        {
            bool showHints = hardwareComplete && !powered;
            if (cableAtxPrompt != null && cableAtxPrompt.activeSelf != (showHints && !atxConnected)) cableAtxPrompt.SetActive(showHints && !atxConnected);
            if (cableEpsPrompt != null && cableEpsPrompt.activeSelf != (showHints && !epsConnected)) cableEpsPrompt.SetActive(showHints && !epsConnected);
            if (cableAtxDone != null && cableAtxDone.activeSelf != atxConnected) cableAtxDone.SetActive(atxConnected);
            if (cableEpsDone != null && cableEpsDone.activeSelf != epsConnected) cableEpsDone.SetActive(epsConnected);
            // Physical leads are visible as soon as all hardware is in: plugs hang pulled out until clicked in,
            // then slide smoothly home into their sockets.
            if (!hardwareComplete)
            {
                cableAtxInsert = 0f;
                cableEpsInsert = 0f;
                cableAtxAnimStart = -100f;
                cableEpsAnimStart = -100f;
                cableAtxWasConnected = false;
                cableEpsWasConnected = false;
            }
            if (!atxConnected)
            {
                cableAtxInsert = 0f;
                cableAtxAnimStart = -100f;
            }
            else if (!cableAtxWasConnected)
            {
                cableAtxAnimFrom = cableAtxInsert;
                cableAtxAnimStart = Time.time;
            }
            cableAtxWasConnected = atxConnected;
            if (!epsConnected)
            {
                cableEpsInsert = 0f;
                cableEpsAnimStart = -100f;
            }
            else if (!cableEpsWasConnected)
            {
                cableEpsAnimFrom = cableEpsInsert;
                cableEpsAnimStart = Time.time;
            }
            cableEpsWasConnected = epsConnected;
            if (cableAtxModel != null)
            {
                if (cableAtxModel.activeSelf != hardwareComplete) cableAtxModel.SetActive(hardwareComplete);
                if (cableAtxPlug != null) cableAtxPlug.localPosition = new Vector3(0f, 0f, Mathf.Lerp(CablePullOut, 0f, Mathf.Clamp01(cableAtxInsert)));
            }
            if (cableEpsModel != null)
            {
                if (cableEpsModel.activeSelf != hardwareComplete) cableEpsModel.SetActive(hardwareComplete);
                if (cableEpsPlug != null) cableEpsPlug.localPosition = new Vector3(0f, 0f, Mathf.Lerp(CablePullOut, 0f, Mathf.Clamp01(cableEpsInsert)));
            }
        }

        private void UpdateBayMarkerVisuals()
        {
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                PartCategory cat = Catalog.Categories[i];
                // Only the bay matching the part currently held in first person glows, keeping the small through-glass view legible.
                bool heldShow = assemblyVisualsActive && assemblyHeldCategory == i && GameState.HasSelection(cat) && !GameState.IsInstalled(cat);
                bool flashing = flashCategory == i && Time.time < flashUntil;
                bool show = heldShow || flashing;
                if (bayMarkers[i].activeSelf != show) bayMarkers[i].SetActive(show);
                if (!show) continue;
                Color accent = Catalog.CategoryColor(cat);
                Color col = accent;
                float t = Time.unscaledTime;
                float power = 1.10f + 0.24f * Mathf.Sin(t * 2.4f + i * 1.3f);
                float scale = 1f;
                if (flashing && !heldShow)
                {
                    // Error highlight: a fast red pulse that reads instantly through the tinted glass.
                    col = flashColor;
                    power = 2.7f + 0.9f * Mathf.Sin(t * 9f);
                    scale = 1.12f + 0.06f * Mathf.Sin(t * 10.5f);
                    Kit.SetEmission(bayMarkerMats[i], col, power);
                    bayMarkers[i].transform.localScale = Vector3.one * scale;
                    continue;
                }
                if (assemblyHeldCategory == i)
                {
                    power = 1.85f + 0.38f * Mathf.Sin(t * 5.8f);
                    scale = 1.045f + 0.026f * Mathf.Sin(t * 6.2f);
                }
                if (assemblyHoveredCategory == i && assemblyHeldCategory >= 0)
                {
                    if (assemblyHoverCorrect && assemblyHeldCategory == i)
                    {
                        col = Color.Lerp(UITheme.Good, Color.white, 0.22f);
                        power = 3.3f + 0.45f * Mathf.Sin(t * 8f);
                        scale = 1.16f + 0.050f * Mathf.Sin(t * 8f);
                    }
                    else
                    {
                        col = assemblyHoverCorrect ? UITheme.Good : UITheme.Danger;
                        power = 2.5f;
                        scale = 1.075f;
                    }
                }
                Kit.SetEmission(bayMarkerMats[i], col, power);
                bayMarkers[i].transform.localScale = Vector3.one * scale;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            // Installation pop: springy scale-up, visible even through the workshop side panel.
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                if (partRoots[i] == null || !partRoots[i].activeSelf) continue;
                float p = Mathf.Clamp01((Time.time - installStart[i]) / 0.46f);
                if (p < 1f)
                {
                    float e = 1f - Mathf.Pow(1f - p, 3f);
                    float overshoot = 1f + Mathf.Sin(p * Mathf.PI) * 0.16f;
                    partRoots[i].transform.localScale = targetScales[i] * Mathf.Lerp(0.28f, 1f, e) * overshoot;
                }
                else if (partRoots[i].transform.localScale != targetScales[i])
                {
                    partRoots[i].transform.localScale = targetScales[i];
                }
            }
            float target = GameState.Powered ? 1f : 0f;
            powerVisual = Mathf.MoveTowards(powerVisual, target, dt * 0.7f);
            if (internalLight != null) internalLight.intensity = powerVisual * 1.65f;
            ApplyPowerButton(powerVisual);
            UpdateBayMarkerVisuals();
            UpdateActionHardware(dt, false);
            UpdateCableModels();
        }

        private void ApplyPowerButton(float level)
        {
            if (powerLensMat == null) return;
            if (GameState.Powered)
            {
                float pulse = 0.88f + 0.12f * Mathf.Sin(Time.unscaledTime * 5.5f);
                Color hot = Color.Lerp(UITheme.Cyan, UITheme.Good, 0.55f);
                Kit.SetEmission(powerLensMat, hot, 2.25f * pulse);
                Kit.SetEmission(powerRingMat, UITheme.Cyan, 1.55f * pulse);
            }
            else
            {
                float breathe = 0.74f + 0.26f * Mathf.Sin(Time.unscaledTime * 3.1f);
                Color standby = new Color(1f, 0.21f, 0.30f);
                Kit.SetEmission(powerLensMat, standby, 0.95f * breathe);
                Kit.SetEmission(powerRingMat, standby, 0.70f * breathe);
            }
        }

        // ============================================================================================
        //  Hands-on assembly sub-actions: procedural load lever, DIMM latches, mounting screws,
        //  tool-less M.2 clip, PCIe retention latch, press points and physical power cables.
        //  AssemblyActions owns the state; this controller only mirrors it onto the baked geometry.
        // ============================================================================================

        private void BuildSubActionHardware()
        {
            Transform subRoot = Kit.Node("Hands-on Sub-Actions", partsFrame);
            // Matte, low-metallic solids: under the bright fill lights the old glossy metals clipped to flat pale-blue
            // silhouettes that read as hollow cut-outs instead of solid hardware.
            Material leverMat = Kit.Solid("ctl_lever_steel", new Color(0.14f, 0.15f, 0.17f), 0.45f, 0.62f);
            Material latchMat = Kit.Solid("ctl_latch_plastic", new Color(0.025f, 0.030f, 0.041f), 0.10f, 0.35f);
            Material latchTrim = Kit.Solid("ctl_latch_trim", new Color(0.075f, 0.090f, 0.115f), 0.35f, 0.55f);
            Material screwMat = Kit.Solid("ctl_screw_steel", new Color(0.24f, 0.27f, 0.30f), 0.55f, 0.62f);
            Material slotMat = Kit.Solid("ctl_screw_slot", new Color(0.03f, 0.04f, 0.055f), 0.20f, 0.35f);
            actionRingMat = Kit.NewSolid("runtime_action_ring", new Color(0.05f, 0.16f, 0.22f), 0.3f, 0.7f, actionRingColor, 1.6f);
            Material externalDone = Resources.Load<Material>("Tools/Materials/Screw_Done");
            screwDoneMat = externalDone != null ? externalDone : Kit.NewSolid("runtime_screw_done", new Color(0.10f, 0.30f, 0.22f), 0.55f, 0.7f, UITheme.Good, 0.85f);

            var list = new List<ActionAnchor>();

            // --- CPU load lever on the right side of the LGA socket ---
            // A solid retention bracket is bolted to the board behind the lever, so neither the pivot boss nor the arm
            // ever shows a see-through gap against the motherboard. Every piece is a closed, shadow-casting solid.
            // The retention bracket is a solid block standing on the board's socket keep-out plate (z = -0.084, the
            // flat recess between the LGA frame and the row of painted VRM caps at -0.072). Its top stops at -0.0663,
            // 0.3 mm under the cooler tower underside, so the block encloses the painted cap relief instead of being
            // pierced by it and shows no gap from the side. Every lever section rests on the block top.
            const float bracketTopZ = -0.0663f;
            const float bracketThickness = 0.0177f;
            cpuSocketBracket = Kit.Box(subRoot, "CPU Socket Retention Bracket", new Vector3(0.0735f, 0.118f, BoardRecessZ + bracketThickness * 0.5f), new Vector3(0.065f, 0.178f, bracketThickness), latchMat);
            // The lever assembly stands on the block top (-0.0663 + 0.1 mm clearance = -0.0662): coin, arm, elbow and
            // handle all share the same underside plane, so nothing in the lever shows a gap against the bracket.
            Transform leverPivot = Kit.Node("CPU Load Lever", subRoot, new Vector3(0.058f, 0.080f, bracketTopZ + 0.0071f));
            HardwareModels.Coin(leverPivot, "Lever Pivot", Vector3.zero, 0.013f, 0.014f, latchTrim, true);
            // Round rod sections (Y arm + X handle + elbow) instead of flat bars: a cylinder always shows a bright
            // specular strip and dark terminator under the fill lights, so the lever reads as bent steel keystock
            // rather than a pale sticker, even with the VR profile's shadows switched off.
            Kit.Cylinder(leverPivot, "Lever Arm", new Vector3(0f, 0.056f, 0.006f), new Vector3(0.013f, 0.058f, 0.013f), leverMat, Vector3.zero, true);
            Kit.Cylinder(leverPivot, "Lever Elbow", new Vector3(0.002f, 0.110f, 0.010f), new Vector3(0.017f, 0.008f, 0.017f), leverMat, Vector3.zero, true);
            Kit.Cylinder(leverPivot, "Lever Handle", new Vector3(0.023f, 0.110f, 0.007f), new Vector3(0.014f, 0.023f, 0.014f), leverMat, new Vector3(0f, 0f, 90f), true);
            Transform leverFocus = Kit.Node("Focus", leverPivot, new Vector3(0.014f, 0.106f, 0.008f));
            list.Add(RegisterAnchor("cpu.lever", PartCategory.CPU, 0, leverPivot, leverFocus, 0.030f, "CPU 加载压杆",
                Quaternion.identity, Quaternion.Euler(0f, 0f, -105f), 0f));

            // --- RAM latches (A2 / B2 × top / bottom) and their press points ---
            float[] dimmX = { -0.155f, -0.199f };
            string[] dimmId = { "a2", "b2" };
            for (int s = 0; s < 2; s++)
            {
                string slot = dimmId[s];
                for (int e = 0; e < 2; e++)
                {
                    bool top = e == 0;
                    float py = top ? 0.266f : -0.044f;   // clip edge kisses the stick end (RAM y -0.011..0.233) without overlapping it
                    // Pivot sits on the DIMM slot ends at the board face plane (-0.0795), the same plane the sticks are
                    // seated in, so the clips hug the installed sticks (previously they hovered in front of the board).
                    Transform pivot = Kit.Node("RAM " + slot.ToUpperInvariant() + (top ? " Latch Top" : " Latch Bottom"), subRoot,
                        new Vector3(dimmX[s], py, BoardFaceSeat + 0.013f));
                    HardwareModels.Coin(pivot, "Latch Pin", Vector3.zero, 0.009f, 0.026f, latchTrim, true);
                    Kit.Box(pivot, "Latch Clip", new Vector3(0f, top ? -0.016f : 0.016f, 0.006f), new Vector3(0.028f, 0.034f, 0.030f), latchMat);
                    Transform focus = Kit.Node("Focus", pivot, new Vector3(0f, top ? -0.016f : 0.016f, 0.018f));
                    list.Add(RegisterAnchor("ram." + slot + ".latch" + e, PartCategory.RAM, 0, pivot, focus, 0.026f,
                        "RAM " + slot.ToUpperInvariant() + (top ? " 上端卡扣" : " 下端卡扣"),
                        Quaternion.identity, Quaternion.Euler(0f, 0f, top ? -55f : 55f), 0f));
                }
                // Press point rests on the top edge of the seated heat spreader (RAM stack tops out at z = 0.066 - RamDz).
                Transform press = Kit.Node("RAM " + slot.ToUpperInvariant() + " Press Point", subRoot, new Vector3(dimmX[s], 0.170f, 0.072f + RamDz));
                list.Add(RegisterAnchor("ram." + slot + ".press", PartCategory.RAM, 2, press, press, 0.034f,
                    "RAM " + slot.ToUpperInvariant() + " 压紧点", Quaternion.identity, Quaternion.identity, 0f));
            }

            // --- M.2 tool-less latch + press point ---
            Transform m2Pivot = Kit.Node("M.2 Tool-less Latch", subRoot, new Vector3(0.076f, -0.025f, BoardFaceSeat + 0.012f));
            HardwareModels.Coin(m2Pivot, "M.2 Standoff", Vector3.zero, 0.020f, 0.024f, latchTrim, true);
            Kit.Box(m2Pivot, "M.2 Clip", new Vector3(-0.008f, 0f, 0.008f), new Vector3(0.028f, 0.016f, 0.024f), latchMat);
            Transform m2Focus = Kit.Node("Focus", m2Pivot, new Vector3(-0.006f, 0f, 0.017f));
            list.Add(RegisterAnchor("m2.latch", PartCategory.Storage, 0, m2Pivot, m2Focus, 0.026f, "M.2 免工具卡扣",
                Quaternion.identity, Quaternion.Euler(0f, 0f, 78f), 0f));
            Transform m2Press = Kit.Node("M.2 Press Point", subRoot, new Vector3(0.026f, -0.025f, 0.014f + M2Dz));
            list.Add(RegisterAnchor("m2.press", PartCategory.Storage, 2, m2Press, m2Press, 0.028f, "M.2 压平点",
                Quaternion.identity, Quaternion.identity, 0f));

            // --- PCIe retention latch at the front end of the ×16 slot (kept below the card outline so it stays visible once the GPU is seated) ---
            Transform gpuPivot = Kit.Node("PCIe Retention Latch", subRoot, new Vector3(-0.222f, -0.210f, BoardFaceSeat + 0.013f));
            HardwareModels.Coin(gpuPivot, "PCIe Latch Pin", Vector3.zero, 0.022f, 0.026f, latchTrim, true);
            Kit.Box(gpuPivot, "PCIe Latch Tab", new Vector3(0.014f, 0.014f, 0.008f), new Vector3(0.020f, 0.040f, 0.026f), latchMat);
            Transform gpuFocus = Kit.Node("Focus", gpuPivot, new Vector3(0.006f, 0.002f, 0.017f));
            list.Add(RegisterAnchor("gpu.latch", PartCategory.GPU, 0, gpuPivot, gpuFocus, 0.028f, "PCIe 卡扣",
                Quaternion.identity, Quaternion.Euler(0f, 0f, -62f), 0f));

            // --- Motherboard standoff screws (player-view diagonal cross: top-left → bottom-right → top-right → bottom-left) ---
            // The player stands on the glass side (+Z looking toward -Z), so frame +X is the player's left.
            // Node z = mounted surface: the screw head's flange seats flush on it (see BuildScrew). Measured board
            // top at the four mounting holes: -0.084 at three corners, -0.0815 at top-left.
            Vector3[] mbScrewPos =
            {
                new Vector3(0.262f, 0.320f, -0.0840f),
                new Vector3(-0.272f, -0.305f, -0.0840f),
                new Vector3(-0.272f, 0.320f, -0.0815f),
                new Vector3(0.262f, -0.305f, -0.0840f)
            };
            for (int i = 0; i < 4; i++)
                list.Add(BuildScrew(subRoot, "mb.screw." + i, PartCategory.Motherboard, mbScrewPos[i], 0.030f, "主板固定螺丝", screwMat, slotMat));

            // --- Cooler corner bolts on the glass-facing side (diagonal cross: TL → BR → TR → BL), always visible from the side panel ---
            // Placeholder corners on the AIO top face; SeatCoolerScrews() re-seats all four onto the actual installed
            // cooler's top surface and corner footprint as soon as the cooler is seated.
            Vector3[] coolScrewPos =
            {
                new Vector3(0.084f, 0.220f, 0.200f),
                new Vector3(-0.096f, 0.052f, 0.200f),
                new Vector3(-0.096f, 0.220f, 0.200f),
                new Vector3(0.084f, 0.052f, 0.200f)
            };
            for (int i = 0; i < 4; i++)
                list.Add(BuildScrew(subRoot, "cooler.screw." + i, PartCategory.Cooler, coolScrewPos[i], 0.032f, "散热器固定螺丝", screwMat, slotMat));

            actionAnchors = list.ToArray();
            BuildPowerCableModels();
        }

        private ActionAnchor RegisterAnchor(string key, PartCategory cat, int kind, Transform mover, Transform focus, float ringRadius,
            string title, Quaternion restRot, Quaternion activeRot, float descend)
        {
            GameObject ring = Kit.Torus(focus, "Action Ring", new Vector3(0f, 0f, 0.008f), ringRadius, Mathf.Max(0.0034f, ringRadius * 0.12f), actionRingMat, null, 32, 6);
            ring.SetActive(false);
            Interactable it = focus.gameObject.AddComponent<Interactable>();
            it.kind = InteractionKind.SubAction;
            it.category = cat;
            it.actionKey = key;
            it.title = title;
            it.actionHint = "";
            it.accent = Catalog.CategoryColor(cat);
            it.range = 3.9f;
            it.focusAngle = 5.4f;
            it.available = false;
            var a = new ActionAnchor();
            a.key = key;
            a.category = cat;
            a.kind = kind;
            a.mover = mover;
            a.focus = focus;
            a.target = it;
            a.ring = ring;
            a.restRot = restRot;
            a.activeRot = activeRot;
            a.restPos = mover.localPosition;
            a.activePos = mover.localPosition + new Vector3(0f, 0f, -descend);
            a.title = title;
            return a;
        }

        private ActionAnchor BuildScrew(Transform subRoot, string key, PartCategory cat, Vector3 pos, float diameter, string title, Material screwMat, Material slotMat)
        {
            Transform node = Kit.Node("Screw // " + key, subRoot, pos);
            GameObject screwPrefab = Resources.Load<GameObject>("Tools/Screw");
            Renderer[] screwRenderers;
            Material screwBaseMat = screwMat;
            if (screwPrefab != null)
            {
                // Downloaded "Just a screw" model (CC-BY XialiMu.Bell): 3 cm head with the head top at local z=0 and
                // a 7.2 cm shank running back along -Z. Used at full length every fastener turned into a long spike
                // standing out of the board / cooler, so the shank is squashed to 40 % and the head flange (mesh
                // z = -0.004) is seated flush on the mounting surface: the node z of every fastener IS the surface it
                // screws into, and only the 1.6 mm head disc stays proud while the whole shank is buried inside the
                // board / cooler block.
                GameObject model = Object.Instantiate(screwPrefab, node, false);
                model.name = "Screw Model";
                float screwScale = diameter / 0.03f;
                model.transform.localScale = new Vector3(screwScale, screwScale, screwScale * 0.40f);
                model.transform.localPosition = new Vector3(0f, 0f, screwScale * 0.0016f);
                model.transform.localRotation = Quaternion.identity;
                // The downloaded screw is an open, single-sided shell: seen from the side or the back its faces were
                // culled away and the whole screw read as see-through. Swap in the two-sided mesh copy and restore
                // shadow casting, so the screw stays a solid metal part from every viewing angle.
                Kit.MakeDoubleSided(model, true);
                screwRenderers = model.GetComponentsInChildren<Renderer>(true);
                if (screwRenderers.Length > 0 && screwRenderers[0].sharedMaterial != null) screwBaseMat = screwRenderers[0].sharedMaterial;
            }
            else
            {
                GameObject head = HardwareModels.Coin(node, "Screw Head", new Vector3(0f, 0f, 0.007f), diameter, 0.018f, screwMat, true);
                GameObject slot = Kit.Box(node, "Drive Slot", new Vector3(0f, 0f, 0.0165f), new Vector3(diameter * 0.74f, diameter * 0.16f, 0.003f), slotMat, null, false);
                screwRenderers = new Renderer[] { head.GetComponent<Renderer>(), slot.GetComponent<Renderer>() };
            }
            Transform focus = Kit.Node("Focus", node, new Vector3(0f, 0f, 0.010f));
            // Tightening only nudges the seated head 1.5 mm into the surface; a deeper descend would swallow the disc.
            ActionAnchor a = RegisterAnchor(key, cat, 1, node, focus, diameter * 0.86f, title, Quaternion.identity, Quaternion.identity, 0.0015f);
            a.screwRenderers = screwRenderers;
            a.screwBaseMat = screwBaseMat;
            return a;
        }

        private void BuildPowerCableModels()
        {
            Material plugMat = Kit.Solid("ctl_cable_plug", new Color(0.045f, 0.052f, 0.068f), 0.20f, 0.58f);
            Material plugTrim = Kit.Solid("ctl_cable_plug_trim", new Color(0.082f, 0.094f, 0.118f), 0.34f, 0.54f);
            Material bootMat = Kit.Solid("ctl_cable_boot", new Color(0.028f, 0.033f, 0.044f), 0.08f, 0.40f);
            Material goldMat = Kit.Solid("ctl_cable_pin_gold", new Color(0.78f, 0.58f, 0.22f), 0.90f, 0.68f);
            Material braidMat = StudioWorld.Textured("ctl_cable_braid", ProceduralTextures.BraidedSleeve(), new Vector2(1f, 1f), Color.white, 0.30f, 0.58f);
            Material collarMat = Kit.Solid("ctl_cable_collar", new Color(0.024f, 0.028f, 0.036f), 0.06f, 0.36f);
            Material tieMat = Kit.Solid("ctl_cable_tie", new Color(0.018f, 0.022f, 0.030f), 0.04f, 0.28f);
            Material wireBlack = Kit.Solid("ctl_cable_wire_black", new Color(0.034f, 0.038f, 0.048f), 0.10f, 0.46f);
            Material wireYellow = Kit.Solid("ctl_cable_wire_yellow", new Color(0.88f, 0.68f, 0.14f), 0.14f, 0.48f);
            Material wireRed = Kit.Solid("ctl_cable_wire_red", new Color(0.82f, 0.17f, 0.15f), 0.14f, 0.48f);
            Material wireOrange = Kit.Solid("ctl_cable_wire_orange", new Color(0.90f, 0.44f, 0.12f), 0.14f, 0.48f);
            Material wireBlue = Kit.Solid("ctl_cable_wire_blue", new Color(0.14f, 0.32f, 0.74f), 0.14f, 0.48f);
            Material wireGreen = Kit.Solid("ctl_cable_wire_green", new Color(0.14f, 0.52f, 0.24f), 0.14f, 0.48f);

            // Plug motion and sleeve mouth stay coupled: the coloured wire fan is parented to the plug and telescopes
            // into the fixed braided sleeve, so the lead stays connected while the plug hovers out of its socket.
            const float bootRearZ = 0.051f;
            const float mouthZ = bootRearZ + CablePullOut - 0.002f;
            const float fanStartZ = 0.050f;
            const float fanEndZ = bootRearZ + CablePullOut + 0.010f;

            // ---- 24-pin ATX motherboard lead ----
            // Route arcs out of the socket, ducks below the GPU card and runs to the PSU along the lower bay at
            // z ~ 0.10, then turns through a 26 mm quarter-bend and lands vertically on the PSU top (y = -0.485):
            // the sleeve's open end is coplanar with the PSU lid, so the lead plugs into the PSU instead of
            // sinking ~15 mm through its top as the old slanted end did (y = -0.489 at the same z).
            cableAtxModel = Kit.Node("Power Cable // 24-pin ATX", partsFrame, new Vector3(-0.215f, -0.284f, -0.0585f)).gameObject;
            cableAtxPlug = Kit.Node("Plug", cableAtxModel.transform);
            BuildAtx24Plug(cableAtxPlug, plugMat, plugTrim, bootMat, goldMat);
            Material[] atxPalette =
            {
                wireOrange, wireYellow, wireRed, wireBlack, wireGreen, wireBlack, wireYellow, wireOrange,
                wireBlack, wireRed, wireBlack, wireBlue, wireBlack, wireYellow, wireRed, wireBlack
            };
            BuildAtx24WireFan(cableAtxPlug, atxPalette, fanStartZ, fanEndZ);
            Vector3[] atxRoute =
            {
                new Vector3(0.000f, 0.002f, 0.085f),
                new Vector3(0.000f, 0.003f, 0.112f),
                new Vector3(0.000f, 0.000f, 0.146f),
                new Vector3(0.000f, -0.032f, 0.152f),
                new Vector3(0.008f, -0.092f, 0.124f),
                new Vector3(0.034f, -0.150f, 0.086f),
                new Vector3(0.092f, -0.180f, 0.068f),
                new Vector3(0.155f, -0.178f, 0.072f),
                new Vector3(0.235f, -0.176f, 0.076f),
                new Vector3(0.295f, -0.175f, 0.077f),
                new Vector3(0.341f, -0.175f, 0.077f),
                new Vector3(0.355f, -0.177f, 0.077f),
                new Vector3(0.365f, -0.185f, 0.077f),
                new Vector3(0.367f, -0.193f, 0.077f),
                new Vector3(0.367f, -0.2002f, 0.077f)
            };
            var atxSamples = SampleCableCurve(atxRoute, 2);
            BuildCableTube(cableAtxModel.transform, "24-pin Braided Sleeve", atxSamples, 0.0115f, braidMat, 8, 0.036f, false);
            BuildCableCollar(cableAtxModel.transform, "24-pin Sleeve Collar", mouthZ, 0.0134f, collarMat);
            BuildCableTie(cableAtxModel.transform, "24-pin Zip Tie A", atxSamples, 0.38f, 0.0115f, tieMat);
            BuildCableTie(cableAtxModel.transform, "24-pin Zip Tie B", atxSamples, 0.66f, 0.0115f, tieMat);
            cableAtxModel.SetActive(false);

            // ---- 8-pin EPS CPU lead ----
            // Old route climbed over the board edge and dropped BEHIND the tray (z = -0.10) straight through the tray
            // plate, the motherboard and the GPU's footprint, and ended 20 mm inside the PSU. The tray sits only
            // 3 mm behind the PCB, so the lead now takes the perimeter cable-management path in front of the board:
            // arcs out of the socket toward the glass, runs left above the cooler / RAM at y ~ 0.31, turns down the
            // far edge corridor at x = -0.274 (clear of the 24-pin socket, its ring and mb.screw.1), sweeps under the
            // board's bottom edge and lands vertically on the PSU top beside the 24-pin entry.
            cableEpsModel = Kit.Node("Power Cable // 8-pin EPS", partsFrame, new Vector3(0.165f, 0.285f, -0.0255f)).gameObject;
            cableEpsPlug = Kit.Node("Plug", cableEpsModel.transform);
            BuildEps8Plug(cableEpsPlug, plugMat, plugTrim, bootMat, goldMat);
            BuildEps8WireFan(cableEpsPlug, wireYellow, wireBlack, fanStartZ, fanEndZ);
            Vector3[] epsRoute =
            {
                new Vector3(0.000f, 0.002f, 0.085f),
                new Vector3(-0.002f, 0.004f, 0.114f),
                new Vector3(-0.015f, 0.013f, 0.140f),
                new Vector3(-0.050f, 0.023f, 0.146f),
                new Vector3(-0.125f, 0.028f, 0.130f),
                new Vector3(-0.225f, 0.029f, 0.100f),
                new Vector3(-0.325f, 0.025f, 0.078f),
                new Vector3(-0.400f, 0.015f, 0.064f),
                new Vector3(-0.433f, -0.009f, 0.042f),
                new Vector3(-0.439f, -0.050f, 0.042f),
                new Vector3(-0.439f, -0.185f, 0.032f),
                new Vector3(-0.439f, -0.385f, 0.027f),
                new Vector3(-0.437f, -0.585f, 0.026f),
                new Vector3(-0.431f, -0.675f, 0.028f),
                new Vector3(-0.410f, -0.717f, 0.032f),
                new Vector3(-0.365f, -0.737f, 0.038f),
                new Vector3(-0.285f, -0.745f, 0.040f),
                new Vector3(-0.185f, -0.746f, 0.042f),
                new Vector3(-0.105f, -0.746f, 0.042f),
                new Vector3(-0.035f, -0.746f, 0.042f),
                new Vector3(0.005f, -0.747f, 0.042f),
                new Vector3(0.025f, -0.753f, 0.042f),
                new Vector3(0.030f, -0.7585f, 0.042f),
                new Vector3(0.030f, -0.7688f, 0.042f)
            };
            var epsSamples = SampleCableCurve(epsRoute, 2);
            BuildCableTube(cableEpsModel.transform, "8-pin Braided Sleeve", epsSamples, 0.0090f, braidMat, 8, 0.034f, false);
            BuildCableCollar(cableEpsModel.transform, "8-pin Sleeve Collar", mouthZ, 0.0106f, collarMat);
            BuildCableTie(cableEpsModel.transform, "8-pin Zip Tie A", epsSamples, 0.30f, 0.0090f, tieMat);
            cableEpsModel.SetActive(false);
        }

        /// <summary>Molded 24-pin ATX plug: two-row housing, gold contact face, side retention latch and ribbed strain relief.</summary>
        private static void BuildAtx24Plug(Transform plug, Material plugMat, Material plugTrim, Material bootMat, Material goldMat)
        {
            Kit.Box(plug, "24-pin Housing", new Vector3(0f, 0f, 0.018f), new Vector3(0.074f, 0.0235f, 0.028f), plugMat);
            Kit.Box(plug, "24-pin Front Bezel", new Vector3(0f, 0f, 0.003f), new Vector3(0.0775f, 0.0265f, 0.005f), plugMat);
            Kit.Box(plug, "24-pin Rear Shoulder", new Vector3(0f, 0f, 0.0315f), new Vector3(0.0775f, 0.0265f, 0.004f), plugMat);
            Kit.Box(plug, "24-pin Mold Seam", new Vector3(0f, 0f, 0.023f), new Vector3(0.0752f, 0.0246f, 0.0018f), plugTrim);
            Kit.Box(plug, "24-pin Contact Row A", new Vector3(0f, 0.0055f, 0.0004f), new Vector3(0.062f, 0.0030f, 0.0016f), goldMat);
            Kit.Box(plug, "24-pin Contact Row B", new Vector3(0f, -0.0055f, 0.0004f), new Vector3(0.062f, 0.0030f, 0.0016f), goldMat);
            Kit.Box(plug, "24-pin Key Notch", new Vector3(0f, 0f, 0.0004f), new Vector3(0.0055f, 0.0105f, 0.0012f), bootMat);
            Kit.Box(plug, "24-pin Latch Arm", new Vector3(0.0415f, 0f, 0.019f), new Vector3(0.0050f, 0.014f, 0.026f), plugTrim);
            Kit.Box(plug, "24-pin Latch Hook", new Vector3(0.0415f, 0.0075f, 0.0075f), new Vector3(0.0075f, 0.0075f, 0.0075f), plugTrim);
            Kit.Box(plug, "24-pin Latch Lever", new Vector3(0.0435f, -0.001f, 0.0345f), new Vector3(0.0085f, 0.016f, 0.006f), plugTrim);
            Kit.Box(plug, "24-pin Boot A", new Vector3(0f, 0f, 0.0365f), new Vector3(0.068f, 0.0195f, 0.006f), bootMat);
            Kit.Box(plug, "24-pin Boot B", new Vector3(0f, 0f, 0.0425f), new Vector3(0.060f, 0.0170f, 0.006f), bootMat);
            Kit.Box(plug, "24-pin Boot C", new Vector3(0f, 0f, 0.0480f), new Vector3(0.054f, 0.0145f, 0.006f), bootMat);
        }

        /// <summary>Molded 8-pin EPS plug: tall housing, gold contact face, top retention latch and ribbed strain relief.</summary>
        private static void BuildEps8Plug(Transform plug, Material plugMat, Material plugTrim, Material bootMat, Material goldMat)
        {
            Kit.Box(plug, "8-pin Housing", new Vector3(0f, 0f, 0.017f), new Vector3(0.032f, 0.049f, 0.028f), plugMat);
            Kit.Box(plug, "8-pin Front Bezel", new Vector3(0f, 0f, 0.003f), new Vector3(0.036f, 0.0545f, 0.005f), plugMat);
            Kit.Box(plug, "8-pin Rear Shoulder", new Vector3(0f, 0f, 0.0305f), new Vector3(0.036f, 0.0545f, 0.004f), plugMat);
            Kit.Box(plug, "8-pin Mold Seam", new Vector3(0f, 0f, 0.0225f), new Vector3(0.0336f, 0.0516f, 0.0018f), plugTrim);
            Kit.Box(plug, "8-pin Contact Row A", new Vector3(-0.0068f, 0f, 0.0004f), new Vector3(0.0030f, 0.034f, 0.0016f), goldMat);
            Kit.Box(plug, "8-pin Contact Row B", new Vector3(0.0068f, 0f, 0.0004f), new Vector3(0.0030f, 0.034f, 0.0016f), goldMat);
            Kit.Box(plug, "8-pin Key Notch", new Vector3(0f, 0f, 0.0004f), new Vector3(0.0085f, 0.0055f, 0.0012f), bootMat);
            Kit.Box(plug, "8-pin Latch Arm", new Vector3(0f, 0.0305f, 0.019f), new Vector3(0.016f, 0.005f, 0.026f), plugTrim);
            Kit.Box(plug, "8-pin Latch Hook", new Vector3(0f, 0.0315f, 0.0075f), new Vector3(0.010f, 0.0065f, 0.0075f), plugTrim);
            Kit.Box(plug, "8-pin Latch Lever", new Vector3(0f, 0.0335f, 0.0345f), new Vector3(0.020f, 0.007f, 0.006f), plugTrim);
            Kit.Box(plug, "8-pin Boot A", new Vector3(0f, 0f, 0.0365f), new Vector3(0.028f, 0.044f, 0.006f), bootMat);
            Kit.Box(plug, "8-pin Boot B", new Vector3(0f, 0f, 0.0425f), new Vector3(0.025f, 0.038f, 0.006f), bootMat);
            Kit.Box(plug, "8-pin Boot C", new Vector3(0f, 0f, 0.0480f), new Vector3(0.022f, 0.033f, 0.006f), bootMat);
        }

        /// <summary>Two rows of coloured 24-pin wires fanning from the strain relief into the round sleeved bundle.</summary>
        private static void BuildAtx24WireFan(Transform plug, Material[] palette, float startZ, float endZ)
        {
            const int cols = 8;
            const float wireRadius = 0.0026f;
            Vector3 bundleCenter = new Vector3(0f, 0.001f, endZ);
            const float bundleRadius = 0.0056f;
            for (int row = 0; row < 2; row++)
            {
                float y = row == 0 ? 0.0042f : -0.0042f;
                for (int col = 0; col < cols; col++)
                {
                    int idx = row * cols + col;
                    float x = -0.024f + col * (0.048f / (cols - 1));
                    Vector3 start = new Vector3(x, y, startZ);
                    float ang = idx / (float)(cols * 2) * Mathf.PI * 2f;
                    Vector3 end = bundleCenter + new Vector3(Mathf.Cos(ang) * bundleRadius, Mathf.Sin(ang) * bundleRadius, 0f);
                    Vector3 c1 = Vector3.Lerp(start, end, 0.45f); c1.z = Mathf.Lerp(startZ, endZ, 0.45f);
                    Vector3 c2 = Vector3.Lerp(start, end, 0.86f); c2.z = Mathf.Lerp(startZ, endZ, 0.86f);
                    var samples = SampleCableCurve(new[] { start, c1, c2, end }, 1);
                    BuildCableTube(plug, "24-pin Wire " + (idx + 1), samples, wireRadius, palette[idx % palette.Length], 5, 0.05f, false);
                }
            }
        }

        /// <summary>Two columns of yellow +12V and black COM wires fanning into the 8-pin sleeved bundle.</summary>
        private static void BuildEps8WireFan(Transform plug, Material wireYellow, Material wireBlack, float startZ, float endZ)
        {
            const float wireRadius = 0.0026f;
            Vector3 bundleCenter = new Vector3(0f, 0.0015f, endZ);
            const float bundleRadius = 0.0046f;
            float[] rowY = { 0.0135f, 0.0045f, -0.0045f, -0.0135f };
            for (int row = 0; row < 4; row++)
            {
                float y = rowY[row];
                for (int col = 0; col < 2; col++)
                {
                    int idx = row * 2 + col;
                    float x = col == 0 ? -0.0060f : 0.0060f;
                    Vector3 start = new Vector3(x, y, startZ);
                    float ang = idx / 8f * Mathf.PI * 2f;
                    Vector3 end = bundleCenter + new Vector3(Mathf.Cos(ang) * bundleRadius, Mathf.Sin(ang) * bundleRadius, 0f);
                    Vector3 c1 = Vector3.Lerp(start, end, 0.45f); c1.z = Mathf.Lerp(startZ, endZ, 0.45f);
                    Vector3 c2 = Vector3.Lerp(start, end, 0.86f); c2.z = Mathf.Lerp(startZ, endZ, 0.86f);
                    var samples = SampleCableCurve(new[] { start, c1, c2, end }, 1);
                    BuildCableTube(plug, "8-pin Wire " + (idx + 1), samples, wireRadius, row < 2 ? wireYellow : wireBlack, 5, 0.05f, false);
                }
            }
        }

        private static void BuildCableCollar(Transform parent, string name, float mouthZ, float radius, Material mat)
        {
            var points = new List<Vector3>
            {
                new Vector3(0f, 0.001f, mouthZ - 0.008f),
                new Vector3(0f, 0.002f, mouthZ + 0.002f),
                new Vector3(0f, 0.002f, mouthZ + 0.014f)
            };
            BuildCableTube(parent, name, points, radius, mat, 8, 0.02f, false);
        }

        private static void BuildCableTie(Transform parent, string name, List<Vector3> path, float t, float radius, Material mat)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt(t * (path.Count - 1)), 1, path.Count - 2);
            Vector3 tangent = (path[i + 1] - path[i - 1]).normalized;
            Vector3 p = path[i];
            var ring = new List<Vector3> { p - tangent * 0.0055f, p, p + tangent * 0.0055f };
            BuildCableTube(parent, name, ring, radius + 0.0015f, mat, 8, 0.02f, false);
            Quaternion rot = Quaternion.FromToRotation(Vector3.forward, tangent);
            Vector3 headPos = p + rot * new Vector3(radius + 0.0028f, 0f, 0f);
            Kit.Box(parent, name + " Head", headPos, new Vector3(0.0075f, 0.0085f, 0.0060f), mat, rot.eulerAngles);
        }

        private static Vector3 CatmullRomPoint(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static List<Vector3> SampleCableCurve(Vector3[] ctrl, int subdiv)
        {
            var pts = new List<Vector3>();
            int n = ctrl.Length;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = ctrl[Mathf.Max(i - 1, 0)];
                Vector3 p1 = ctrl[i];
                Vector3 p2 = ctrl[i + 1];
                Vector3 p3 = ctrl[Mathf.Min(i + 2, n - 1)];
                for (int s = 0; s < subdiv; s++) pts.Add(CatmullRomPoint(p0, p1, p2, p3, s / (float)subdiv));
            }
            pts.Add(ctrl[n - 1]);
            return pts;
        }

        /// <summary>Sweeps a round tube along sampled points with rotation-minimising frames and arc-length UVs for the braid.</summary>
        private static GameObject BuildCableTube(Transform parent, string name, List<Vector3> samples, float radius, Material mat, int sides, float weaveTile, bool castShadows)
        {
            int count = samples.Count;
            var verts = new List<Vector3>(count * (sides + 1));
            var norms = new List<Vector3>(count * (sides + 1));
            var uvs = new List<Vector2>(count * (sides + 1));
            var tris = new List<int>(count * sides * 6);
            Vector3 prevT = Vector3.forward;
            Vector3 normal = Vector3.right;
            float arc = 0f;
            for (int i = 0; i < count; i++)
            {
                Vector3 tangent = i == 0 ? samples[1] - samples[0]
                    : (i == count - 1 ? samples[count - 1] - samples[count - 2] : samples[i + 1] - samples[i - 1]);
                if (tangent.sqrMagnitude < 1e-10f) tangent = prevT;
                tangent.Normalize();
                if (i == 0)
                {
                    normal = Vector3.Cross(tangent, Vector3.up);
                    if (normal.sqrMagnitude < 0.01f) normal = Vector3.Cross(tangent, Vector3.right);
                    normal.Normalize();
                }
                else
                {
                    normal = Quaternion.FromToRotation(prevT, tangent) * normal;
                    normal = (normal - tangent * Vector3.Dot(normal, tangent)).normalized;
                    arc += Vector3.Distance(samples[i], samples[i - 1]);
                }
                Vector3 binormal = Vector3.Cross(tangent, normal);
                prevT = tangent;
                for (int j = 0; j <= sides; j++)
                {
                    float ang = j / (float)sides * Mathf.PI * 2f;
                    Vector3 radial = normal * Mathf.Cos(ang) + binormal * Mathf.Sin(ang);
                    verts.Add(samples[i] + radial * radius);
                    norms.Add(radial);
                    uvs.Add(new Vector2(arc / weaveTile, j / (float)sides * (2f * Mathf.PI * radius) / weaveTile));
                }
            }
            int ring = sides + 1;
            for (int i = 0; i < count - 1; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = i * ring + j;
                    int b = (i + 1) * ring + j;
                    int c = a + 1;
                    int d = b + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(c); tris.Add(d); tris.Add(b);
                }
            }
            var mesh = new Mesh();
            mesh.name = name;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private void EnsureAnchorLookup()
        {
            if (actionAnchors == null) actionAnchors = new ActionAnchor[0];
            if (anchorAnim != null && anchorAnim.Length == actionAnchors.Length) return;
            anchorAnim = new float[actionAnchors.Length];
            anchorByKey.Clear();
            for (int i = 0; i < actionAnchors.Length; i++)
            {
                ActionAnchor a = actionAnchors[i];
                if (a != null && !string.IsNullOrEmpty(a.key)) anchorByKey[a.key] = a;
            }
        }

        public ActionAnchor FindAnchor(string key)
        {
            if (actionAnchors == null || actionAnchors.Length == 0 || string.IsNullOrEmpty(key)) return null;
            EnsureAnchorLookup();
            ActionAnchor a;
            return anchorByKey.TryGetValue(key, out a) ? a : null;
        }

        /// <summary>World position of a procedural sub-action anchor (drives the HUD wayfinder arrow).</summary>
        public Vector3 GetActionWorld(string key)
        {
            ActionAnchor a = FindAnchor(key);
            if (a != null && a.focus != null) return a.focus.position;
            return InteriorWorld;
        }

        /// <summary>Shows a dropped-in part in its bay while its fixing actions are still pending.</summary>
        public void SetPendingSeat(PartCategory cat, int ramStick)
        {
            pendingSeatCategory = (int)cat;
            pendingSeatRamStick = ramStick;
            RefreshFromState(true);
        }

        public void ClearPendingSeat()
        {
            pendingSeatCategory = -1;
            pendingSeatRamStick = 0;
        }

        public void CancelPendingSeat(PartCategory cat)
        {
            if (pendingSeatCategory == (int)cat) ClearPendingSeat();
        }

        public bool HasPendingSeat(PartCategory cat)
        {
            return pendingSeatCategory == (int)cat;
        }

        /// <summary>Snaps every lever / latch / screw / cable back to its untouched pose after a run restart.</summary>
        public void ResetSubActionVisuals()
        {
            pendingSeatCategory = -1;
            pendingSeatRamStick = 0;
            cableAtxInsert = 0f;
            cableEpsInsert = 0f;
            cableAtxAnimStart = -100f;
            cableEpsAnimStart = -100f;
            cableAtxWasConnected = false;
            cableEpsWasConnected = false;
            if (cableAtxPlug != null) cableAtxPlug.localPosition = new Vector3(0f, 0f, CablePullOut);
            if (cableEpsPlug != null) cableEpsPlug.localPosition = new Vector3(0f, 0f, CablePullOut);
            UpdateActionHardware(0f, true);
        }

        private void UpdateActionHardware(float dt, bool snap)
        {
            if (actionAnchors == null || actionAnchors.Length == 0) return;
            EnsureAnchorLookup();
            float t = Time.unscaledTime;
            if (actionRingMat != null)
                Kit.SetEmission(actionRingMat, actionRingColor, 1.55f + 0.70f * Mathf.Sin(t * 5.4f));
            bool blocked = GameState.Powered || BuildFlow.Complete || IsSidePanelBlocking;
            if (cpuSocketBracket == null && partsFrame != null)
            {
                // Baked scenes only carry the serialized hierarchy, so resolve the frame by name once at runtime.
                Transform sub = partsFrame.Find("Hands-on Sub-Actions");
                if (sub != null)
                {
                    Transform b = sub.Find("CPU Socket Retention Bracket");
                    if (b != null) cpuSocketBracket = b.gameObject;
                }
            }
            if (cpuSocketBracket != null)
            {
                int bmi = (int)PartCategory.Motherboard;
                bool mbPresent = partRoots != null && bmi < partRoots.Length && partRoots[bmi] != null && partRoots[bmi].activeSelf;
                if (cpuSocketBracket.activeSelf != mbPresent) cpuSocketBracket.SetActive(mbPresent);
            }
            for (int i = 0; i < actionAnchors.Length; i++)
            {
                ActionAnchor a = actionAnchors[i];
                if (a == null || a.mover == null || a.focus == null) continue;
                PartCategory cat = a.category;
                SubActionDef expected = AssemblyActions.CurrentExpected(cat);
                bool interactive = !blocked && expected != null && expected.anchor == a.key
                    && GameState.HasSelection(cat) && BuildFlow.IsOrderOpen(cat);
                // Fixing hardware only exists on a seated part: before its part is in the bay the latch / screw / press
                // point would otherwise float in mid-air on the bare tray and read as a hollow cut-out. As soon as the
                // part is dropped in (pending seat) or the flow actually expects this anchor, it shows up flush on it.
                int ci = (int)cat;
                bool partPresent = partRoots != null && ci >= 0 && ci < partRoots.Length && partRoots[ci] != null && partRoots[ci].activeSelf;
                bool visible = partPresent || interactive;
                if (a.mover.gameObject.activeSelf != visible) a.mover.gameObject.SetActive(visible);
                float target = 0f;
                if (a.kind == 0)
                {
                    bool posed = cat == PartCategory.RAM
                        ? AssemblyActions.IsPreDone(cat, a.key)
                        : AssemblyActions.PreSatisfied(cat) && !AssemblyActions.IsPostDone(cat, a.key);
                    target = posed ? 1f : 0f;
                }
                else if (a.kind == 1)
                {
                    target = AssemblyActions.IsPostDone(cat, a.key) ? 1f : 0f;
                }
                if (snap) anchorAnim[i] = target;
                else anchorAnim[i] = Mathf.MoveTowards(anchorAnim[i], target, dt / 0.30f);
                float k = Mathf.SmoothStep(0f, 1f, anchorAnim[i]);
                if (a.kind == 0)
                {
                    a.mover.localRotation = Quaternion.Slerp(a.restRot, a.activeRot, k);
                }
                else if (a.kind == 1)
                {
                    a.mover.localPosition = Vector3.Lerp(a.restPos, a.activePos, k);
                    a.mover.localRotation = a.restRot * Quaternion.Euler(0f, 0f, -720f * k);
                    if (a.screwRenderers != null)
                    {
                        Material want = k > 0.55f ? screwDoneMat : a.screwBaseMat;
                        if (want != null)
                        {
                            for (int r = 0; r < a.screwRenderers.Length; r++)
                            {
                                Renderer sr = a.screwRenderers[r];
                                if (sr != null && sr.sharedMaterial != want) sr.sharedMaterial = want;
                            }
                        }
                    }
                }
                if (a.ring != null)
                {
                    if (a.ring.activeSelf != interactive) a.ring.SetActive(interactive);
                    if (interactive) a.ring.transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(t * 6.4f + i * 0.9f));
                }
                if (a.target != null)
                {
                    if (a.target.available != interactive) a.target.available = interactive;
                    if (interactive && expected != null)
                    {
                        if (a.target.title != a.title) a.target.title = a.title;
                        if (a.target.actionHint != expected.hint) a.target.actionHint = expected.hint;
                    }
                }
            }
        }

        private void UpdateCableModels()
        {
            if (cableAtxModel != null && cableAtxModel.activeSelf && cableAtxPlug != null)
            {
                if (cableAtxWasConnected && cableAtxAnimStart >= 0f)
                {
                    float p = Mathf.Clamp01((Time.time - cableAtxAnimStart) / 0.32f);
                    float e = 1f - Mathf.Pow(1f - p, 3f);
                    cableAtxInsert = Mathf.Lerp(cableAtxAnimFrom, 1f, e);
                    if (p >= 1f) { cableAtxInsert = 1f; cableAtxAnimStart = -100f; }
                }
                cableAtxPlug.localPosition = new Vector3(0f, 0f, Mathf.Lerp(CablePullOut, 0f, Mathf.Clamp01(cableAtxInsert)));
            }
            if (cableEpsModel != null && cableEpsModel.activeSelf && cableEpsPlug != null)
            {
                if (cableEpsWasConnected && cableEpsAnimStart >= 0f)
                {
                    float p = Mathf.Clamp01((Time.time - cableEpsAnimStart) / 0.32f);
                    float e = 1f - Mathf.Pow(1f - p, 3f);
                    cableEpsInsert = Mathf.Lerp(cableEpsAnimFrom, 1f, e);
                    if (p >= 1f) { cableEpsInsert = 1f; cableEpsAnimStart = -100f; }
                }
                cableEpsPlug.localPosition = new Vector3(0f, 0f, Mathf.Lerp(CablePullOut, 0f, Mathf.Clamp01(cableEpsInsert)));
            }
        }
    }
}
