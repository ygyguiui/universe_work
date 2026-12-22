using UnityEngine;

namespace Starforge
{
    /// <summary>The extra hardware staging table beside the PC desk. Chosen-but-not-yet-installed parts sit here as real 3D models.</summary>
    public class PartsBenchController : MonoBehaviour
    {
        private const float TableHalfWidth = 0.72f;
        private const float TableDepth = 1.06f;
        // CPU, GPU, RAM, Storage, Motherboard, Cooler, PSU — laid out so no two staging pads overlap.
        private static readonly float[] OffX = { 0.00f, -0.36f, 0.44f, 0.12f, -0.42f, 0.38f, 0.06f };
        private static readonly float[] OffZ = { 0.32f, -0.26f, -0.26f, -0.26f, 0.24f, 0.24f, 0.04f };
        private static readonly float[] BaseY = { 0.858f, 0.864f, 0.858f, 0.860f, 0.864f, 0.860f, 0.858f };
        private static readonly float[] Yaw = { 15f, 6f, 8f, 90f, -5f, 8f, -6f };
        private static readonly float[] DisplayScale = { 0.255f, 0.35f, 0.37f, 0.28f, 0.335f, 0.24f, 0.175f };
        private static readonly Vector3[] ColliderSize =
        {
            new Vector3(0.32f, 0.14f, 0.32f), new Vector3(0.66f, 0.14f, 0.28f), new Vector3(0.29f, 0.14f, 0.46f),
            new Vector3(0.24f, 0.12f, 0.46f), new Vector3(0.39f, 0.14f, 0.40f), new Vector3(0.32f, 0.20f, 0.32f),
            new Vector3(0.34f, 0.18f, 0.24f)
        };

        [SerializeField] private Vector3 tableCenter;
        [SerializeField] private float surfaceY;
        [SerializeField] private Transform itemRoot;
        [SerializeField] private Transform[] holders = new Transform[7];
        [SerializeField] private HardwareDynamic[] dynamics = new HardwareDynamic[7];
        [SerializeField] private BoxCollider[] colliders = new BoxCollider[7];
        [SerializeField] private int[] shownTier = { -1, -1, -1, -1, -1, -1, -1 };
        [SerializeField] private bool[] picked = new bool[7];
        [SerializeField] private bool interactionEnabled;
        [SerializeField] private int hoveredIndex = -1;
        private int targetIndex = -1;
        public float WorkLightIntensity = 2.85f;

        public Vector3 Center { get { return tableCenter; } }

        public static PartsBenchController Build(Transform parent, Vector3 tableCenter)
        {
            var go = new GameObject("PARTS BENCH // Staging Table");
            go.transform.SetParent(parent, false);
            var bench = go.AddComponent<PartsBenchController>();
            bench.Construct(tableCenter);
            return bench;
        }

