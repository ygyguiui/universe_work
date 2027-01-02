using System.Collections.Generic;
using UnityEngine;

namespace Starforge
{
    /// <summary>
    /// Detailed, physical-looking replica hardware modeled from the real products' anatomy and proportions:
    /// LGA packages with nickel-plated IHS, triple/dual axial-fan graphics cards with fin stacks and PCIe edge fingers,
    /// DIMMs with gold contacts and heatspreaders, 2.5-inch SATA / M.2 2280 drives, and a populated ATX motherboard.
    /// Everything remains procedural, but uses PCB trace / brushed-metal textures and much more restrained LEDs than the earlier stylized icons.
    /// </summary>
    public static class HardwareModels
    {
        private static readonly Dictionary<string, Material> texMats = new Dictionary<string, Material>();
        private static HardwarePrefabLibrary prefabLibrary;

        private static HardwarePrefabLibrary Library
        {
            get
            {
                if (prefabLibrary == null) prefabLibrary = Resources.Load<HardwarePrefabLibrary>("HardwarePrefabLibrary");
                return prefabLibrary;
            }
        }

        /// <summary>Runtime hardware is created from editable prefab assets, never by rebuilding geometry with this generator.</summary>
        public static GameObject InstantiateHardware(PartCategory category, int tier, Transform parent)
        {
            if (Library == null)
            {
                Debug.LogError("STARFORGE: Assets/Resources/HardwarePrefabLibrary.asset is missing.");
                return null;
            }
            GameObject prefab = Library.GetModel(category, tier);
            if (prefab == null)
            {
                Debug.LogError("STARFORGE: Missing hardware prefab for " + category + " tier " + tier);
                return null;
            }
            GameObject instance = Object.Instantiate(prefab, parent, false);
            instance.name = prefab.name;
            return instance;
        }

        public static GameObject InstantiateCpuTowerCooler(Transform cpuRoot)
        {
            if (Library == null || Library.cpuTowerCooler == null)
            {
                Debug.LogError("STARFORGE: CPU tower cooler prefab is missing from HardwarePrefabLibrary.");
                return null;
            }
            GameObject instance = Object.Instantiate(Library.cpuTowerCooler, cpuRoot, false);
            instance.name = "CPU Cooler // " + Library.cpuTowerCooler.name;
            return instance;
        }

        private static Material TexMat(string key, Texture2D tex, float metallic, float smoothness, Color? tint = null)
        {
            Material m;
            if (texMats.TryGetValue(key, out m) && m != null) return m;
            m = new Material(Kit.StandardShader);
            m.name = key;
            m.mainTexture = tex;
            Color t = tint ?? Color.white;
            m.SetColor("_Color", new Color(t.r * 0.94f, t.g * 0.95f, t.b * 0.97f, 1f));
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Glossiness", smoothness);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            texMats[key] = m;
            return m;
        }

        private static Material PcbDarkMat { get { return TexMat("hw_tex_pcbdark", ProceduralTextures.Pcb("hw_dark", new Color(0.045f, 0.105f, 0.105f), new Color(0.14f, 0.29f, 0.26f), new Color(0.63f, 0.51f, 0.26f), 5), 0.16f, 0.50f); } }
        private static Material PcbGreenMat { get { return TexMat("hw_tex_pcbgreen", ProceduralTextures.Pcb("hw_green", new Color(0.05f, 0.14f, 0.09f), new Color(0.13f, 0.32f, 0.20f), new Color(0.64f, 0.52f, 0.27f), 8), 0.12f, 0.48f); } }
        private static Material PcbBlueMat { get { return TexMat("hw_tex_pcbblue", ProceduralTextures.Pcb("hw_blue", new Color(0.04f, 0.085f, 0.155f), new Color(0.15f, 0.27f, 0.40f), new Color(0.62f, 0.50f, 0.25f), 12), 0.17f, 0.52f); } }
        private static Material BrushedGunmetal { get { return TexMat("hw_tex_gunmetal", ProceduralTextures.Metal("hw_gunmetal", new Color(0.43f, 0.49f, 0.55f), 4, 0.26f), 0.43f, 0.60f); } }
        private static Material BrushedDark { get { return TexMat("hw_tex_brusheddark", ProceduralTextures.Metal("hw_darkmetal", new Color(0.28f, 0.33f, 0.39f), 9, 0.28f), 0.41f, 0.56f); } }
        private static Material BrushedSilver { get { return TexMat("hw_tex_brushsilver", ProceduralTextures.Metal("hw_silver", new Color(0.66f, 0.72f, 0.77f), 7, 0.20f), 0.45f, 0.66f); } }
        private static Material IhsNickel { get { return TexMat("hw_tex_ihs", ProceduralTextures.Metal("hw_ihs", new Color(0.73f, 0.77f, 0.81f), 2, 0.16f), 0.49f, 0.69f); } }
        private static Material IhsBright { get { return TexMat("hw_tex_ihsbright", ProceduralTextures.Metal("hw_ihsb", new Color(0.82f, 0.85f, 0.88f), 6, 0.12f), 0.46f, 0.67f); } }

        private static Material DarkFrame { get { return Kit.Solid("hw_fan_frame", new Color(0.06f, 0.075f, 0.095f), 0.45f, 0.50f); } }
        private static Material Blade { get { return Kit.Solid("hw_fan_blade", new Color(0.095f, 0.115f, 0.14f), 0.22f, 0.46f); } }
        private static Material BladesDark { get { return Kit.Solid("hw_axial_blades", new Color(0.115f, 0.138f, 0.17f), 0.22f, 0.46f); } }
        private static Material Silver { get { return Kit.Solid("hw_brushed_silver", new Color(0.58f, 0.65f, 0.71f), 0.84f, 0.70f); } }
        private static Material BrighterSilver { get { return Kit.Solid("hw_bright_metal", new Color(0.74f, 0.80f, 0.85f), 0.86f, 0.76f); } }
        private static Material Gold { get { return Kit.Solid("hw_gold", new Color(0.88f, 0.62f, 0.25f), 0.86f, 0.72f); } }
        private static Material Copper { get { return Kit.Solid("hw_copper", new Color(0.68f, 0.36f, 0.20f), 0.85f, 0.62f); } }
        private static Material Chip { get { return Kit.Solid("hw_chip_black", new Color(0.030f, 0.040f, 0.052f), 0.18f, 0.46f); } }
        private static Material ChipEpoxy { get { return Kit.Solid("hw_chip_epoxy", new Color(0.055f, 0.067f, 0.076f), 0.12f, 0.40f); } }
        private static Material Gunmetal { get { return Kit.Solid("hw_gunmetal", new Color(0.18f, 0.22f, 0.27f), 0.76f, 0.56f); } }
        private static Material Shroud { get { return Kit.Solid("hw_shroud", new Color(0.09f, 0.11f, 0.14f), 0.45f, 0.49f); } }
        private static Material ShroudPolymer { get { return Kit.Solid("hw_shroud_polymer", new Color(0.065f, 0.078f, 0.095f), 0.22f, 0.44f); } }
        private static Material Rubber { get { return Kit.Solid("hw_rubber", new Color(0.018f, 0.022f, 0.029f), 0.05f, 0.30f); } }
        private static Material SolderMaskBlack { get { return Kit.Solid("hw_solder_mask_edge", new Color(0.045f, 0.065f, 0.06f), 0.10f, 0.45f); } }
        private static Material Ceramic { get { return Kit.Solid("hw_capacitor_ceramic", new Color(0.42f, 0.33f, 0.23f), 0.12f, 0.35f); } }
        private static Material LabelPaper { get { return Kit.Solid("hw_label_sticker", new Color(0.045f, 0.065f, 0.095f), 0.05f, 0.34f); } }
        private static Material ThermalPad { get { return Kit.Solid("hw_thermal_pad", new Color(0.18f, 0.25f, 0.31f), 0.08f, 0.28f); } }
        private static Material DarkText { get { return Kit.Solid("hw_etched_text", new Color(0.16f, 0.19f, 0.22f), 0.22f, 0.36f); } }
        private static Material WhitePrint { get { return Kit.Solid("hw_white_silkscreen", new Color(0.72f, 0.77f, 0.80f), 0.08f, 0.34f); } }
        private static Material BlackPcb { get { return Kit.Solid("hw_soldermask_black", new Color(0.028f, 0.038f, 0.050f), 0.10f, 0.44f); } }
        private static Material RamArmor { get { return BrushedGunmetal; } }

        public static GameObject Coin(Transform parent, string name, Vector3 localPos, float diameter, float thickness, Material mat, bool castShadows = false)
        {
            return Kit.Cylinder(parent, name, localPos, new Vector3(diameter, thickness * 0.5f, diameter), mat, new Vector3(90f, 0f, 0f), castShadows);
        }

        private static void Screw(Transform parent, string name, Vector3 pos, float diameter, Material mat)
        {
            Coin(parent, name, pos, diameter, diameter * 0.28f, mat);
            Coin(parent, name + " Socket", pos + new Vector3(0f, 0f, diameter * 0.15f), diameter * 0.48f, diameter * 0.06f, Rubber);
        }

        private static void SolderPads(Transform parent, int count, float x0, float dx, float y, float w, float h, Material mat)
        {
            for (int i = 0; i < count; i++)
                Kit.Box(parent, "SMD Contact", new Vector3(x0 + i * dx, y, 0.038f), new Vector3(w, h, 0.014f), mat, null, false);
        }

        /// <summary>Original case-fan builder (used on the chassis front, still procedural RGB hardware).</summary>
        public static Material BuildFan(Transform parent, Vector3 localPos, float radius, Color accent, HardwareDynamic dyn, float speed, Material reuseAccent = null, Vector3? euler = null)
        {
            var root = Kit.Node("RGB Fan", parent, localPos, euler ?? Vector3.zero);
            var accentMat = reuseAccent ?? dyn.AddEmissive("Fan Halo", accent, 2.8f);
            Kit.Torus(root, "Frame", Vector3.zero, radius * 0.88f, radius * 0.115f, DarkFrame, null, 36, 8);
            Kit.Torus(root, "RGB Halo", new Vector3(0f, 0f, 0.015f), radius * 0.74f, radius * 0.045f, accentMat, null, 36, 6);
            var rotor = Kit.Node("Rotor", root, new Vector3(0f, 0f, 0.018f));
            for (int i = 0; i < 9; i++)
            {
                var pivot = Kit.Node("Blade " + (i + 1), rotor, Vector3.zero, new Vector3(0f, 0f, i * 360f / 9f));
                Kit.Box(pivot, "Blade", new Vector3(radius * 0.42f, 0f, 0f), new Vector3(radius * 0.52f, radius * 0.115f, 0.014f), Blade, new Vector3(32f, 0f, 22f), false);
            }
            Coin(rotor, "Hub", new Vector3(0f, 0f, 0.012f), radius * 0.54f, radius * 0.08f, Gunmetal);
            Coin(rotor, "Hub Cap", new Vector3(0f, 0f, 0.027f), radius * 0.18f, 0.015f, accentMat);
            dyn.RegisterRotor(rotor, speed);
            return accentMat;
        }