        private void Construct(Vector3 center)
        {
            tableCenter = center;
            transform.localPosition = Vector3.zero;
            surfaceY = center.y + 0.0325f + 0.016f;

            Material topMat = Kit.Solid("bench_top", new Color(0.10f, 0.135f, 0.20f), 0.62f, 0.58f);
            Material trimMat = Kit.Solid("bench_trim", new Color(0.28f, 0.36f, 0.48f), 0.84f, 0.72f);
            Material darkMat = Kit.Solid("bench_dark", new Color(0.045f, 0.06f, 0.09f), 0.55f, 0.48f);
            Material matMat = Kit.Solid("bench_antistatic_mat", new Color(0.07f, 0.095f, 0.15f), 0.12f, 0.36f);
            Material cyanMat = Kit.Solid("bench_cyan", new Color(0.08f, 0.16f, 0.21f), 0.3f, 0.65f, UITheme.Cyan, 2.4f);
            Material pinkMat = Kit.Solid("bench_pink", new Color(0.17f, 0.07f, 0.12f), 0.3f, 0.65f, UITheme.Pink, 2.3f);
            Material lampMat = Kit.Solid("bench_lamp_body", new Color(0.13f, 0.17f, 0.24f), 0.82f, 0.62f);
            Material lampGlow = Kit.Solid("bench_lamp_lens", new Color(0.45f, 0.62f, 0.72f), 0.2f, 0.65f, new Color(0.80f, 0.93f, 1f), 2.15f);

            // Table body: a slightly taller rolling service cart sitting right beside the main PC desk.
            var top = Kit.SolidBox(transform, "Bench Top", new Vector3(center.x, center.y, center.z), new Vector3(1.44f, 0.065f, TableDepth), topMat);
            Kit.Box(transform, "Bench Front Edge", new Vector3(center.x, center.y - 0.012f, center.z - TableDepth * 0.5f + 0.012f), new Vector3(1.43f, 0.036f, 0.035f), trimMat);
            Kit.Box(transform, "Bench Back Lip", new Vector3(center.x, center.y + 0.045f, center.z + TableDepth * 0.5f - 0.02f), new Vector3(1.43f, 0.07f, 0.04f), trimMat);
            Kit.Box(transform, "Bench Left Lip", new Vector3(center.x - TableHalfWidth + 0.02f, center.y + 0.036f, center.z), new Vector3(0.04f, 0.05f, TableDepth - 0.04f), trimMat);
            Kit.Box(transform, "Bench Right Lip", new Vector3(center.x + TableHalfWidth - 0.02f, center.y + 0.036f, center.z), new Vector3(0.04f, 0.05f, TableDepth - 0.04f), trimMat);
            float legH = center.y - 0.0325f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float lx = center.x + sx * 0.60f;
                Kit.Box(transform, "Bench Side Frame", new Vector3(lx, legH * 0.5f, center.z), new Vector3(0.075f, legH, 0.82f), topMat);
                Kit.Box(transform, "Bench Frame Trim", new Vector3(lx + sx * 0.041f, legH * 0.56f, center.z - 0.39f), new Vector3(0.016f, legH * 0.62f, 0.024f), trimMat);
                Kit.Box(transform, "Bench Frame Neon", new Vector3(lx, legH * 0.55f, center.z - 0.42f), new Vector3(0.028f, legH * 0.50f, 0.015f), sx < 0 ? cyanMat : pinkMat, null, false);
                Kit.Box(transform, "Bench Foot", new Vector3(lx, 0.035f, center.z), new Vector3(0.12f, 0.07f, 0.90f), darkMat);
                Kit.Box(transform, "Bench Rail", new Vector3(lx, legH - 0.11f, center.z), new Vector3(0.10f, 0.055f, 0.84f), darkMat);
            }
            Kit.Box(transform, "Bench Rear Beam", new Vector3(center.x, legH - 0.09f, center.z + 0.38f), new Vector3(1.25f, 0.055f, 0.05f), trimMat);
            Kit.Box(transform, "Bench Under Light", new Vector3(center.x, center.y - 0.052f, center.z - 0.40f), new Vector3(1.16f, 0.016f, 0.024f), cyanMat, null, false);
            Kit.Box(transform, "Bench Drawer Face", new Vector3(center.x, legH - 0.20f, center.z - 0.36f), new Vector3(0.98f, 0.16f, 0.09f), topMat);
            Kit.Box(transform, "Bench Drawer Handle", new Vector3(center.x, legH - 0.20f, center.z - 0.417f), new Vector3(0.34f, 0.03f, 0.03f), trimMat);

            // Anti-static work mat with coloured corner guides and a lightly glowing pad for every selected part.
            Kit.Box(transform, "Anti-static Mat", new Vector3(center.x, center.y + 0.0325f + 0.008f, center.z), new Vector3(1.30f, 0.016f, 0.86f), matMat, null, false);
            Kit.Box(transform, "Mat Front Guide", new Vector3(center.x, center.y + 0.044f, center.z - 0.415f), new Vector3(1.24f, 0.006f, 0.012f), cyanMat, null, false);
            Kit.Box(transform, "Mat Back Guide", new Vector3(center.x, center.y + 0.044f, center.z + 0.415f), new Vector3(1.24f, 0.006f, 0.012f), pinkMat, null, false);
            Kit.Box(transform, "Mat Left Guide", new Vector3(center.x - 0.64f, center.y + 0.044f, center.z), new Vector3(0.012f, 0.006f, 0.80f), cyanMat, null, false);
            Kit.Box(transform, "Mat Right Guide", new Vector3(center.x + 0.64f, center.y + 0.044f, center.z), new Vector3(0.012f, 0.006f, 0.80f), pinkMat, null, false);
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                PartCategory cat = Catalog.Categories[i];
                Color accent = Catalog.CategoryColor(cat);
                Vector3 padSize;
                switch (cat)
                {
                    case PartCategory.CPU: padSize = new Vector3(0.24f, 0.006f, 0.25f); break;
                    case PartCategory.GPU: padSize = new Vector3(0.66f, 0.006f, 0.23f); break;
                    case PartCategory.RAM: padSize = new Vector3(0.23f, 0.006f, 0.42f); break;
                    case PartCategory.Storage: padSize = new Vector3(0.22f, 0.006f, 0.46f); break;
                    case PartCategory.Cooler: padSize = new Vector3(0.26f, 0.006f, 0.28f); break;
                    case PartCategory.PSU: padSize = new Vector3(0.34f, 0.006f, 0.26f); break;
                    default: padSize = new Vector3(0.36f, 0.006f, 0.40f); break;
                }
                Material padMat = Kit.Solid("bench_pad_" + cat, Color.Lerp(accent, new Color(0.035f, 0.05f, 0.08f), 0.84f), 0.2f, 0.38f, accent, 0.55f);
                Kit.Box(transform, "Staging Pad // " + cat, new Vector3(center.x + OffX[i], center.y + 0.0325f + 0.016f + 0.003f, center.z + OffZ[i]), padSize, padMat, null, false);
            }