        /// <summary>Realistic axial graphics-card fan: 11 pitched blades, motor hub, stator struts and dark machined rim. No neon rings here.</summary>
        private static void BuildAxialFan(Transform fanParent, Vector3 localPos, float radius, HardwareDynamic dyn, float speed, Material bladeMat, Material hubMat)
        {
            var fan = Kit.Node("Axial Fan", fanParent, localPos);
            // Outer housing lip and bore.
            Kit.Torus(fan, "Housing Lip", Vector3.zero, radius * 0.955f, radius * 0.055f, hubMat, null, 48, 8);
            Kit.Torus(fan, "Machined Outer Ring", new Vector3(0f, 0f, 0.007f), radius * 0.965f, radius * 0.013f, BrushedGunmetal, null, 48, 6);
            Kit.Torus(fan, "Bore Shadow", new Vector3(0f, 0f, -0.003f), radius * 0.895f, radius * 0.018f, Rubber, null, 48, 6);
            // Stator struts behind the rotor.
            for (int i = 0; i < 4; i++)
            {
                var stator = Kit.Node("Stator Strut", fan, new Vector3(0f, 0f, -0.008f), new Vector3(0f, 0f, 34f + i * 90f));
                Kit.Box(stator, "Strut", new Vector3(radius * 0.53f, 0f, 0f), new Vector3(radius * 0.78f, radius * 0.090f, 0.012f), hubMat, null, false);
            }
            var rotor = Kit.Node("Rotor", fan, new Vector3(0f, 0f, 0.020f));
            int blades = 11;
            for (int i = 0; i < blades; i++)
            {
                var pivot = Kit.Node("Blade " + (i + 1), rotor, Vector3.zero, new Vector3(0f, 0f, i * 360f / blades));
                // Three progressively narrower, twisted segments approximate a swept impeller blade.
                Kit.Box(pivot, "Blade Root", new Vector3(radius * 0.43f, 0f, 0f), new Vector3(radius * 0.34f, radius * 0.155f, 0.010f), bladeMat, new Vector3(38f, 0f, 17f), false);
                Kit.Box(pivot, "Blade Mid", new Vector3(radius * 0.65f, 0.012f, 0.003f), new Vector3(radius * 0.31f, radius * 0.140f, 0.009f), bladeMat, new Vector3(34f, 0f, 25f), false);
                Kit.Box(pivot, "Blade Tip", new Vector3(radius * 0.825f, 0.026f, 0.006f), new Vector3(radius * 0.20f, radius * 0.105f, 0.008f), bladeMat, new Vector3(29f, 0f, 32f), false);
            }
            Coin(rotor, "Motor Hub", new Vector3(0f, 0f, 0.006f), radius * 0.52f, 0.055f, hubMat);
            Coin(rotor, "Hub Collar", new Vector3(0f, 0f, 0.023f), radius * 0.455f, 0.022f, DarkFrame);
            Coin(rotor, "Hub Cap", new Vector3(0f, 0f, 0.038f), radius * 0.34f, 0.012f, BrushedGunmetal);
            Coin(rotor, "Hub Emblem", new Vector3(0f, 0f, 0.047f), radius * 0.105f, 0.005f, Silver);
            dyn.RegisterRotor(rotor, speed);
        }

        public static GameObject BuildShowcase(PartCategory category, Transform parent, Vector3 localPos, float scale, Vector3 euler, int tier = 1)
        {
            var root = Kit.Node("Holo Model // " + category, parent, localPos, euler);
            root.localScale = Vector3.one * scale;
            var dyn = root.gameObject.AddComponent<HardwareDynamic>();
            BuildModel(category, root, tier, dyn, true, true);
            return root.gameObject;
        }

        public static GameObject BuildModel(PartCategory category, Transform root, int tier, HardwareDynamic dyn, bool addGlow, bool addBrand = true)
        {
            Color accent = Catalog.CategoryColor(category);
            switch (category)
            {
                case PartCategory.CPU: BuildCpu(root, accent, tier, dyn, addGlow); break;
                case PartCategory.GPU: BuildGpu(root, accent, tier, dyn, addGlow, addBrand); break;
                case PartCategory.RAM: BuildRam(root, accent, tier, dyn, addGlow, addBrand); break;
                case PartCategory.Storage: BuildStorage(root, accent, tier, dyn, addGlow, addBrand); break;
                case PartCategory.Motherboard: BuildMotherboard(root, accent, tier, dyn, addGlow, addBrand); break;
                case PartCategory.Cooler: BuildCooler(root, accent, tier, dyn, addGlow, addBrand); break;
                default: BuildPsu(root, accent, tier, dyn, addGlow, addBrand); break;
            }
            return root.gameObject;
        }

        // ───────────────────────────── CPU: LGA-1700 package with nickel-plated IHS ─────────────────────────────
        private static void BuildCpu(Transform root, Color accent, int tier, HardwareDynamic dyn, bool addGlow)
        {
            if (addGlow) Kit.GlowQuad(root, "Holo Aura", new Vector3(0f, 0f, -0.085f), new Vector2(1.60f, 1.65f), accent, 0.22f);
            float iw = tier == 0 ? 0.555f : (tier == 1 ? 0.605f : 0.635f);
            float ih = tier == 0 ? 0.635f : (tier == 1 ? 0.69f : 0.715f);

            // FR-4 substrate with green/dark solder mask and gold land pattern showing on the LGA underside.
            Kit.Box(root, "LGA-1700 FR4 Substrate", new Vector3(0f, 0f, 0f), new Vector3(0.89f, 0.95f, 0.040f), PcbGreenMat);
            Kit.Box(root, "Solder Mask Rim", new Vector3(0f, 0f, 0.022f), new Vector3(0.862f, 0.922f, 0.010f), SolderMaskBlack);
            Kit.Box(root, "Gold Land Array Backside", new Vector3(0f, 0f, -0.025f), new Vector3(0.785f, 0.845f, 0.012f), Gold, null, false);
            for (int i = 0; i < 7; i++)
                Kit.Box(root, "Land Grid Key", new Vector3(-0.24f + i * 0.08f, 0f, -0.033f), new Vector3(0.012f, 0.72f, 0.006f), SolderMaskBlack, null, false);

            // Decoupling MLCCs around the perimeter on the package top; these are visible close up on the bench.
            for (int i = 0; i < 9; i++)
            {
                float x = -0.30f + i * 0.075f;
                if (i != 4)
                {
                    Kit.Box(root, "MLCC North " + i, new Vector3(x, 0.432f, 0.034f), new Vector3(0.046f, 0.032f, 0.028f), i % 3 == 0 ? Ceramic : ChipEpoxy, null, false);
                    Kit.Box(root, "MLCC North Pad", new Vector3(x, 0.432f, 0.023f), new Vector3(0.054f, 0.040f, 0.006f), Gold, null, false);
                    Kit.Box(root, "MLCC South " + i, new Vector3(x, -0.432f, 0.034f), new Vector3(0.046f, 0.032f, 0.028f), i % 3 == 0 ? Ceramic : ChipEpoxy, null, false);
                    Kit.Box(root, "MLCC South Pad", new Vector3(x, -0.432f, 0.023f), new Vector3(0.054f, 0.040f, 0.006f), Gold, null, false);
                }
            }
            for (int s = 0; s < 2; s++)
            {
                float x = s == 0 ? -0.416f : 0.416f;
                for (int j = 0; j < 4; j++)
                    Kit.Box(root, "MLCC Side", new Vector3(x, -0.22f + j * 0.145f, 0.034f), new Vector3(0.028f, 0.046f, 0.026f), j % 2 == 0 ? Ceramic : ChipEpoxy, null, false);
            }

            // CPU package: solder seal, nickel-plated IHS flange and the stepped mirror crown.
            Kit.Box(root, "IHS Solder Sealant", new Vector3(0f, 0f, 0.055f), new Vector3(iw + 0.070f, ih + 0.070f, 0.040f), DarkFrame);
            Kit.Box(root, "Nickel Plated IHS Base", new Vector3(0f, 0f, 0.096f), new Vector3(iw + 0.028f, ih + 0.028f, 0.060f), IhsNickel);
            Kit.Box(root, "IHS Bevel Shoulder", new Vector3(0f, 0f, 0.134f), new Vector3(iw, ih, 0.028f), IhsNickel);
            Kit.Box(root, "IHS Flat Crown", new Vector3(0f, 0f, 0.153f), new Vector3(iw - 0.058f, ih - 0.062f, 0.016f), IhsBright);
            // Tiny specularly distinct strips on the longitudinal brushed crown.
            Kit.Box(root, "IHS Machined Lower Step", new Vector3(0f, -ih * 0.5f + 0.032f, 0.129f), new Vector3(iw * 0.73f, 0.024f, 0.020f), BrushedSilver, null, false);
            Kit.Box(root, "IHS Machined Upper Step", new Vector3(0f, ih * 0.5f - 0.032f, 0.129f), new Vector3(iw * 0.73f, 0.024f, 0.020f), BrushedSilver, null, false);

            string brandLine = tier == 0 ? "intel  CORE i5" : (tier == 1 ? "intel  CORE i7" : "intel  CORE i9");
            string modelLine = tier == 0 ? "i5-13600K" : (tier == 1 ? "i7-14700K" : "i9-14900K");
            string codeLine = tier == 0 ? "3.50 GHz BASE" : (tier == 1 ? "3.40 GHz BASE" : "3.20 GHz BASE");
            float z = 0.165f;
            Kit.WorldText(root, "IHS Brand Etch", brandLine, new Vector3(0f, ih * 0.215f, z), 0.069f, DarkText.color, TextAnchor.MiddleCenter, true, false, false);
            Kit.WorldText(root, "IHS Model Etch", modelLine, new Vector3(0f, ih * 0.085f, z), 0.060f, DarkText.color, TextAnchor.MiddleCenter, true, false, false);
            Kit.WorldText(root, "IHS S-Spec Etch", codeLine, new Vector3(-0.018f, -ih * 0.095f, z), 0.036f, DarkText.color, TextAnchor.MiddleCenter, true, false, false);
            Kit.WorldText(root, "IHS Origin Etch", "MADE IN MALAYSIA", new Vector3(0f, -ih * 0.215f, z), 0.030f, DarkText.color, TextAnchor.MiddleCenter, true, false, false);
            Kit.WorldText(root, "IHS Voltage Etch", "VCORE  1.25V", new Vector3(0f, -ih * 0.30f, z), 0.026f, DarkText.color, TextAnchor.MiddleCenter, true, false, false);
            // A tiny 2D matrix mark and Pin-1 indicator.
            for (int i = 0; i < 9; i++)
                if ((i * 7 + tier) % 3 != 0)
                    Kit.Box(root, "2D Mark", new Vector3(iw * 0.30f + (i % 3) * 0.014f, -ih * 0.20f + (i / 3) * 0.014f, z), new Vector3(0.011f, 0.011f, 0.003f), DarkText, null, false);
            Kit.Box(root, "Pin 1 Triangle", new Vector3(-iw * 0.415f, -ih * 0.39f, 0.128f), new Vector3(0.030f, 0.030f, 0.008f), Gold, new Vector3(0f, 0f, 45f), false);
        }