            // Desk lamp casting a cool pool of light onto the work area.
            Vector3 lampBase = new Vector3(center.x + 0.64f, center.y + 0.035f, center.z + 0.43f);
            HardwareModels.Coin(transform, "Work Lamp Base", lampBase, 0.13f, 0.026f, lampMat);
            Kit.BarBetween(transform, "Work Lamp Stem", lampBase + Vector3.up * 0.015f, new Vector3(lampBase.x, 1.58f, lampBase.z), 0.028f, lampMat, true);
            Kit.BarBetween(transform, "Work Lamp Arm", new Vector3(lampBase.x, 1.58f, lampBase.z), new Vector3(center.x + 0.17f, 1.83f, center.z + 0.10f), 0.025f, trimMat, true);
            var head = Kit.Node("Work Lamp Head", transform, new Vector3(center.x + 0.17f, 1.83f, center.z + 0.10f), new Vector3(26f, 18f, 0f));
            Kit.Box(head, "Lamp Hood", Vector3.zero, new Vector3(0.27f, 0.07f, 0.17f), lampMat);
            Kit.Box(head, "Lamp Lens", new Vector3(0f, -0.04f, 0f), new Vector3(0.215f, 0.02f, 0.115f), lampGlow, null, false);
            var workLight = Kit.PointLight(transform, "Work Lamp Illumination", new Vector3(center.x + 0.05f, 1.72f, center.z + 0.04f), new Color(0.78f, 0.90f, 1f), WorkLightIntensity, 2.8f);
            workLight.transform.localPosition = new Vector3(center.x + 0.05f, 1.72f, center.z + 0.04f);
            var warmFill = Kit.PointLight(transform, "Work Lamp Warm Spill", new Vector3(center.x - 0.48f, 1.38f, center.z - 0.32f), new Color(1f, 0.72f, 0.56f), 0.80f, 2.4f);

            // Holographic sign hovering over the back rail.
            var sign = Kit.Node("Bench Holo Sign", transform, new Vector3(center.x, 1.27f, center.z + 0.40f), new Vector3(0f, 180f, 0f));
            Kit.GlowQuad(sign, "Sign Halo", new Vector3(0f, 0.015f, -0.045f), new Vector2(1.62f, 0.58f), UITheme.Cyan, 0.16f);
            Kit.WorldText(sign, "Bench Sign Title", "PARTS BENCH  //  待装区", new Vector3(0f, 0.018f, 0f), 0.070f, new Color(0.68f, 0.95f, 1f), TextAnchor.MiddleCenter, true, false, false);
            Kit.WorldText(sign, "Bench Sign Sub", "选中的配件会暂存在这里  ·  DRAG TO ASSEMBLE", new Vector3(0f, -0.052f, 0f), 0.030f, new Color(0.44f, 0.68f, 0.80f), TextAnchor.MiddleCenter, true, false, false);
            Kit.Box(sign, "Sign Rule L", new Vector3(-0.61f, -0.024f, -0.005f), new Vector3(0.36f, 0.008f, 0.008f), cyanMat, null, false);
            Kit.Box(sign, "Sign Rule R", new Vector3(0.61f, -0.024f, -0.005f), new Vector3(0.36f, 0.008f, 0.008f), pinkMat, null, false);

            itemRoot = Kit.Node("Staged Hardware Items", transform);
            RefreshFromState();
        }

        public void RefreshFromState()
        {
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                PartCategory cat = Catalog.Categories[i];
                // A part that already sits in the chassis waiting for its fixing sub-actions is no longer staged here.
                bool shouldShow = GameState.HasSelection(cat) && !GameState.IsInstalled(cat) && !AssemblyActions.IsSeatedPending(cat);
                if (!shouldShow)
                {
                    if (holders[i] != null) holders[i].gameObject.SetActive(false);
                    if (hoveredIndex == i) hoveredIndex = -1;
                    continue;
                }
                int tier = GameState.GetSelectedIndex(cat);
                if (holders[i] == null || shownTier[i] != tier)
                {
                    if (holders[i] != null) Destroy(holders[i].gameObject);
                    BuildSlot(i, cat, tier);
                }
                if (!picked[i]) holders[i].gameObject.SetActive(true);
                if (colliders[i] != null) colliders[i].enabled = interactionEnabled && !picked[i];
            }
        }

        private void BuildSlot(int index, PartCategory cat, int tier)
        {
            Vector3 holderPos = new Vector3(tableCenter.x + OffX[index], BaseY[index], tableCenter.z + OffZ[index]);
            var holder = Kit.Node("Staged Part // " + cat, itemRoot, holderPos, new Vector3(0f, Yaw[index], 0f));
            GameObject modelGo = HardwareModels.InstantiateHardware(cat, tier, holder);
            if (modelGo == null) return;
            Transform model = modelGo.transform;
            model.name = "Lying Model // " + modelGo.name;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            model.localScale = Vector3.one * DisplayScale[index];
            var dyn = modelGo.GetComponent<HardwareDynamic>();
            if (dyn == null) dyn = modelGo.AddComponent<HardwareDynamic>();
            dyn.allowSpin = false;
            dyn.powerRiseSpeed = 1.4f;
            dyn.targetPower = 0.52f;
            dyn.power = 0f;
            dyn.spinLevel = 0f;
            var col = holder.gameObject.AddComponent<BoxCollider>();
            col.size = ColliderSize[index];
            col.center = new Vector3(0f, 0.015f, 0f);
            col.enabled = false;
            var tag = holder.gameObject.AddComponent<BenchPartTag>();
            tag.category = cat;
            holders[index] = holder;
            dynamics[index] = dyn;
            colliders[index] = col;
            shownTier[index] = tier;
            picked[index] = false;
            holder.localScale = Vector3.one;
        }

        /// <summary>Highlights the part the crosshair is resting on: brighter RGB accents and a gentle rise.</summary>
        public void SetHover(PartCategory? category)
        {
            hoveredIndex = category.HasValue ? (int)category.Value : -1;
        }

        /// <summary>PRD FR-16: the part the current build step asks for breathes softly so the player can find it on the bench.</summary>
        public void SetTarget(PartCategory? category)
        {
            targetIndex = category.HasValue ? (int)category.Value : -1;
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                if (holders[i] == null || !holders[i].gameObject.activeSelf) continue;
                bool hov = hoveredIndex == i;
                bool tgt = targetIndex == i;
                float breath = 0.5f + 0.5f * Mathf.Sin(t * 3.4f);
                if (dynamics[i] != null)
                    dynamics[i].targetPower = hov ? 1.0f : (tgt ? 0.70f + 0.26f * breath : 0.52f);
                float targetScale = hov ? 1.075f : (tgt ? 1.025f + 0.022f * breath : 1f);
                holders[i].localScale = Vector3.Lerp(holders[i].localScale, Vector3.one * targetScale, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f));
            }
        }

        public void SetInteractionEnabled(bool enabled)
        {
            interactionEnabled = enabled;
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                if (colliders[i] != null) colliders[i].enabled = enabled && !picked[i] && holders[i] != null && holders[i].gameObject.activeSelf;
            }
        }

        public void SetPicked(PartCategory category, bool isPicked)
        {
            int i = (int)category;
            if (i < 0 || i >= Catalog.Categories.Length) return;
            picked[i] = isPicked;
            if (isPicked && hoveredIndex == i) hoveredIndex = -1;
            if (!isPicked && holders[i] != null) holders[i].localScale = Vector3.one;
            if (holders[i] != null)
            {
                bool show = !isPicked && GameState.HasSelection(category) && !GameState.IsInstalled(category) && !AssemblyActions.IsSeatedPending(category);
                holders[i].gameObject.SetActive(show);
                if (colliders[i] != null) colliders[i].enabled = interactionEnabled && show;
            }
        }

        public void ClearAllPicks()
        {
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                if (picked[i]) SetPicked(Catalog.Categories[i], false);
            }
        }

        public Transform GetHolder(PartCategory category)
        {
            int i = (int)category;
            if (i < 0 || i >= Catalog.Categories.Length) return null;
            return holders[i];
        }

        public float GetDisplayScale(PartCategory category) { return DisplayScale[(int)category]; }

        public Vector3 GetItemModelWorldPosition(PartCategory category)
        {
            var h = GetHolder(category);
            return h != null ? h.position : Vector3.zero;
        }

        public Quaternion GetItemModelWorldRotation(PartCategory category)
        {
            var h = GetHolder(category);
            return h != null ? h.rotation * Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
        }
    }
}