        // ───────────────────────────── GPU: dual/triple axial fan card with fins, backplate, bracket ─────────────────────────────
        private static void BuildGpu(Transform root, Color accent, int tier, HardwareDynamic dyn, bool addGlow, bool addBrand)
        {
            float width = tier == 0 ? 1.63f : (tier == 1 ? 1.77f : 1.85f);
            int fanCount = tier == 0 ? 2 : 3;
            float fanRadius = tier == 0 ? 0.215f : (tier == 1 ? 0.207f : 0.215f);
            if (addGlow) Kit.GlowQuad(root, "Holo Aura", new Vector3(0f, 0f, -0.105f), new Vector2(width * 1.20f, 1.13f), accent, 0.21f);

            Material shroudBase = tier == 0 ? ShroudPolymer : (tier == 1 ? Shroud : ShroudPolymer);
            Material trim = tier == 0 ? Gunmetal : BrushedGunmetal;
            Material accentTrim = tier == 2 ? BrushedSilver : BrushedDark;

            // PCB, backplate and gold PCIe x16 edge connector.
            Kit.Box(root, "PCIe PCB", new Vector3(-0.008f, 0.008f, -0.004f), new Vector3(width - 0.085f, 0.575f, 0.032f), PcbDarkMat);
            Kit.Box(root, "Brushed Aluminium Backplate", new Vector3(0f, 0.005f, -0.036f), new Vector3(width - 0.022f, 0.525f, 0.038f), BrushedDark);
            Kit.Box(root, "Backplate Inset Slot A", new Vector3(-width * 0.26f, 0.12f, -0.058f), new Vector3(width * 0.28f, 0.025f, 0.007f), Rubber, null, false);
            Kit.Box(root, "Backplate Inset Slot B", new Vector3(-width * 0.26f, 0.07f, -0.058f), new Vector3(width * 0.28f, 0.025f, 0.007f), Rubber, null, false);
            float edgeX = -width * 0.09f;
            Kit.Box(root, "PCIe Gold Edge Contacts", new Vector3(edgeX, -0.286f, 0f), new Vector3(0.54f, 0.039f, 0.035f), Gold, null, false);
            for (int g = 0; g < 24; g++)
                Kit.Box(root, "Gold Finger Separation", new Vector3(edgeX - 0.255f + g * 0.0222f, -0.287f, 0.019f), new Vector3(0.0065f, 0.041f, 0.006f), Rubber, null, false);
            Kit.Box(root, "PCIe Key Notch", new Vector3(edgeX + 0.034f, -0.287f, 0f), new Vector3(0.022f, 0.048f, 0.038f), Rubber, null, false);
            // Steel rear I/O bracket with mounting tab and screw hole.
            Kit.Box(root, "Steel PCIe IO Bracket", new Vector3(-width * 0.5f - 0.002f, 0.005f, 0.050f), new Vector3(0.024f, 0.500f, 0.090f), BrushedSilver);
            Kit.Box(root, "Bracket Top Mounting Tab", new Vector3(-width * 0.5f + 0.026f, 0.265f, 0.048f), new Vector3(0.080f, 0.030f, 0.084f), BrushedSilver);
            Screw(root, "Bracket Screw", new Vector3(-width * 0.5f + 0.048f, 0.265f, 0.093f), 0.030f, BrushedDark);
            for (int p = 0; p < 3; p++)
                Kit.Box(root, "Display Output Port", new Vector3(-width * 0.5f - 0.016f, 0.115f - p * 0.073f, 0.053f), new Vector3(0.008f, 0.048f, 0.054f), Rubber, null, false);

            // Main plastic/metal shroud with layered front fascia.
            Kit.Box(root, "Shroud Base Chassis", new Vector3(0f, 0f, 0.070f), new Vector3(width, 0.498f, 0.078f), shroudBase);
            Kit.Box(root, "Shroud Front Fascia", new Vector3(0f, 0f, 0.114f), new Vector3(width - 0.022f, 0.476f, 0.018f), shroudBase);
            // Top and bottom machined trim strips.
            Kit.Box(root, "Top Fascia Trim", new Vector3(0f, 0.222f, 0.127f), new Vector3(width - 0.090f, 0.030f, 0.022f), trim);
            Kit.Box(root, "Bottom Fascia Trim", new Vector3(0f, -0.224f, 0.127f), new Vector3(width - 0.135f, 0.020f, 0.022f), accentTrim);
            // Angled shoulder plates in the corners for a sculpted metal shroud silhouette.
            Kit.Box(root, "Left Shoulder Armor", new Vector3(-width * 0.385f, 0.178f, 0.129f), new Vector3(width * 0.20f, 0.048f, 0.020f), accentTrim, new Vector3(0f, 0f, 26f), false);
            Kit.Box(root, "Right Shoulder Armor", new Vector3(width * 0.385f, 0.178f, 0.129f), new Vector3(width * 0.20f, 0.048f, 0.020f), accentTrim, new Vector3(0f, 0f, -26f), false);
            Kit.Box(root, "Left Lower Armor", new Vector3(-width * 0.402f, -0.193f, 0.129f), new Vector3(width * 0.15f, 0.032f, 0.019f), trim, new Vector3(0f, 0f, -24f), false);
            Kit.Box(root, "Right Lower Armor", new Vector3(width * 0.402f, -0.193f, 0.129f), new Vector3(width * 0.15f, 0.032f, 0.019f), trim, new Vector3(0f, 0f, 24f), false);
            // Structural bridge between the fans.
            if (fanCount == 2)
            {
                Kit.Box(root, "Center Shroud Bridge", new Vector3(0f, 0f, 0.128f), new Vector3(0.056f, 0.390f, 0.022f), accentTrim);
                Kit.Box(root, "Bridge Accent Groove", new Vector3(0f, 0f, 0.141f), new Vector3(0.012f, 0.320f, 0.008f), Rubber, null, false);
            }
            else
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Kit.Box(root, "Fan Gap Bridge", new Vector3(s * width * 0.165f, 0f, 0.128f), new Vector3(0.030f, 0.365f, 0.020f), accentTrim);
                    Kit.Box(root, "Fan Gap Groove", new Vector3(s * width * 0.165f, 0f, 0.141f), new Vector3(0.009f, 0.285f, 0.007f), Rubber, null, false);
                }
            }

            // Exposed aluminium heatsink fins along the top edge and a copper cold-plate strip.
            Material finMat = tier == 0 ? Gunmetal : BrushedGunmetal;
            int fins = 26;
            for (int f = 0; f < fins; f++)
            {
                float fx = -width * 0.445f + f * (width * 0.89f / (fins - 1));
                Kit.Box(root, "Heatsink Fin Top", new Vector3(fx, 0.251f, 0.070f), new Vector3(0.021f, 0.036f, 0.088f), finMat, null, false);
            }
            Kit.Box(root, "Copper Cold Plate Strip", new Vector3(0f, 0.246f, 0.118f), new Vector3(width * 0.55f, 0.014f, 0.014f), Copper, null, false);

            // Axial fans.
            for (int i = 0; i < fanCount; i++)
            {
                float cx = fanCount == 2 ? (i == 0 ? -width * 0.218f : width * 0.218f) : (i - 1) * width * 0.318f;
                BuildAxialFan(root, new Vector3(cx, -0.010f, 0.124f), fanRadius, dyn, (i % 2 == 0 ? 1f : -1f) * (tier == 2 ? 690f : 620f), BladesDark, tier == 2 ? Gunmetal : ShroudPolymer);
                // Four countersunk shroud fasteners around each fan.
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        Coin(root, "Shroud Fastener", new Vector3(cx + sx * fanRadius * 0.89f, -0.010f + sy * fanRadius * 0.89f, 0.128f), 0.022f, 0.010f, BrushedGunmetal);
            }

            // Restrained frosted LED bar on the top edge only; a single tiny status LED on the shroud corner.
            var stripMat = dyn.AddEmissive("GPU Frosted Light Bar", Color.Lerp(accent, Color.white, 0.25f), 1.15f + tier * 0.12f);
            Kit.Box(root, "Frosted Light Bar Recess", new Vector3(width * 0.26f, 0.219f, 0.141f), new Vector3(width * 0.34f + 0.028f, 0.019f, 0.012f), Rubber, null, false);
            Kit.Box(root, "Frosted Light Bar", new Vector3(width * 0.26f, 0.219f, 0.145f), new Vector3(width * 0.34f, 0.010f, 0.012f), stripMat, null, false);
            var ledMat = dyn.AddEmissive("GPU Status LED", Color.Lerp(accent, Color.white, 0.35f), 0.95f);
            Kit.Box(root, "Shroud Status LED", new Vector3(-width * 0.438f, -0.207f, 0.130f), new Vector3(0.025f, 0.009f, 0.010f), ledMat, null, false);

            // Power connector (12V-2x6 on flagship, 8-pin EPS/PCIe style on lower tiers), facing along the card top edge.
            bool flagship = tier == 2;
            float px = width * 0.315f;
            Kit.Box(root, "Aux Power Socket Housing", new Vector3(px, 0.260f, 0.060f), new Vector3(flagship ? 0.188f : 0.205f, 0.062f, 0.110f), Rubber);
            Kit.Box(root, "Aux Power Socket Collar", new Vector3(px, 0.278f, 0.060f), new Vector3(flagship ? 0.200f : 0.222f, 0.016f, 0.116f), DarkFrame, null, false);
            int pins = flagship ? 12 : 8;
            for (int p = 0; p < pins; p++)
            {
                float pinX = px + (p - (pins - 1) * 0.5f) * (flagship ? 0.0135f : 0.0185f);
                Kit.Box(root, "Aux Power Gold Pin", new Vector3(pinX, 0.258f, 0.116f), new Vector3(0.0065f, 0.014f, 0.010f), Gold, null, false);
            }
            Kit.Box(root, "Power Latch", new Vector3(px, 0.232f, 0.114f), new Vector3(flagship ? 0.070f : 0.085f, 0.015f, 0.020f), DarkFrame, null, false);

            if (addBrand)
            {
                string mark = tier == 0 ? "GEFORCE RTX 2060" : (tier == 1 ? "GEFORCE RTX 3080" : "GEFORCE RTX 4090");
                Kit.WorldText(root, "GPU Shroud Model Print", mark, new Vector3(-width * 0.445f, 0.205f, 0.138f), 0.042f, new Color(0.84f, 0.88f, 0.92f), TextAnchor.MiddleLeft, true, false, true);
                Kit.WorldText(root, "GPU VRAM Print", tier == 0 ? "6GB GDDR6" : (tier == 1 ? "10GB GDDR6X" : "24GB GDDR6X"), new Vector3(width * 0.435f, -0.208f, 0.139f), 0.030f, new Color(0.78f, 0.84f, 0.89f), TextAnchor.MiddleRight, true, false, true);
            }
        }

        // ───────────────────────────── RAM: two DIMMs, gold fingers, ICs, aluminium heatspreaders ─────────────────────────────
        private static void BuildRam(Transform root, Color accent, int tier, HardwareDynamic dyn, bool addGlow, bool addBrand)
        {
            if (addGlow) Kit.GlowQuad(root, "Holo Aura", new Vector3(0f, 0f, -0.09f), new Vector2(1.43f, 1.74f), accent, 0.20f);
            float height = 1.04f + tier * 0.025f;
            Color textLight = new Color(0.86f, 0.91f, 0.95f);
            Material armorMain = tier == 0 ? BrushedDark : (tier == 1 ? BrushedGunmetal : BrushedSilver);
            Material armorFace = tier == 0 ? Gunmetal : (tier == 1 ? BrushedDark : BrushedSilver);
            Material armorTrim = tier == 0 ? BrushedDark : (tier == 1 ? BrushedGunmetal : BrushedGunmetal);
            for (int stick = 0; stick < 2; stick++)
            {
                float x = stick == 0 ? -0.19f : 0.19f;
                var s = Kit.Node("DIMM " + (stick + 1), root, new Vector3(x, 0f, 0f));
                // PCB and golden edge contacts.
                Kit.Box(s, "DIMM PCB", new Vector3(0f, -0.002f, 0f), new Vector3(0.183f, height - 0.025f, 0.034f), tier == 0 ? PcbGreenMat : PcbDarkMat);
                for (int g = 0; g < 20; g++)
                {
                    if (g == 9) continue; // key notch
                    float gx = -0.078f + g * 0.0082f;
                    Kit.Box(s, "Gold Contact Finger", new Vector3(gx, -height * 0.5f + 0.014f, 0f), new Vector3(0.0057f, 0.027f, 0.039f), Gold, null, false);
                }
                Kit.Box(s, "DIMM Key Notch", new Vector3(-0.0042f, -height * 0.5f + 0.014f, 0.021f), new Vector3(0.010f, 0.031f, 0.012f), Rubber, null, false);
                // Memory ICs on the reverse side.
                for (int c = 0; c < 4; c++)
                {
                    Kit.Box(s, "DRAM IC Back " + c, new Vector3(0f, -0.285f + c * 0.165f, -0.025f), new Vector3(0.112f, 0.105f, 0.024f), Chip, null, false);
                    Kit.Box(s, "DRAM IC Back Pin1 " + c, new Vector3(-0.045f, -0.285f + c * 0.165f - 0.040f, -0.038f), new Vector3(0.012f, 0.012f, 0.004f), BrushedGunmetal, null, false);
                }
                // A few exposed SMD parts in the narrow strip below the heatspreader.
                for (int c = 0; c < 7; c++)
                    Kit.Box(s, "DIMM Decoupling Cap", new Vector3(-0.063f + c * 0.021f, -height * 0.5f + 0.041f, 0.019f), new Vector3(0.012f, 0.022f, 0.015f), c % 3 == 0 ? Ceramic : ChipEpoxy, null, false);

                float armorH = height - 0.165f;
                float armorY = -0.045f;
                // Clamshell aluminium heatspreader, back plate and front plate with stepped shoulders.
                Kit.Box(s, "Heatspreader Back Clamshell", new Vector3(0f, armorY, -0.027f), new Vector3(0.200f, armorH, 0.032f), armorMain);
                Kit.Box(s, "Heatspreader Main", new Vector3(0f, armorY, 0.016f), new Vector3(0.205f, armorH, 0.052f), armorMain);
                Kit.Box(s, "Heatspreader Face Plate", new Vector3(0f, armorY, 0.045f), new Vector3(0.176f, armorH - 0.060f, 0.022f), armorFace);
                Kit.Box(s, "Left Bevel Rail", new Vector3(-0.097f, armorY, 0.044f), new Vector3(0.012f, armorH - 0.026f, 0.030f), armorTrim, null, false);
                Kit.Box(s, "Right Bevel Rail", new Vector3(0.097f, armorY, 0.044f), new Vector3(0.012f, armorH - 0.026f, 0.030f), armorTrim, null, false);
                // Angled machined fins in the upper third.
                for (int k = 0; k < 4; k++)
                {
                    float fx = -0.060f + k * 0.040f;
                    Kit.Box(s, "Heatspreader Machined Fin", new Vector3(fx, armorY + armorH * 0.29f, 0.058f), new Vector3(0.019f, armorH * 0.38f, 0.017f), armorTrim, new Vector3(0f, 0f, k % 2 == 0 ? 5f : -5f), false);
                }
                Kit.Box(s, "Lower Skirt Highlight", new Vector3(0f, armorY - armorH * 0.455f, 0.058f), new Vector3(0.166f, 0.022f, 0.014f), armorTrim, null, false);

                if (tier == 0)
                {
                    Kit.Box(s, "VORTEX Top Trim", new Vector3(0f, height * 0.405f, 0.018f), new Vector3(0.207f, 0.040f, 0.072f), Gunmetal);
                    Kit.Box(s, "VORTEX Top Trim Inlay", new Vector3(0f, height * 0.405f, 0.058f), new Vector3(0.168f, 0.012f, 0.012f), accentTrimSolid(accent));
                }
                else
                {
                    Color rgbCol = Color.Lerp(accent, Color.white, 0.22f);
                    var rgbMat = dyn.AddEmissive("RAM Frosted RGB Diffuser", rgbCol, 1.55f + tier * 0.15f);
                    var coreMat = dyn.AddEmissive("RAM RGB Core Light", Color.Lerp(accent, Color.white, 0.55f), 0.52f + tier * 0.07f);
                    float barY = height * 0.5f - 0.058f;
                    Kit.Box(s, "RGB Diffuser Housing", new Vector3(0f, barY, 0.034f), new Vector3(0.207f, 0.086f, 0.060f), Rubber, null, false);
                    Kit.Box(s, "Frosted RGB Diffuser Bar", new Vector3(0f, barY, 0.047f), new Vector3(0.192f, 0.068f, 0.056f), rgbMat, null, false);
                    Kit.Box(s, "RGB Core Ribbon", new Vector3(0f, barY, 0.075f), new Vector3(0.164f, 0.016f, 0.010f), coreMat, null, false);
                    Kit.Box(s, "RGB Top Bezel", new Vector3(0f, barY + 0.046f, 0.041f), new Vector3(0.208f, 0.012f, 0.070f), armorTrim, null, false);
                    Kit.Box(s, "RGB Lower Bezel", new Vector3(0f, barY - 0.046f, 0.045f), new Vector3(0.200f, 0.011f, 0.062f), armorTrim, null, false);
                }

                if (addBrand)
                {
                    string brand = tier == 0 ? "CORSAIR" : (tier == 1 ? "KLEVV" : "T-FORCE");
                    string spec = tier == 0 ? "DDR4-3200  CL16" : (tier == 1 ? "DDR5-6000  CL30" : "DDR5-6400  CL34");
                    string capacity = tier == 0 ? "8GB 1Rx8  UDIMM" : (tier == 1 ? "16GB 1Rx8  UDIMM" : "32GB 2Rx8  UDIMM");
                    Color ink = tier == 2 ? new Color(0.12f, 0.16f, 0.20f) : textLight;
                    Kit.WorldText(s, "RAM Heatspreader Brand", brand, new Vector3(0f, -height * 0.015f, 0.059f), 0.068f, ink, TextAnchor.MiddleCenter, true, false, true);
                    Kit.Box(s, "RAM Label Rule", new Vector3(0f, -height * 0.093f, 0.058f), new Vector3(0.124f, 0.006f, 0.004f), tier == 2 ? Gunmetal : accentTrimSolid(Color.Lerp(accent, Color.white, 0.28f)), null, false);
                    Kit.WorldText(s, "RAM Speed Print", spec, new Vector3(0f, -height * 0.155f, 0.059f), 0.033f, ink, TextAnchor.MiddleCenter, true, false, false);
                    Kit.WorldText(s, "RAM Capacity Print", capacity, new Vector3(0f, -height * 0.225f, 0.059f), 0.027f, ink, TextAnchor.MiddleCenter, true, false, false);
                    Kit.WorldText(s, "RAM Compliance Print", "XMP 3.0  //  INTEL Z790", new Vector3(0f, -height * 0.315f, 0.059f), 0.023f, ink, TextAnchor.MiddleCenter, true, false, false);
                    // Compact serial / barcode block at the bottom of the label.
                    for (int b = 0; b < 13; b++)
                    {
                        float bw = 0.004f + ((b * 5 + tier) % 3) * 0.003f;
                        Kit.Box(s, "RAM Barcode Bar", new Vector3(-0.042f + b * 0.007f, -height * 0.385f, 0.058f), new Vector3(bw, 0.032f, 0.004f), tier == 2 ? DarkText : WhitePrint, null, false);
                    }
                }
            }
        }

        private static Material accentTrimSolid(Color accent)
        {
            return Kit.Solid("hw_accent_trim_" + ColorUtility.ToHtmlStringRGB(accent), Color.Lerp(accent, new Color(0.42f, 0.45f, 0.50f), 0.55f), 0.52f, 0.52f);
        }

        // ───────────────────────────── Storage: 2.5" SATA SSD or M.2 2280 NVMe ─────────────────────────────
        private static void BuildStorage(Transform root, Color accent, int tier, HardwareDynamic dyn, bool addGlow, bool addBrand)
        {
            if (tier == 0)
            {
                if (addGlow) Kit.GlowQuad(root, "Holo Aura", new Vector3(0f, 0f, -0.075f), new Vector2(1.42f, 1.18f), accent, 0.20f);
                // 2.5-inch, 7mm aluminium unibody with chamfered lid, real label and SATA connector.
                Kit.Box(root, "2.5in Aluminium Unibody", new Vector3(0f, 0.005f, 0f), new Vector3(0.90f, 0.68f, 0.074f), BrushedGunmetal);
                Kit.Box(root, "Lid Machined Bevel", new Vector3(0f, 0.006f, 0.040f), new Vector3(0.862f, 0.642f, 0.022f), BrushedSilver);
                Kit.Box(root, "Product Label Sticker", new Vector3(-0.030f, 0.010f, 0.054f), new Vector3(0.650f, 0.505f, 0.011f), LabelPaper);
                Kit.Box(root, "Label Header Stripe", new Vector3(-0.030f, 0.217f, 0.061f), new Vector3(0.590f, 0.024f, 0.006f), accentTrimSolid(accent));
                Kit.Box(root, "Label White Rule", new Vector3(-0.030f, -0.038f, 0.060f), new Vector3(0.565f, 0.008f, 0.004f), WhitePrint);
                for (int i = 0; i < 4; i++)
                    Screw(root, "SSD Case Screw " + i, new Vector3(-0.416f + (i % 2) * 0.832f, 0.314f - (i / 2) * 0.628f, 0.058f), 0.040f, BrushedDark);
                if (addBrand)
                {
                    Color print = new Color(0.78f, 0.88f, 0.94f);
                    Color gold = new Color(0.93f, 0.72f, 0.38f);
                    Kit.WorldText(root, "SSD Brand", "NOVA", new Vector3(-0.030f, 0.145f, 0.063f), 0.128f, gold, TextAnchor.MiddleCenter, true, false, true);
                    Kit.WorldText(root, "SSD Product Line", "SOLID STATE DRIVE", new Vector3(-0.030f, 0.072f, 0.063f), 0.038f, print, TextAnchor.MiddleCenter, true, false, true);
                    Kit.WorldText(root, "SSD Capacity", "1 TB", new Vector3(-0.123f, -0.002f, 0.063f), 0.084f, print, TextAnchor.MiddleLeft, true, false, true);
                    Kit.WorldText(root, "SSD Interface", "SATA III 6Gb/s", new Vector3(0.122f, -0.008f, 0.063f), 0.038f, print, TextAnchor.MiddleRight, true, false, true);
                    Kit.WorldText(root, "SSD Model Line", "NS-S120   //   2.5-INCH  7mm", new Vector3(-0.030f, -0.074f, 0.063f), 0.032f, print, TextAnchor.MiddleCenter, true, false, true);
                    Kit.WorldText(root, "SSD Tiny Print", "5V 1.5A   ·   S/N NVA24A0917   ·   WARRANTY VOID IF REMOVED", new Vector3(-0.030f, -0.130f, 0.063f), 0.026f, print, TextAnchor.MiddleCenter, true, false, true);
                    for (int b = 0; b < 24; b++)
                    {
                        float bw = 0.004f + ((b * 7 + 3) % 3) * 0.0028f;
                        Kit.Box(root, "SSD Barcode", new Vector3(-0.276f + b * 0.0123f, -0.207f, 0.062f), new Vector3(bw, 0.060f, 0.004f), WhitePrint, null, false);
                    }
                }
                var led = dyn.AddEmissive("SSD Activity LED", accent, 1.20f);
                Kit.Box(root, "SSD Activity LED Window", new Vector3(0.266f, -0.207f, 0.062f), new Vector3(0.026f, 0.012f, 0.008f), led, null, false);
                // Real SATA data + power connectors on the rear edge.
                Kit.Box(root, "SATA Data Connector", new Vector3(0.102f, -0.352f, 0.002f), new Vector3(0.245f, 0.064f, 0.085f), Rubber);
                Kit.Box(root, "SATA Data Gold Pins", new Vector3(0.102f, -0.354f, 0.046f), new Vector3(0.174f, 0.014f, 0.006f), Gold, null, false);
                Kit.Box(root, "SATA Power Connector", new Vector3(0.342f, -0.352f, 0.002f), new Vector3(0.155f, 0.072f, 0.087f), Rubber);
                for (int p = 0; p < 3; p++)
                    Kit.Box(root, "SATA Power Pin Slot", new Vector3(0.304f + p * 0.038f, -0.353f, 0.047f), new Vector3(0.017f, 0.026f, 0.006f), Gold, null, false);
            }
            else
            {
                if (addGlow) Kit.GlowQuad(root, "Holo Aura", new Vector3(0f, 0f, -0.095f), new Vector2(2.00f, 1.07f), accent, 0.20f);
                bool gen5 = tier == 2;
                Kit.Box(root, "M.2 2280 PCB", new Vector3(-0.020f, 0f, 0f), new Vector3(1.435f, 0.37f, 0.034f), gen5 ? PcbBlueMat : PcbDarkMat);
                Kit.Box(root, "PCB Edge Bevel", new Vector3(-0.020f, 0f, -0.018f), new Vector3(1.39f, 0.325f, 0.006f), SolderMaskBlack);
                // M-key edge connector: split gold fingers around the key notch.
                Kit.Box(root, "M.2 Gold Connector Upper", new Vector3(0.718f, 0.112f, 0f), new Vector3(0.166f, 0.145f, 0.033f), Gold, null, false);
                Kit.Box(root, "M.2 Gold Connector Lower", new Vector3(0.718f, -0.085f, 0f), new Vector3(0.166f, 0.196f, 0.033f), Gold, null, false);
                Kit.Box(root, "M.2 Key Notch", new Vector3(0.719f, 0.028f, 0.002f), new Vector3(0.174f, 0.021f, 0.038f), Rubber, null, false);
                for (int g = 0; g < 11; g++)
                {
                    Kit.Box(root, "M.2 Finger Slit Upper", new Vector3(0.642f + g * 0.0148f, 0.113f, 0.018f), new Vector3(0.0038f, 0.147f, 0.004f), SolderMaskBlack, null, false);
                    Kit.Box(root, "M.2 Finger Slit Lower", new Vector3(0.642f + g * 0.0148f, -0.087f, 0.018f), new Vector3(0.0038f, 0.194f, 0.004f), SolderMaskBlack, null, false);
                }
                Kit.Box(root, "M.2 Mounting Notch", new Vector3(-0.736f, 0f, 0f), new Vector3(0.049f, 0.085f, 0.036f), Rubber, null, false);
                // Controller, NAND arrays, DRAM and PMIC.
                var controller = Kit.Node("NVMe Controller", root, new Vector3(0.462f, -0.002f, 0.017f));
                Kit.Box(controller, "Controller Package", Vector3.zero, new Vector3(0.172f, 0.196f, 0.036f), Chip);
                Kit.Box(controller, "Controller Substrate", new Vector3(0f, 0f, -0.004f), new Vector3(0.195f, 0.22f, 0.028f), PcbDarkMat, null, false);
                Kit.Box(controller, "Controller Lid", new Vector3(0f, 0f, 0.024f), new Vector3(0.132f, 0.155f, 0.014f), BrushedDark, null, false);
                Kit.Box(controller, "Controller Pin 1", new Vector3(-0.071f, 0.084f, 0.022f), new Vector3(0.015f, 0.015f, 0.007f), Gold, null, false);
                Kit.WorldText(controller, "Controller Mark", gen5 ? "APEX C5" : "PULSE C4", new Vector3(0f, 0.015f, 0.033f), 0.034f, WhitePrint.color, TextAnchor.MiddleCenter, true, false, true);
                Kit.WorldText(controller, "Controller Code", gen5 ? "PC5-28 2280" : "PC4-21 2280", new Vector3(0f, -0.025f, 0.033f), 0.018f, WhitePrint.color, TextAnchor.MiddleCenter, true, false, false);

                Kit.Box(root, "DRAM Package", new Vector3(0.448f, 0.135f, 0.030f), new Vector3(0.095f, 0.065f, 0.034f), Chip, null, false);
                Kit.Box(root, "PMIC Package", new Vector3(0.598f, 0.125f, 0.028f), new Vector3(0.078f, 0.070f, 0.028f), ChipEpoxy, null, false);
                // Four small NAND ball-grid packages in two columns; visibly populated.
                float[] nandX = { 0.282f, 0.282f, 0.133f, 0.133f };
                float[] nandY = { 0.076f, -0.083f, 0.076f, -0.083f };
                for (int n = 0; n < 4; n++)
                {
                    Kit.Box(root, "NAND BGA Package " + (n + 1), new Vector3(nandX[n], nandY[n], 0.031f), new Vector3(0.123f, 0.132f, 0.034f), Chip);
                    Kit.Box(root, "NAND Substrate " + (n + 1), new Vector3(nandX[n], nandY[n], 0.019f), new Vector3(0.132f, 0.141f, 0.023f), PcbDarkMat, null, false);
                }
                // Tiny SMD passives around the controller / connector side.
                for (int c = 0; c < 13; c++)
                {
                    float cx = 0.355f + (c % 7) * 0.022f;
                    float cy = c < 7 ? 0.157f : -0.157f;
                    Kit.Box(root, "NVMe SMD Capacitor", new Vector3(cx, cy, 0.026f), new Vector3(0.011f, 0.023f, 0.018f), c % 3 == 0 ? Ceramic : ChipEpoxy, null, false);
                }

                // Low-profile heatspreader / printed label covering the left NAND array.
                Material coverMat = gen5 ? BrushedSilver : BrushedDark;
                float coverCx = -0.332f;
                float coverW = gen5 ? 0.785f : 0.735f;
                Kit.Box(root, "NVMe Low-Profile Heatsink", new Vector3(coverCx, 0f, 0.050f), new Vector3(coverW, 0.327f, 0.042f), coverMat);
                Kit.Box(root, "Heatsink Bevel Plate", new Vector3(coverCx, 0f, 0.077f), new Vector3(coverW - 0.050f, 0.285f, 0.018f), coverMat);
                for (int f = 0; f < 8; f++)
                {
                    float gx = coverCx - coverW * 0.405f + f * coverW * 0.115f;
                    Kit.Box(root, "Heatsink Machined Groove", new Vector3(gx, 0f, 0.090f), new Vector3(0.016f, 0.267f, 0.012f), gen5 ? Gunmetal : ShroudPolymer, null, false);
                }
                Kit.Box(root, "Heatsink Brand Inlay Plate", new Vector3(coverCx - 0.012f, 0.005f, 0.093f), new Vector3(coverW * 0.52f, 0.235f, 0.012f), gen5 ? LabelPaper : new Color(0.04f, 0.055f, 0.08f).ToMaterial());
                Kit.WorldText(root, "NVMe Brand Etch", gen5 ? "APEX" : "PULSE", new Vector3(coverCx - 0.012f, 0.061f, 0.101f), gen5 ? 0.105f : 0.095f, gen5 ? new Color(0.90f, 0.94f, 0.98f) : Color.Lerp(accent, Color.white, 0.35f), TextAnchor.MiddleCenter, true, false, true);
                Kit.WorldText(root, "NVMe Model Etch", gen5 ? "GEN5 NVMe SSD" : "NVMe SSD", new Vector3(coverCx - 0.012f, 0.011f, 0.102f), 0.035f, new Color(0.80f, 0.87f, 0.93f), TextAnchor.MiddleCenter, true, false, true);
                Kit.Box(root, "NVMe Label Rule", new Vector3(coverCx - 0.012f, -0.017f, 0.102f), new Vector3(coverW * 0.37f, 0.005f, 0.004f), accentTrimSolid(accent), null, false);
                Kit.WorldText(root, "NVMe Spec Etch", gen5 ? "4TB  ·  PCIe 5.0 x4  ·  M.2 2280" : "2TB  ·  PCIe 4.0 x4  ·  M.2 2280", new Vector3(coverCx - 0.012f, -0.059f, 0.102f), 0.029f, new Color(0.83f, 0.89f, 0.94f), TextAnchor.MiddleCenter, true, false, true);
                Kit.WorldText(root, "NVMe Tiny Print", gen5 ? "APEX STORAGE  //  APS-4K5  //  5V 2.0A" : "PULSE TECHNOLOGY  //  PLS-2T4  //  3.3V 2.5A", new Vector3(coverCx - 0.012f, -0.093f, 0.102f), 0.018f, new Color(0.65f, 0.74f, 0.83f), TextAnchor.MiddleCenter, true, false, false);
                var led = dyn.AddEmissive("NVMe Activity LED", accent, 1.15f);
                Kit.Box(root, "NVMe Activity LED", new Vector3(0.625f, 0.158f, 0.019f), new Vector3(0.023f, 0.010f, 0.010f), led, null, false);
            }
        }

        private static Material ToMaterial(this Color color)
        {
            string key = "hw_fixed_" + ColorUtility.ToHtmlStringRGB(color);
            return Kit.Solid(key, color, 0.45f, 0.45f);
        }

        // ───────────────────────────── Motherboard: populated ATX PCB with socket, VRM, slots, headers ─────────────────────────────
        private static void BuildMotherboard(Transform root, Color accent, int tier, HardwareDynamic dyn, bool addGlow, bool addBrand)
        {
            if (addGlow) Kit.GlowQuad(root, "Holo Aura", new Vector3(0f, 0f, -0.07f), new Vector2(1.55f, 1.72f), accent, 0.21f);
            Material pcbMat = tier == 2 ? PcbBlueMat : PcbDarkMat;
            Material heatsink = tier == 0 ? BrushedDark : BrushedGunmetal;
            Material brightTrim = tier == 2 ? BrushedSilver : BrushedGunmetal;

            Kit.Box(root, "ATX 305x244 PCB", Vector3.zero, new Vector3(0.94f, 1.05f, 0.050f), pcbMat);
            Kit.Box(root, "PCB Edge Shadowline", new Vector3(0f, 0f, -0.027f), new Vector3(0.96f, 1.07f, 0.010f), SolderMaskBlack, null, false);
            // Four plated mounting holes with grounded annular rings at real ATX positions.
            Vector2[] holes = { new Vector2(-0.395f, 0.432f), new Vector2(0.397f, 0.432f), new Vector2(-0.395f, -0.428f), new Vector2(0.397f, -0.428f), new Vector2(0f, 0f) };
            foreach (Vector2 h in holes)
            {
                Kit.Torus(root, "Chassis Mounting Hole", new Vector3(h.x, h.y, 0.027f), 0.026f, 0.008f, Silver, null, 20, 6);
                Coin(root, "Mounting Pad", new Vector3(h.x, h.y, 0.026f), 0.034f, 0.008f, Rubber);
            }

            // Rear I/O shroud + actual USB / HDMI / audio connector stack along the left edge.
            Kit.Box(root, "Rear IO VRM Heatsink", new Vector3(-0.285f, 0.372f, 0.084f), new Vector3(0.315f, 0.190f, 0.128f), heatsink);
            for (int i = 0; i < 9; i++)
                Kit.Box(root, "Rear IO Heatsink Fin", new Vector3(-0.418f + i * 0.0335f, 0.372f, 0.153f), new Vector3(0.012f, 0.157f, 0.036f), brightTrim, null, false);
            Kit.Box(root, "VRM Thermal Inlay", new Vector3(-0.286f, 0.409f, 0.151f), new Vector3(0.208f, 0.018f, 0.013f), accentTrimSolid(accent), null, false);
            Kit.Box(root, "Usb Type C Header", new Vector3(-0.333f, 0.295f, 0.146f), new Vector3(0.034f, 0.050f, 0.040f), Rubber);
            for (int p = 0; p < 3; p++)
            {
                float px = -0.270f + p * 0.064f;
                Kit.Box(root, "Rear USB Stack", new Vector3(px, 0.300f, 0.139f), new Vector3(0.050f, 0.070f, 0.050f), Gunmetal);
                Kit.Box(root, "USB Insert", new Vector3(px, 0.300f, 0.166f), new Vector3(0.037f, 0.018f, 0.006f), p == 0 ? accentTrimSolid(accent) : Rubber, null, false);
            }
            Kit.Box(root, "HDMI Port", new Vector3(-0.370f, 0.300f, 0.139f), new Vector3(0.068f, 0.050f, 0.050f), Gunmetal);
            Kit.Box(root, "Video Output Slot", new Vector3(-0.370f, 0.300f, 0.166f), new Vector3(0.050f, 0.020f, 0.006f), Rubber, null, false);
            // Top VRM heatsink with individual aluminium fins and heatpipe.
            Kit.Box(root, "Top VRM Heatsink Base", new Vector3(-0.055f, 0.305f, 0.066f), new Vector3(0.380f, 0.172f, 0.075f), heatsink);
            for (int i = 0; i < 10; i++)
                Kit.Box(root, "Top VRM Machined Fin", new Vector3(-0.218f + i * 0.036f, 0.305f, 0.109f), new Vector3(0.013f, 0.148f, 0.050f), brightTrim, new Vector3(0f, 0f, 5f), false);
            Kit.BarBetween(root, "VRM Heatpipe", new Vector3(-0.21f, 0.345f, 0.118f), new Vector3(0.115f, 0.288f, 0.118f), 0.028f, Copper);

            // CPU socket LGA-1700: dark socket frame, gold contact bed and wire load lever.
            var socket = Kit.Node("LGA-1700 CPU Socket", root, new Vector3(-0.115f, 0.135f, 0.040f));
            Kit.Box(socket, "Socket Plastic Frame", Vector3.zero, new Vector3(0.338f, 0.365f, 0.048f), Rubber);
            Kit.Box(socket, "Socket Contact Bed", new Vector3(0f, 0f, 0.026f), new Vector3(0.272f, 0.292f, 0.013f), SolderMaskBlack);
            for (int gx = 0; gx < 10; gx++)
                for (int gy = 0; gy < 12; gy++)
                    Kit.Box(socket, "LGA Gold Land", new Vector3(-0.122f + gx * 0.0272f, -0.138f + gy * 0.0250f, 0.034f), new Vector3(0.0115f, 0.010f, 0.007f), Gold, null, false);
            Kit.Box(socket, "ILM Frame Top", new Vector3(0f, 0.161f, 0.032f), new Vector3(0.366f, 0.024f, 0.056f), Silver, null, false);
            Kit.Box(socket, "ILM Frame Bottom", new Vector3(0f, -0.161f, 0.032f), new Vector3(0.366f, 0.024f, 0.056f), Silver, null, false);
            Kit.Box(socket, "ILM Frame Left", new Vector3(-0.172f, 0f, 0.032f), new Vector3(0.024f, 0.320f, 0.056f), Silver, null, false);
            Kit.Box(socket, "ILM Frame Right", new Vector3(0.172f, 0f, 0.032f), new Vector3(0.024f, 0.320f, 0.056f), Silver, null, false);
            Kit.Box(socket, "CPU Retention Lever", new Vector3(0.194f, 0.03f, 0.058f), new Vector3(0.018f, 0.365f, 0.022f), BrushedSilver);
            Kit.Box(socket, "Retention Lever End Hook", new Vector3(0.194f, -0.158f, 0.060f), new Vector3(0.060f, 0.022f, 0.024f), BrushedSilver);
            Kit.Box(socket, "Pin 1 Gold Triangle", new Vector3(-0.157f, -0.157f, 0.050f), new Vector3(0.034f, 0.034f, 0.012f), Gold, new Vector3(0f, 0f, 45f), false);

            // VRM inductor chokes and solid polymer capacitors around the socket.
            for (int i = 0; i < 7; i++)
            {
                float ix = -0.245f + i * 0.055f;
                Kit.Box(root, "VRM Choke " + i, new Vector3(ix, 0.195f, 0.057f), new Vector3(0.044f, 0.060f, 0.050f), Gunmetal);
                Kit.Box(root, "VRM Choke Top Band " + i, new Vector3(ix, 0.195f, 0.084f), new Vector3(0.039f, 0.048f, 0.008f), BrushedGunmetal, null, false);
            }
            float[] capX = { -0.360f, -0.360f, -0.360f, -0.360f, -0.048f, -0.048f, -0.048f, 0.15f, 0.115f };
            float[] capY = { 0.175f, 0.126f, 0.077f, -0.060f, 0.415f, -0.270f, -0.330f, -0.215f, -0.270f };
            for (int i = 0; i < capX.Length; i++)
            {
                Coin(root, "Solid Polymer Capacitor", new Vector3(capX[i], capY[i], 0.059f), 0.042f, 0.070f, Gunmetal);
                Coin(root, "Aluminium Capacitor Can", new Vector3(capX[i], capY[i], 0.096f), 0.038f, 0.016f, BrushedSilver);
            }

            // Four DIMM slots (two accent latch pairs match the board theme).
            Material slotMat = Rubber;
            for (int i = 0; i < 4; i++)
            {
                float x = 0.203f + i * 0.055f;
                Kit.Box(root, "DIMM Slot " + (i + 1), new Vector3(x, 0.185f, 0.048f), new Vector3(0.030f, 0.58f, 0.042f), slotMat);
                Kit.Box(root, "DIMM Slot Contact Chan " + (i + 1), new Vector3(x, 0.185f, 0.072f), new Vector3(0.008f, 0.505f, 0.007f), i % 2 == 0 ? BrushedGunmetal : Rubber, null, false);
                Kit.Box(root, "DIMM Latch Top " + (i + 1), new Vector3(x, 0.492f, 0.049f), new Vector3(0.044f, 0.050f, 0.047f), i % 2 == 1 ? accentTrimSolid(accent) : BrushedGunmetal);
                Kit.Box(root, "DIMM Latch Bottom " + (i + 1), new Vector3(x, -0.122f, 0.049f), new Vector3(0.044f, 0.047f, 0.047f), BrushedGunmetal);
            }
            // PCIe expansion slots with metal armour on the primary x16 slot.
            for (int i = 0; i < 3; i++)
            {
                float y = -0.115f - i * 0.125f;
                float len = i == 0 ? 0.59f : 0.42f;
                float x = i == 0 ? -0.185f : -0.235f;
                Kit.Box(root, "PCIe Slot " + (i + 1), new Vector3(x, y, 0.046f), new Vector3(len, 0.032f, 0.042f), slotMat);
                Kit.Box(root, "PCIe Gold Contact Row " + (i + 1), new Vector3(x - 0.025f, y, 0.070f), new Vector3(len - 0.060f, 0.012f, 0.006f), Gold, null, false);
                Kit.Box(root, "PCIe Slot Latch " + (i + 1), new Vector3(x + len * 0.5f, y, 0.051f), new Vector3(0.034f, 0.054f, 0.047f), i == 0 ? BrushedSilver : BrushedGunmetal);
            }
            Kit.Box(root, "Steel PCIe Reinforcement", new Vector3(-0.195f, -0.115f, 0.067f), new Vector3(0.530f, 0.039f, 0.018f), BrushedSilver);
            Kit.Box(root, "Primary PCIe Armour Latch", new Vector3(0.123f, -0.115f, 0.079f), new Vector3(0.045f, 0.042f, 0.026f), accentTrimSolid(accent));

            // M.2_1 armour, M.2_2 exposed socket, chipset finned heatsink, CMOS cell.
            Kit.Box(root, "M.2 Socket Connector", new Vector3(0.035f, -0.275f, 0.052f), new Vector3(0.034f, 0.190f, 0.038f), Rubber);
            Kit.Box(root, "M.2_1 Low Profile Armour", new Vector3(-0.175f, -0.378f, 0.066f), new Vector3(0.405f, 0.186f, 0.036f), tier == 0 ? Gunmetal : BrushedDark);
            for (int i = 0; i < 5; i++)
                Kit.Box(root, "M.2 Heat Shield Rib", new Vector3(-0.338f + i * 0.080f, -0.378f, 0.089f), new Vector3(0.021f, 0.154f, 0.012f), brightTrim, new Vector3(0f, 0f, 10f), false);
            Kit.Box(root, "M.2 Second Socket", new Vector3(-0.265f, -0.505f, 0.054f), new Vector3(0.260f, 0.027f, 0.042f), Rubber);
            Kit.Box(root, "M.2 Second Gold Contacts", new Vector3(-0.265f, -0.505f, 0.078f), new Vector3(0.225f, 0.010f, 0.006f), Gold, null, false);
            Kit.Box(root, "Chipset Armor Base", new Vector3(0.283f, -0.335f, 0.070f), new Vector3(0.235f, 0.225f, 0.082f), heatsink);
            Kit.Box(root, "Chipset Armor Face", new Vector3(0.283f, -0.335f, 0.116f), new Vector3(0.180f, 0.160f, 0.022f), brightTrim);
            for (int i = 0; i < 5; i++)
                Kit.Box(root, "Chipset Finned Slot", new Vector3(0.216f + i * 0.034f, -0.335f, 0.133f), new Vector3(0.012f, 0.137f, 0.014f), Gunmetal, new Vector3(0f, 0f, 10f), false);
            Kit.WorldText(root, "Chipset Brand Emboss", tier == 2 ? "OMEGA" : (tier == 1 ? "AURORA" : "NEXUS"), new Vector3(0.283f, -0.355f, 0.135f), 0.035f, new Color(0.83f, 0.87f, 0.90f), TextAnchor.MiddleCenter, true, false, true);
            Coin(root, "CR2032 CMOS Battery", new Vector3(0.048f, -0.282f, 0.055f), 0.116f, 0.035f, Silver);
            Coin(root, "CMOS Battery Can", new Vector3(0.048f, -0.282f, 0.074f), 0.102f, 0.012f, BrushedSilver);
            Kit.WorldText(root, "CMOS Plus Mark", "+", new Vector3(0.048f, -0.282f, 0.086f), 0.036f, new Color(0.26f, 0.30f, 0.33f), TextAnchor.MiddleCenter, true, false, true);

            // 24-pin ATX, EPS 8-pin, four SATA ports, fan and USB headers.
            var atx = Kit.Node("24-pin ATX Power Header", root, new Vector3(0.411f, 0.072f, 0.079f));
            Kit.Box(atx, "24-pin Plastic Housing", Vector3.zero, new Vector3(0.068f, 0.286f, 0.090f), Rubber);
            for (int row = 0; row < 12; row++)
                for (int col = 0; col < 2; col++)
                    Kit.Box(atx, "24-pin Contact Well", new Vector3((col - 0.5f) * 0.026f, -0.123f + row * 0.0224f, 0.040f), new Vector3(0.015f, 0.013f, 0.015f), col == 0 ? BrushedGunmetal : SolderMaskBlack, null, false);
            var eps = Kit.Node("8-pin EPS Power Header", root, new Vector3(-0.405f, 0.275f, 0.079f));
            Kit.Box(eps, "EPS Housing", Vector3.zero, new Vector3(0.070f, 0.135f, 0.090f), Rubber);
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 2; c++)
                    Kit.Box(eps, "EPS Contact", new Vector3((c - 0.5f) * 0.027f, -0.046f + r * 0.030f, 0.044f), new Vector3(0.015f, 0.016f, 0.014f), Rubber, null, false);
            for (int s = 0; s < 4; s++)
            {
                float sy = -0.175f - s * 0.044f;
                Kit.Box(root, "SATA Port " + (s + 1), new Vector3(0.413f, sy, 0.073f), new Vector3(0.068f, 0.037f, 0.080f), Rubber);
                Kit.Box(root, "SATA Port Gold Tongue " + (s + 1), new Vector3(0.413f, sy, 0.116f), new Vector3(0.043f, 0.010f, 0.010f), s == 0 ? accentTrimSolid(accent) : BrushedGunmetal, null, false);
            }
            for (int h = 0; h < 4; h++)
                Kit.Box(root, "4-pin Fan Header " + h, new Vector3(0.23f + h * 0.055f, 0.462f, 0.034f), new Vector3(0.044f, 0.023f, 0.022f), h == 0 ? accentTrimSolid(accent) : Rubber, null, false);
            for (int h = 0; h < 4; h++)
                Kit.Box(root, "Fan Header Pin", new Vector3(0.216f + h * 0.055f, 0.462f, 0.048f), new Vector3(0.009f, 0.009f, 0.006f), Gold, null, false);
            // Front-panel and USB headers along the bottom edge.
            Kit.Box(root, "USB 3 Header", new Vector3(0.352f, -0.072f, 0.060f), new Vector3(0.068f, 0.085f, 0.046f), Rubber);
            Kit.Box(root, "Front Panel Header", new Vector3(0.314f, -0.442f, 0.050f), new Vector3(0.160f, 0.063f, 0.034f), Rubber);
            for (int p = 0; p < 5; p++)
                Kit.Box(root, "Front Panel Pin", new Vector3(0.264f + p * 0.025f, -0.442f, 0.071f), new Vector3(0.006f, 0.026f, 0.008f), Gold, null, false);

            // Thousands of boards show fine gold-enamel traces and white silkscreen. Here are a few distinct copper tracks and labels.
            Material trace = Kit.Solid("hw_copper_trace", new Color(0.28f, 0.38f, 0.29f), 0.40f, 0.47f);
            Kit.Box(root, "PCB Trace Bus A", new Vector3(-0.340f, -0.10f, 0.026f), new Vector3(0.015f, 0.315f, 0.008f), trace, null, false);
            Kit.Box(root, "PCB Trace Bus B", new Vector3(-0.265f, -0.23f, 0.026f), new Vector3(0.150f, 0.010f, 0.008f), trace, null, false);
            Kit.Box(root, "PCB Trace Bus C", new Vector3(-0.235f, -0.30f, 0.026f), new Vector3(0.010f, 0.150f, 0.008f), trace, null, false);
            Kit.Box(root, "PCB Trace Bus D", new Vector3(0.110f, 0.02f, 0.026f), new Vector3(0.010f, 0.24f, 0.008f), trace, null, false);
            Kit.Box(root, "PCB Trace Bus E", new Vector3(0.060f, 0.095f, 0.026f), new Vector3(0.105f, 0.010f, 0.008f), trace, null, false);
            Kit.Box(root, "PCB Trace Bus F", new Vector3(0.138f, -0.405f, 0.026f), new Vector3(0.010f, 0.145f, 0.008f), trace, null, false);
            // Small accent light bar integrated in chipset armour + a single status LED by the ATX header.
            var accentMat = dyn.AddEmissive("Board Accent Light Bar", Color.Lerp(accent, Color.white, 0.20f), 0.85f + tier * 0.12f);
            Kit.Box(root, "Chipset Accent Inlay", new Vector3(0.283f, -0.271f, 0.132f), new Vector3(0.130f, 0.010f, 0.008f), accentMat, null, false);
            var led = dyn.AddEmissive("Board Q-LED", accent, 0.85f + tier * 0.1f);
            Kit.Box(root, "Board Status Q-LED", new Vector3(0.384f, -0.105f, 0.030f), new Vector3(0.011f, 0.015f, 0.010f), led, null, false);

            if (addBrand)
            {
                Color silk = new Color(0.76f, 0.82f, 0.86f);
                Kit.WorldText(root, "Board Silkscreen Brand", tier == 2 ? "OMEGA" : (tier == 1 ? "AURORA" : "NEXUS"), new Vector3(-0.300f, -0.228f, 0.028f), 0.048f, silk, TextAnchor.MiddleLeft, true, false, true);
                Kit.WorldText(root, "Board Silkscreen Model", tier == 2 ? "Z790 PRO  //  LGA1700" : (tier == 1 ? "Z790  //  DDR5" : "B760M  //  DDR4"), new Vector3(-0.300f, -0.273f, 0.028f), 0.026f, silk, TextAnchor.MiddleLeft, true, false, true);
                Kit.WorldText(root, "Board Socket Silk", "CPU_FAN", new Vector3(0.227f, 0.462f, 0.028f), 0.023f, silk, TextAnchor.MiddleCenter, true, false, false);
                Kit.WorldText(root, "Board PCIe Silk", "PCIEX16(G5)", new Vector3(-0.235f, -0.064f, 0.028f), 0.024f, silk, TextAnchor.MiddleLeft, true, false, false);
            }
        }

        /// <summary>Tower cooler mounted on the CPU inside the chassis: cold plate, heatpipes, dense aluminium fin stack and an RGB-less dark fan with a subtle accent hub.</summary>
        public static void AddCaseCooler(Transform cpuRoot, Color accent, HardwareDynamic dyn)
        {
            Kit.Box(cpuRoot, "Cooler Contact Cold Plate", new Vector3(0f, 0f, 0.210f), new Vector3(0.72f, 0.72f, 0.100f), BrushedSilver);
            Kit.Box(cpuRoot, "Cooler Base Heatsink", new Vector3(0f, 0f, 0.335f), new Vector3(0.78f, 0.76f, 0.180f), BrushedGunmetal);
            // Four nickel-plated heatpipes arcing through the fin stack.
            float[] pipeX = { -0.11f, -0.037f, 0.037f, 0.11f };
            for (int i = 0; i < pipeX.Length; i++)
            {
                Kit.BarBetween(cpuRoot, "Nickel Heatpipe", new Vector3(pipeX[i], -0.33f, 0.33f), new Vector3(pipeX[i], -0.33f, 0.78f), 0.034f, i % 2 == 0 ? Copper : BrushedSilver, true);
                Kit.BarBetween(cpuRoot, "Heatpipe Top Return", new Vector3(pipeX[i], 0.34f, 0.33f), new Vector3(pipeX[i], 0.34f, 0.78f), 0.032f, i % 2 == 0 ? Copper : BrushedSilver, true);
            }
            // Individual thin aluminium fins create a dense geometric stack.
            for (int i = 0; i < 17; i++)
            {
                float z = 0.452f + i * 0.020f;
                Kit.Box(cpuRoot, "Aluminium Fin " + i, new Vector3(0f, 0f, z), new Vector3(0.80f, 0.77f, 0.010f), i % 3 == 0 ? BrushedSilver : BrushedGunmetal, null, false);
            }
            Kit.Box(cpuRoot, "Cooler Top Cover", new Vector3(0f, 0f, 0.803f), new Vector3(0.815f, 0.785f, 0.021f), BrushedDark);
            Kit.Box(cpuRoot, "Cooler Top Accent Fin", new Vector3(0f, 0f, 0.817f), new Vector3(0.470f, 0.025f, 0.010f), accentTrimSolid(accent), null, false);
            // Fan: dark polymer blades with a deep hub (the subtle accent is just the hub emblem).
            var fanRoot = Kit.Node("Cooler Fan Frame", cpuRoot, new Vector3(0f, 0f, 0.837f));
            Kit.Box(fanRoot, "Fan Square Frame", Vector3.zero, new Vector3(0.81f, 0.81f, 0.060f), Rubber);
            Kit.Torus(fanRoot, "Fan Shroud Bore", new Vector3(0f, 0f, 0.032f), 0.355f, 0.035f, DarkFrame, null, 36, 7);
            Kit.Torus(fanRoot, "Fan Machined Rim", new Vector3(0f, 0f, 0.047f), 0.378f, 0.012f, BrushedGunmetal, null, 36, 6);
            var rotor = Kit.Node("Cooler Rotor", fanRoot, new Vector3(0f, 0f, 0.030f));
            for (int b = 0; b < 9; b++)
            {
                var pivot = Kit.Node("Cooler Blade Pivot", rotor, Vector3.zero, new Vector3(0f, 0f, b * 40f));
                Kit.Box(pivot, "Cooler Blade Root", new Vector3(0.194f, 0f, 0f), new Vector3(0.178f, 0.062f, 0.010f), BladesDark, new Vector3(34f, 0f, 25f), false);
                Kit.Box(pivot, "Cooler Blade Tip", new Vector3(0.300f, 0.010f, 0.004f), new Vector3(0.120f, 0.050f, 0.008f), BladesDark, new Vector3(29f, 0f, 31f), false);
            }
            Coin(rotor, "Cooler Motor Hub", new Vector3(0f, 0f, 0.006f), 0.255f, 0.050f, DarkFrame);
            Coin(rotor, "Cooler Hub Cap", new Vector3(0f, 0f, 0.032f), 0.210f, 0.016f, BrushedGunmetal);
            Coin(rotor, "Cooler Hub Accent", new Vector3(0f, 0f, 0.043f), 0.070f, 0.008f, accentTrimSolid(accent));
            dyn.RegisterRotor(rotor, 760f);
        }

        // ───────────────────────────── Cooler: single-tower heatpipe cooler, taller stack as tiers climb ─────────────────────────────
        private static void BuildCooler(Transform root, Color accent, int tier, HardwareDynamic dyn, bool addGlow, bool addBrand)
        {
            if (addGlow) Kit.GlowQuad(root, "Holo Aura", new Vector3(0f, 0f, -0.10f), new Vector2(1.85f, 1.70f), accent, 0.21f);
            float halfX = tier == 0 ? 0.335f : (tier == 1 ? 0.385f : 0.415f);
            float halfY = tier == 0 ? 0.315f : (tier == 1 ? 0.355f : 0.375f);
            int fins = tier == 0 ? 15 : (tier == 1 ? 19 : 23);
            int pipes = tier == 0 ? 4 : (tier == 1 ? 6 : 7);
            float finStart = 0.30f;
            float finStep = 0.0195f;

            // Nickel-plated cold plate, mounting block and spring screws sitting on the CPU.
            Kit.Box(root, "Cold Plate", new Vector3(0f, 0f, 0.042f), new Vector3(halfX * 1.62f, halfY * 1.66f, 0.085f), BrushedSilver);
            Kit.Box(root, "Cold Plate Step", new Vector3(0f, 0f, 0.096f), new Vector3(halfX * 1.30f, halfY * 1.34f, 0.028f), BrighterSilver);
            Kit.Box(root, "Mounting Block", new Vector3(0f, 0f, 0.140f), new Vector3(halfX * 1.02f, halfY * 1.06f, 0.070f), BrushedGunmetal);
            for (int s = 0; s < 4; s++)
            {
                float x = (s % 2 == 0 ? -1f : 1f) * halfX * 1.05f;
                float y = (s < 2 ? -1f : 1f) * halfY * 1.05f;
                Coin(root, "Spring Screw", new Vector3(x, y, 0.055f), 0.056f, 0.030f, Silver);
                Kit.Box(root, "Screw Bracket", new Vector3(x, y, 0.030f), new Vector3(0.085f, 0.085f, 0.014f), BrushedDark, null, false);
            }
            // U-shaped nickel heatpipes rising into the fin stack.
            for (int i = 0; i < pipes; i++)
            {
                float x = pipes == 1 ? 0f : Mathf.Lerp(-halfX * 0.62f, halfX * 0.62f, i / (float)(pipes - 1));
                Kit.BarBetween(root, "Heatpipe Riser", new Vector3(x, 0f, 0.170f), new Vector3(x, 0f, finStart), 0.033f, i % 2 == 0 ? Copper : BrushedSilver, true);
                Kit.BarBetween(root, "Heatpipe Tip", new Vector3(x, 0f, finStart), new Vector3(x, 0f, finStart + fins * finStep + 0.010f), 0.033f, i % 2 == 0 ? Copper : BrushedSilver, true);
            }
            // Dense aluminium fin stack.
            for (int i = 0; i < fins; i++)
            {
                float z = finStart + i * finStep;
                Kit.Box(root, "Aluminium Fin " + i, new Vector3(0f, 0f, z), new Vector3(halfX * 2f, halfY * 2f, 0.0085f), i % 4 == 0 ? BrushedSilver : BrushedGunmetal, null, false);
            }
            float topZ = finStart + fins * finStep;
            Kit.Box(root, "Fin Stack Top Plate", new Vector3(0f, 0f, topZ + 0.006f), new Vector3(halfX * 2.03f, halfY * 2.03f, 0.020f), BrushedDark);
            Kit.Box(root, "Top Accent Inlay", new Vector3(0f, 0f, topZ + 0.019f), new Vector3(halfX * 1.22f, halfY * 0.34f, 0.008f), accentTrimSolid(accent), null, false);
            if (addBrand)
            {
                Kit.WorldText(root, "Cooler Brand Etch", tier == 0 ? "FROST EDGE" : (tier == 1 ? "GLACIER" : "ABYSS"),
                    new Vector3(0f, halfY * 0.62f, topZ + 0.026f), 0.058f, new Color(0.82f, 0.89f, 0.95f), TextAnchor.MiddleCenter, true, true, false);
                Kit.WorldText(root, "Cooler Model Etch", tier == 0 ? "A120  //  AIR" : (tier == 1 ? "240 AIO  //  LIQUID" : "360 ARGB  //  LIQUID"),
                    new Vector3(0f, halfY * 0.62f - 0.072f, topZ + 0.026f), 0.030f, Color.Lerp(accent, Color.white, 0.30f), TextAnchor.MiddleCenter, true, true, false);
            }
            // Push fan on the outer face of the tower.
            float fanRadius = halfX * 0.90f;
            BuildFan(root, new Vector3(0f, 0f, topZ + 0.062f), fanRadius, accent, dyn, 640f + tier * 90f, null, Vector3.zero);
            dyn.pulseEmissive = false;
        }

        // ───────────────────────────── PSU: ATX power supply with grille, modular port bank and sleeved leads ─────────────────────────────
        private static void BuildPsu(Transform root, Color accent, int tier, HardwareDynamic dyn, bool addGlow, bool addBrand)
        {
            if (addGlow) Kit.GlowQuad(root, "Holo Aura", new Vector3(0f, 0f, -0.22f), new Vector2(2.05f, 1.35f), accent, 0.21f);
            float w = 1.50f, h = 0.86f, d = 1.40f;
            Material shell = tier == 2 ? BrushedDark : BrushedGunmetal;
            Material shellEdge = tier == 0 ? Gunmetal : BrushedSilver;

            // Stamped steel housing with ventilated top and a machined front bezel.
            Kit.Box(root, "PSU Housing", Vector3.zero, new Vector3(w, h, d), shell);
            Kit.Box(root, "PSU Front Bezel", new Vector3(0f, 0f, d * 0.5f + 0.012f), new Vector3(w - 0.05f, h - 0.05f, 0.026f), shellEdge);
            Kit.Box(root, "PSU Top Plate", new Vector3(0f, h * 0.5f + 0.006f, 0f), new Vector3(w - 0.03f, 0.016f, d - 0.06f), BrushedSilver);
            Kit.Box(root, "PSU Rear Vent", new Vector3(0f, 0f, -d * 0.5f - 0.010f), new Vector3(w - 0.18f, h - 0.22f, 0.020f), Rubber);
            for (int i = 0; i < 7; i++)
                Kit.Box(root, "Rear Vent Slat " + i, new Vector3(-0.44f + i * 0.146f, 0f, -d * 0.5f - 0.020f), new Vector3(0.028f, h - 0.24f, 0.010f), shellEdge, null, false);

            // Top-mounted intake fan behind a wire grille.
            var fanNode = Kit.Node("PSU Fan Assembly", root, new Vector3(0f, h * 0.5f + 0.020f, 0f), new Vector3(-90f, 0f, 0f));
            Kit.Box(fanNode, "Fan Shroud Recess", Vector3.zero, new Vector3(w * 0.80f, d * 0.80f, 0.014f), Rubber);
            BuildFan(fanNode, new Vector3(0f, 0f, 0.012f), w * 0.34f, accent, dyn, 430f + tier * 60f, null, Vector3.zero);
            Kit.Torus(root, "Fan Wire Grille", new Vector3(0f, h * 0.5f + 0.040f, 0f), w * 0.37f, 0.012f, Rubber, new Vector3(90f, 0f, 0f), 44, 6);
            for (int i = 0; i < 5; i++)
                Kit.Box(root, "Grille Bar " + i, new Vector3(0f, h * 0.5f + 0.043f, -w * 0.28f + i * w * 0.14f), new Vector3(w * 0.68f, 0.008f, 0.010f), Rubber, null, false);

            // Modular port bank and the sleeved cable bundle leaving the housing.
            for (int i = 0; i < 4; i++)
            {
                float x = -0.52f + i * 0.30f;
                Kit.Box(root, "Modular Port " + i, new Vector3(x, -h * 0.5f + 0.115f, -d * 0.5f - 0.030f), new Vector3(0.17f, 0.095f, 0.038f), Rubber);
                Kit.Box(root, "Modular Port Pins " + i, new Vector3(x, -h * 0.5f + 0.115f, -d * 0.5f - 0.051f), new Vector3(0.12f, 0.055f, 0.008f), Gold, null, false);
            }
            Kit.Box(root, "Cable Grommet", new Vector3(-0.36f, -h * 0.5f + 0.115f, -d * 0.5f - 0.055f), new Vector3(0.34f, 0.15f, 0.06f), Rubber);
            Kit.BarBetween(root, "Sleeved 24-pin Lead", new Vector3(-0.36f, -h * 0.5f + 0.14f, -d * 0.5f - 0.07f), new Vector3(-0.30f, -h * 0.5f + 0.30f, -d * 0.5f - 0.42f), 0.037f, BlackPcb);
            Kit.BarBetween(root, "Sleeved EPS Lead", new Vector3(-0.14f, -h * 0.5f + 0.13f, -d * 0.5f - 0.07f), new Vector3(-0.06f, -h * 0.5f + 0.26f, -d * 0.5f - 0.34f), 0.031f, BlackPcb);
            Kit.BarBetween(root, "Sleeved PCIe Lead A", new Vector3(0.02f, -h * 0.5f + 0.13f, -d * 0.5f - 0.07f), new Vector3(0.10f, -h * 0.5f + 0.24f, -d * 0.5f - 0.30f), 0.030f, BlackPcb);
            Kit.BarBetween(root, "Sleeved PCIe Lead B", new Vector3(0.20f, -h * 0.5f + 0.13f, -d * 0.5f - 0.07f), new Vector3(0.30f, -h * 0.5f + 0.22f, -d * 0.5f - 0.28f), 0.030f, BlackPcb);

            // Glass-facing label plate with wattage / certification typography.
            Kit.Box(root, "Rating Label Plate", new Vector3(0f, 0.01f, d * 0.5f + 0.008f), new Vector3(w * 0.66f, h * 0.62f, 0.012f), LabelPaper);
            Kit.Box(root, "Label Accent Stripe", new Vector3(0f, h * 0.24f, d * 0.5f + 0.016f), new Vector3(w * 0.58f, 0.024f, 0.008f), accentTrimSolid(accent), null, false);
            var standby = dyn.AddEmissive("PSU Standby LED", Color.Lerp(accent, new Color(1f, 0.72f, 0.32f), 0.6f), 1.85f);
            Kit.Box(root, "Standby LED", new Vector3(w * 0.28f, -h * 0.24f, d * 0.5f + 0.018f), new Vector3(0.034f, 0.030f, 0.007f), standby, null, false);
            if (addBrand)
            {
                Kit.WorldText(root, "PSU Brand", tier == 0 ? "SURGE" : "CORSAIR",
                    new Vector3(0f, 0.115f, d * 0.5f + 0.020f), 0.095f, new Color(0.86f, 0.90f, 0.93f), TextAnchor.MiddleCenter, true, true, false);
                Kit.WorldText(root, "PSU Wattage", tier == 0 ? "550W  //  80+ BRONZE" : (tier == 1 ? "750W  //  ATX 3.1 GOLD" : "1000W  //  80+ GOLD"),
                    new Vector3(0f, -0.055f, d * 0.5f + 0.020f), 0.041f, Color.Lerp(accent, Color.white, 0.42f), TextAnchor.MiddleCenter, true, true, false);
                Kit.WorldText(root, "PSU Spec Line", tier == 0 ? "ATX 3.0  ·  FULL MODULAR  ·  FDB FAN" : (tier == 1 ? "ATX 3.1  ·  120MM FAN  ·  NON-MODULAR" : "ATX 3.0  ·  120MM FAN  ·  FULL MODULAR"),
                    new Vector3(0f, -0.150f, d * 0.5f + 0.020f), 0.026f, new Color(0.62f, 0.70f, 0.78f), TextAnchor.MiddleCenter, true, false, false);
            }
            dyn.pulseEmissive = false;
        }
    }
}
