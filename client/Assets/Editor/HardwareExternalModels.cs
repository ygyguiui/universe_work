using System.Collections.Generic;
using System.IO;
using Starforge;
using UnityEditor;
using UnityEngine;

namespace Starforge.EditorTools
{
    /// <summary>
    /// Optional real-product meshes for the hardware prefabs. Each category can point at a folder of per-material OBJ files
    /// (converted from a downloaded glTF) plus the material recipe for every part. BuildHardwarePrefabs prefers these when
    /// they are present and falls back to the procedural HardwareModels generator otherwise, so the scene keeps working
    /// even if the downloaded assets are removed.
    /// </summary>
    public static class HardwareExternalModels
    {
        private sealed class PartRecipe
        {
            public string file;
            public bool emissive;
            public string texture;
            public Color color = Color.white;
            public float metallic;
            public float smoothness;
            public float emissionPower = 1.1f;
        }

        private sealed class ModelRecipe
        {
            public string folder;
            public float longest;
            public Vector3 euler;
            public PartRecipe[] parts;
        }

        private static readonly Dictionary<PartCategory, ModelRecipe> Recipes = BuildRecipes();
        private static readonly Dictionary<string, Material> materialCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Texture2D> textureCache = new Dictionary<string, Texture2D>();

        /// <summary>Materials are shared between the three tier prefabs of one category; clear between bakes.</summary>
        public static void ClearCache()
        {
            materialCache.Clear();
            textureCache.Clear();
        }

        private static Dictionary<PartCategory, ModelRecipe> BuildRecipes()
        {
            var dict = new Dictionary<PartCategory, ModelRecipe>();
            const string gpuRoot = "Assets/Models/GPU_RTX4090";
            dict[PartCategory.GPU] = new ModelRecipe
            {
                folder = gpuRoot + "/obj",
                // The longest axis of the source card is its 4.03-unit length; keep it below the chassis interior width.
                longest = 1.30f,
                // Source axes: length +Z, height +Y, shroud/fans +X. Turn it into a mounted card: length front-to-back,
                // height reaching from the board out to the glass, and the fans facing down like a real slot-mounted GPU.
                euler = new Vector3(0f, -90f, -90f),
                parts = new[]
                {
                    new PartRecipe { file = "fan_001", texture = gpuRoot + "/textures/fan.001_baseColor.png", metallic = 0.30f, smoothness = 0.52f },
                    new PartRecipe { file = "main_001", texture = gpuRoot + "/textures/main.001_baseColor.png", metallic = 0.55f, smoothness = 0.62f },
                    new PartRecipe { file = "heatsink", color = new Color(0.78f, 0.80f, 0.82f), metallic = 0.82f, smoothness = 0.58f },
                    new PartRecipe { file = "chip2_001", color = new Color(0.72f, 0.74f, 0.76f), metallic = 0.80f, smoothness = 0.55f },
                    new PartRecipe { file = "chip2", color = new Color(0.72f, 0.74f, 0.76f), metallic = 0.80f, smoothness = 0.50f },
                    new PartRecipe { file = "ports", color = new Color(0.18f, 0.19f, 0.21f), metallic = 0.70f, smoothness = 0.50f },
                    new PartRecipe { file = "black", color = new Color(0.030f, 0.035f, 0.042f), metallic = 0.15f, smoothness = 0.42f },
                    new PartRecipe { file = "yellow", color = new Color(0.90f, 0.76f, 0.16f), metallic = 0.10f, smoothness = 0.50f },
                    new PartRecipe { file = "chip", color = new Color(0.93f, 0.93f, 0.20f), metallic = 0.10f, smoothness = 0.50f },
                    // The silk-screened logo becomes a live emissive accent so the card still reads as STARFORGE neon hardware.
                    new PartRecipe { file = "text", emissive = true, emissionPower = 1.35f },
                },
            };
            return dict;
        }

        /// <summary>Builds the imported mesh hierarchy under <paramref name="root"/>. Returns false when the assets are absent.</summary>
        public static bool TryBuild(PartCategory category, Transform root, HardwareDynamic dyn, int tier = 1)
        {
            // The store has three NVIDIA tiers. Keep the downloaded flagship RTX 4090 for tier 2 and use the two
            // additional source models for the entry / sweet-spot cards instead of showing three copies of the 4090.
            if (category == PartCategory.GPU)
            {
                if (tier == 0)
                    return TryBuildLegacyGpu("RTX 2060", "Assets/Models/GPU_RTX2060/2060Model.fbx",
                        Quaternion.LookRotation(Vector3.right, Vector3.forward), 1.18f, false, root, dyn);
                if (tier == 1)
                    return TryBuildLegacyGpu("RTX 3080", "Assets/Models/GPU_RTX3080/RTX3080.fbx",
                        Quaternion.Euler(0f, 0f, 180f), 1.30f, true, root, dyn);
            }
            ModelRecipe recipe;
            if (!Recipes.TryGetValue(category, out recipe))
            {
                if (category == PartCategory.CPU) return BuildFromJson(CpuFolderForTier(tier), category, tier, root, dyn);
                if (category == PartCategory.RAM) return BuildFromJson(RamFolderForTier(tier), category, tier, root, dyn);
                if (category == PartCategory.PSU) return BuildFromJson(PsuFolderForTier(tier), category, tier, root, dyn);
                string jsonFolder;
                if (JsonFolders.TryGetValue(category, out jsonFolder)) return BuildFromJson(jsonFolder, category, tier, root, dyn);
                return false;
            }
            if (!AssetDatabase.IsValidFolder(recipe.folder)) return false;

            var meshes = new List<Mesh>();
            var materials = new List<Material>();
            Bounds bounds = new Bounds();
            bool hasBounds = false;
            foreach (PartRecipe part in recipe.parts)
            {
                string path = recipe.folder + "/" + part.file + ".obj";
                Mesh mesh = LoadMesh(path);
                if (mesh == null)
                {
                    Debug.LogWarning("[HardwareExternalModels] Missing mesh " + path + " — falling back to the procedural model for " + category + ".");
                    return false;
                }
                meshes.Add(mesh);
                materials.Add(PartMaterial(recipe, part, category, dyn));
                if (!hasBounds) { bounds = mesh.bounds; hasBounds = true; }
                else bounds.Encapsulate(mesh.bounds);
            }
            if (meshes.Count == 0) return false;

            Vector3 size = bounds.size;
            float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (longest < 1e-4f) return false;
            float scale = recipe.longest / longest;

            // root → model (orientation + uniform scale) → pivot (recentres the mesh so the prefab origin is the part centre)
            var model = new GameObject("External Model");
            model.transform.SetParent(root, false);
            model.transform.localRotation = Quaternion.Euler(recipe.euler);
            model.transform.localScale = Vector3.one * scale;
            var pivot = new GameObject("Pivot");
            pivot.transform.SetParent(model.transform, false);
            pivot.transform.localPosition = -bounds.center;

            for (int i = 0; i < meshes.Count; i++)
            {
                var partGo = new GameObject(recipe.parts[i].file);
                partGo.transform.SetParent(pivot.transform, false);
                partGo.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                var renderer = partGo.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = materials[i];
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            Debug.Log("[HardwareExternalModels] Built " + category + " from " + recipe.folder + " parts=" + meshes.Count +
                      " sourceSize=" + size.ToString("F3") + " scale=" + scale.ToString("F4"));
            return true;
        }

        /// <summary>
        /// Wraps an imported FBX product model with the same mounting convention as the RTX 4090 prefab:
        /// local X = card length (rear I/O at -X), local Y = cooler thickness (fans face +Y), local Z = height,
        /// bounds centre at the prefab origin. Nested FBX remains linked so the source can be re-imported later.
        /// </summary>
        private static bool TryBuildLegacyGpu(string tag, string assetPath, Quaternion orientation, float targetLength, bool tuneDarkSteel, Transform root, HardwareDynamic dyn)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (source == null)
            {
                Debug.LogWarning("[HardwareExternalModels] Missing GPU FBX " + assetPath + " — keeping procedural " + tag + ".");
                return false;
            }

            var model = new GameObject("External Model // " + tag);
            model.transform.SetParent(root, false);
            model.transform.localRotation = orientation;
            GameObject instance = Object.Instantiate(source, model.transform, false);
            instance.name = tag + " // Imported Product Mesh";

            if (tuneDarkSteel) TuneLegacy3080Materials(instance);

            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = new Bounds();
            bool has = false;
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null) continue;
                if (!has) { bounds = renderer.bounds; has = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (!has) { Object.DestroyImmediate(model); return false; }

            Vector3 localCenter = root.worldToLocalMatrix.MultiplyPoint3x4(bounds.center);
            Vector3 localSize = root.worldToLocalMatrix.MultiplyVector(bounds.size);
            localSize = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z));
            float longest = Mathf.Max(localSize.x, Mathf.Max(localSize.y, localSize.z));
            if (longest < 1e-4f) { Object.DestroyImmediate(model); return false; }
            float scale = targetLength / longest;
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = -localCenter * scale;
            Debug.Log("[HardwareExternalModels] Built " + tag + " from " + assetPath + " renderers=" + renderers.Length +
                      " sourceBounds=" + localSize.ToString("F3") + " targetLength=" + targetLength.ToString("F3") + " scale=" + scale.ToString("F4"));
            return true;
        }

        /// <summary>Dark anodised aluminium / steel finish for the 3080 FBX whose source materials were neutral clay defaults.</summary>
        private static void TuneLegacy3080Materials(GameObject instance)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            var done = new HashSet<Material>();
            foreach (Renderer renderer in renderers)
            {
                Material[] source = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < source.Length; i++)
                {
                    Material src = source[i];
                    if (src == null) continue;
                    Material mat;
                    string key = "legacy3080/" + src.name;
                    if (!materialCache.TryGetValue(key, out mat) || mat == null)
                    {
                        mat = new Material(src);
                        mat.name = "EXT RTX 3080 " + src.name;
                        if (src.name == "frame")
                        {
                            mat.SetColor("_Color", new Color(0.155f, 0.17f, 0.19f, 1f));
                            mat.SetFloat("_Metallic", 0.78f);
                            mat.SetFloat("_Glossiness", 0.58f);
                        }
                        else if (src.name == "heatsink, fan")
                        {
                            mat.SetColor("_Color", new Color(0.78f, 0.80f, 0.84f, 1f));
                            mat.SetFloat("_Metallic", 0.62f);
                            mat.SetFloat("_Glossiness", 0.57f);
                        }
                        else if (src.name == "heatsink, fan.001")
                        {
                            mat.SetColor("_Color", new Color(0.115f, 0.125f, 0.14f, 1f));
                            mat.SetFloat("_Metallic", 0.66f);
                            mat.SetFloat("_Glossiness", 0.56f);
                        }
                        else if (src.name == "Material")
                        {
                            mat.SetColor("_Color", new Color(0.24f, 0.265f, 0.295f, 1f));
                            mat.SetFloat("_Metallic", 0.70f);
                            mat.SetFloat("_Glossiness", 0.52f);
                        }
                        else if (src.name == "Material.003")
                        {
                            mat.SetColor("_Color", new Color(0.86f, 0.68f, 0.16f, 1f));
                            mat.SetFloat("_Metallic", 0.42f);
                            mat.SetFloat("_Glossiness", 0.56f);
                        }
                        materialCache[key] = mat;
                        done.Add(mat);
                    }
                    source[i] = mat;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = source;
            }
            Debug.Log("[HardwareExternalModels] Tuned RTX 3080 material set, distinct materials=" + done.Count);
        }

        /// <summary>
        /// Each CPU tier shows its own downloaded retail processor: entry = Core i5-13600K, sweet spot = Core i7-14700K,
        /// flagship keeps the original intel_cpu package (Core i9-14900K). Every folder is described by obj/hw_parts.json.
        /// </summary>
        private static string CpuFolderForTier(int tier)
        {
            if (tier == 0) return "Assets/Models/intel_core_i5-13600k";
            if (tier == 1) return "Assets/Models/intel_core_i7_14700k";
            return "Assets/Models/intel_cpu";
        }

        /// <summary>
        /// Each RAM tier shows its own retail memory module: entry = Corsair Vengeance DDR4 RGB Pro (16GB DDR4),
        /// sweet spot = KLEVV FIT V DDR5 White (32GB DDR5), flagship keeps the original T-Force DDR5 kit (64GB DDR5).
        /// Every source kit was split down to a single DIMM because the game seats two copies (A2 / B2).
        /// </summary>
        private static string RamFolderForTier(int tier)
        {
            if (tier == 0) return "Assets/Models/ram_corsair_vengeance_ddr4_rgb_pro";
            if (tier == 1) return "Assets/Models/klevv_fit_v_ddr5_white_32gb";
            return "Assets/Models/ddr5_ram_-_teamgroup_t-force_black";
        }

        /// <summary>
        /// Each PSU tier shows its own retail power supply: entry keeps the Aerocool KCAS 500W (550W slot),
        /// sweet spot = Corsair CX750 ATX 3.1 White (750W), flagship = Corsair RM1000e (1000W).
        /// The two Corsair models are authored facing +Z (brand panel) with keepAxes so the branded side stays on the glass.
        /// </summary>
        private static string PsuFolderForTier(int tier)
        {
            if (tier == 0) return "Assets/Models/power_supply_aerocool_kcas_500w_atx";
            if (tier == 1) return "Assets/Models/corsair_cx750_atx31_white";
            return "Assets/Models/corsair_rm1000e_1000w";
        }

        /// <summary>Categories whose downloaded model is described by obj/hw_parts.json (generated by the glTF converter).</summary>
        private static readonly Dictionary<PartCategory, string> JsonFolders = new Dictionary<PartCategory, string>
        {
            { PartCategory.Storage, "Assets/Models/m.2_nvme_ssd_samsung_990_pro_1tb_3d_model" },
            { PartCategory.Cooler, "Assets/Models/noctua_nh-d15_cpu_cooler" },
            { PartCategory.Motherboard, "Assets/Models/maximus_vi_formula" },
        };

        [System.Serializable]
        private class HwPartMeta
        {
            public string file;
            public string texture;
            public float[] color;
            public float metallic;
            public float smoothness;
            public bool emissive;
            public float[] emissiveColor;
            public int tri;
        }

        [System.Serializable]
        private class HwPanelMeta
        {
            public HwPartMeta part;
            public float[] center;
            public float[] size;
        }

        [System.Serializable]
        private class HwModelMeta
        {
            public string name;
            public float[] center;
            public float[] size;
            public HwPartMeta[] parts;
            // Only the chassis carries a movable side panel; the converter splits it out of the merged meshes.
            public HwPanelMeta panel;
            // Keep the authored Unity axes instead of sorting extents (models whose branded side must stay on +Z).
            public bool keepAxes;
        }

        /// <summary>Builds a prefab body from a converted OBJ set. Scale comes from the procedural model, so slots keep fitting.</summary>
        private static bool BuildFromJson(string folder, PartCategory category, int tier, Transform root, HardwareDynamic dyn)
        {
            string metaPath = folder + "/obj/hw_parts.json";
            if (!File.Exists(metaPath)) return false;
            HwModelMeta meta;
            try { meta = JsonUtility.FromJson<HwModelMeta>(File.ReadAllText(metaPath)); }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[HardwareExternalModels] Cannot parse " + metaPath + ": " + ex.Message);
                return false;
            }
            if (meta == null || meta.parts == null || meta.parts.Length == 0) return false;

            var meshes = new List<Mesh>();
            var materials = new List<Material>();
            Bounds bounds = new Bounds();
            bool hasBounds = false;
            foreach (HwPartMeta part in meta.parts)
            {
                Mesh mesh = LoadMesh(folder + "/obj/" + part.file + ".obj");
                if (mesh == null)
                {
                    Debug.LogWarning("[HardwareExternalModels] Missing mesh " + folder + "/obj/" + part.file + ".obj — keeping the procedural " + category + ".");
                    return false;
                }
                meshes.Add(mesh);
                materials.Add(JsonMaterial(folder, part, category, dyn));
                if (!hasBounds) { bounds = mesh.bounds; hasBounds = true; }
                else bounds.Encapsulate(mesh.bounds);
            }
            if (!hasBounds) return false;

            Vector3 srcSize = bounds.size;
            Vector3 dstSize = MeasureProcedural(category, tier);
            float srcLongest = Mathf.Max(srcSize.x, Mathf.Max(srcSize.y, srcSize.z));
            float dstLongest = Mathf.Max(dstSize.x, Mathf.Max(dstSize.y, dstSize.z));
            if (srcLongest < 1e-5f || dstLongest < 1e-5f) return false;
            float scale = dstLongest / srcLongest;

            var model = new GameObject("External Model");
            model.transform.SetParent(root, false);
            model.transform.localRotation = meta.keepAxes ? Quaternion.identity : AlignAxes(srcSize, dstSize);
            model.transform.localScale = Vector3.one * scale;
            var pivot = new GameObject("Pivot");
            pivot.transform.SetParent(model.transform, false);
            pivot.transform.localPosition = -bounds.center;

            for (int i = 0; i < meshes.Count; i++)
            {
                var partGo = new GameObject(meta.parts[i].file);
                partGo.transform.SetParent(pivot.transform, false);
                partGo.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                var renderer = partGo.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = materials[i];
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            Debug.Log("[HardwareExternalModels] Built " + category + " tier " + tier + " from " + folder + " parts=" + meshes.Count +
                      " src=" + srcSize.ToString("F3") + " dst=" + dstSize.ToString("F3") + " rot=" + model.transform.localEulerAngles.ToString("F0") +
                      " scale=" + scale.ToString("F4"));
            return true;
        }

        /// <summary>Rotates the source so its longest/middle/shortest axes line up with the procedural model's axes.</summary>
        private static Quaternion AlignAxes(Vector3 src, Vector3 dst)
        {
            int[] so = OrderAxes(src);
            int[] dobj = OrderAxes(dst);
            var cols = new Vector3[3];
            for (int i = 0; i < 3; i++)
            {
                Vector3 target = Vector3.zero;
                target[dobj[i]] = 1f;
                cols[so[i]] = target;
            }
            var check = new Matrix4x4(cols[0], cols[1], cols[2], new Vector4(0f, 0f, 0f, 1f));
            if (check.determinant < 0f) cols[so[2]] = -cols[so[2]];
            return Quaternion.LookRotation(cols[2], cols[1]);
        }

        private static int[] OrderAxes(Vector3 v)
        {
            int[] idx = { 0, 1, 2 };
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2 - i; j++)
                    if (v[idx[j]] < v[idx[j + 1]])
                    {
                        int t = idx[j];
                        idx[j] = idx[j + 1];
                        idx[j + 1] = t;
                    }
            return idx;
        }

        /// <summary>Bounds of the procedural part the external mesh replaces, so both occupy the same slot.</summary>
        private static Vector3 MeasureProcedural(PartCategory category, int tier)
        {
            var temp = new GameObject("Measure // " + category);
            var tempDyn = temp.AddComponent<HardwareDynamic>();
            HardwareModels.BuildModel(category, temp.transform, tier, tempDyn, false, false);
            var bounds = new Bounds();
            bool has = false;
            foreach (Renderer renderer in temp.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || renderer.GetComponent<TextMesh>() != null) continue;
                if (!has) { bounds = renderer.bounds; has = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            Vector3 size = has ? bounds.size : Vector3.one;
            Object.DestroyImmediate(temp);
            return size;
        }

        private static Material JsonMaterial(string folder, HwPartMeta part, PartCategory category, HardwareDynamic dyn)
        {
            string key = folder + "/" + part.file;
            Material cached;
            if (materialCache.TryGetValue(key, out cached) && cached != null) return cached;

            Material mat;
            if (part.emissive)
            {
                Color emi = part.emissiveColor != null && part.emissiveColor.Length >= 3
                    ? new Color(part.emissiveColor[0], part.emissiveColor[1], part.emissiveColor[2])
                    : CategoryColor(category);
                mat = dyn != null
                    ? dyn.AddEmissive("EXT // " + part.file, emi, 1.2f)
                    : new Material(Kit.StandardShader);
            }
            else
            {
                mat = new Material(Kit.StandardShader);
                mat.name = "EXT " + category + " " + part.file;
                Texture2D tex = string.IsNullOrEmpty(part.texture) ? null : LoadTexture(part.texture);
                if (tex != null)
                {
                    mat.mainTexture = tex;
                    mat.SetColor("_Color", new Color(0.95f, 0.95f, 0.97f, 1f));
                }
                else
                {
                    Color c = part.color != null && part.color.Length >= 3 ? new Color(part.color[0], part.color[1], part.color[2]) : Color.white;
                    mat.SetColor("_Color", c);
                }
                mat.SetFloat("_Metallic", Mathf.Clamp01(part.metallic));
                mat.SetFloat("_Glossiness", Mathf.Clamp01(part.smoothness));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            materialCache[key] = mat;
            return mat;
        }

        /// <summary>
        /// Builds the chassis shell from a downloaded case model. It is scaled to the authored case height and centred on the
        /// CaseController origin so the interior mounting frame (motherboard, GPU, PSU bays) keeps lining up.
        /// </summary>
        public static GameObject BuildCase(string folder, float width, float height, float depth)
        {
            string metaPath = folder + "/obj/hw_parts.json";
            if (!File.Exists(metaPath)) return null;
            HwModelMeta meta;
            try { meta = JsonUtility.FromJson<HwModelMeta>(File.ReadAllText(metaPath)); }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[HardwareExternalModels] Cannot parse " + metaPath + ": " + ex.Message);
                return null;
            }
            if (meta == null || meta.parts == null || meta.parts.Length == 0) return null;

            var meshes = new List<Mesh>();
            var materials = new List<Material>();
            Bounds bounds = new Bounds();
            bool hasBounds = false;
            foreach (HwPartMeta part in meta.parts)
            {
                Mesh mesh = LoadMesh(folder + "/obj/" + part.file + ".obj");
                if (mesh == null) return null;
                meshes.Add(mesh);
                materials.Add(CaseMaterial(folder, part));
                if (!hasBounds) { bounds = mesh.bounds; hasBounds = true; }
                else bounds.Encapsulate(mesh.bounds);
            }
            if (!hasBounds || bounds.size.y < 1e-4f) return null;

            float scale = height / bounds.size.y;
            var shell = new GameObject("External Case Shell");
            // Sources already face -Z with the vented side toward the opener; keep the authored orientation.
            shell.transform.localScale = Vector3.one * scale;
            var pivot = new GameObject("Pivot");
            pivot.transform.SetParent(shell.transform, false);
            pivot.transform.localPosition = -bounds.center;
            for (int i = 0; i < meshes.Count; i++)
            {
                var partGo = new GameObject(meta.parts[i].file);
                partGo.transform.SetParent(pivot.transform, false);
                partGo.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                var renderer = partGo.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = materials[i];
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            BuildSidePanel(shell, pivot, folder, meta);
            Debug.Log("[HardwareExternalModels] Built case shell from " + folder + " parts=" + meshes.Count +
                      " src=" + bounds.size.ToString("F3") + " scale=" + scale.ToString("F4"));
            return shell;
        }

        /// <summary>
        /// The tempered glass side panel is exported separately so it can be lifted off the chassis and set back on later
        /// (PICO VR grab interaction). The mount keeps source-space units (it lives under the uniformly scaled pivot),
        /// so the panel stays flush while it is attached.
        /// </summary>
        private static void BuildSidePanel(GameObject shell, GameObject pivot, string folder, HwModelMeta meta)
        {
            if (meta.panel == null || meta.panel.part == null || string.IsNullOrEmpty(meta.panel.part.file)) return;
            Mesh mesh = LoadMesh(folder + "/obj/" + meta.panel.part.file + ".obj");
            if (mesh == null)
            {
                Debug.LogWarning("[HardwareExternalModels] Missing side panel mesh " + meta.panel.part.file + " — the shell stays sealed.");
                return;
            }
            Bounds pb = mesh.bounds;
            // Mount on the panel's own centre so the detach animation can tilt it naturally.
            Vector3 mountPos = pb.center;
            var mount = new GameObject(CaseController.SidePanelHingeName);
            mount.transform.SetParent(pivot.transform, false);
            mount.transform.localPosition = mountPos;

            var panelGo = new GameObject("Side Panel Glass");
            panelGo.transform.SetParent(mount.transform, false);
            panelGo.transform.localPosition = -mountPos;
            panelGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = panelGo.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CaseMaterial(folder, meta.panel.part);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;

            // Focus anchor sits just outside the glass so the reticle can target the panel without a physics collider.
            var focus = new GameObject(CaseController.SidePanelFocusName);
            focus.transform.SetParent(panelGo.transform, false);
            focus.transform.localPosition = pb.center + new Vector3(-0.035f, 0f, 0f);
            Debug.Log("[HardwareExternalModels] Side panel mount at " + mountPos.ToString("F3") + " size=" + pb.size.ToString("F3"));
        }

        private static Material CaseMaterial(string folder, HwPartMeta part)
        {
            string key = folder + "/case/" + part.file;
            Material cached;
            if (materialCache.TryGetValue(key, out cached) && cached != null) return cached;
            var mat = new Material(Kit.StandardShader);
            mat.name = "EXT CASE " + part.file;
            Texture2D tex = string.IsNullOrEmpty(part.texture) ? null : LoadTexture(part.texture);
            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.SetColor("_Color", new Color(0.95f, 0.95f, 0.97f, 1f));
            }
            else
            {
                Color c = part.color != null && part.color.Length >= 3 ? new Color(part.color[0], part.color[1], part.color[2]) : Color.white;
                mat.SetColor("_Color", VrReadableCaseColor(part.file, c));
            }
            mat.SetFloat("_Metallic", Mathf.Clamp01(part.metallic));
            mat.SetFloat("_Glossiness", Mathf.Clamp01(part.smoothness));
            if (part.file != null && part.file.IndexOf("LCD_dark_surface", System.StringComparison.OrdinalIgnoreCase) >= 0 && tex == null)
            {
                // The chassis' own LCD panel is a dead-black mirror in the source model. Left unlit it shows up as a
                // rectangular hole inside the case, so power it as a dim standby readout instead.
                mat.SetColor("_Color", new Color(0.020f, 0.030f, 0.045f, 1f));
                mat.SetFloat("_Metallic", 0f);
                mat.SetFloat("_Glossiness", 0.55f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.030f, 0.085f, 0.135f, 1f));
            }
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            materialCache[key] = mat;
            return mat;
        }

        /// <summary>
        /// The delivered A70 chassis ships physically black anodised/powder-coated finishes (albedo 0.01–0.04). Under
        /// the VR render profile (two pixel lights, shadows and realtime reflection probes off) those surfaces shade
        /// to pure black, so the whole interior — rear column, cable cover, inner walls — read as an empty hole with
        /// loose parts floating in it. Lift the darkest finishes into a readable graphite range (hue preserved) while
        /// the tempered-glass faces keep their dark tint.
        /// </summary>
        private static Color VrReadableCaseColor(string file, Color c)
        {
            string f = file ?? string.Empty;
            if (f.IndexOf("tempered", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                f.IndexOf("roof_glass", System.StringComparison.OrdinalIgnoreCase) >= 0) return c;
            float lum = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (lum <= 0.0005f) return c;
            float target = Mathf.Min(0.38f, 0.115f + lum * 1.6f);
            if (target <= lum) return c;
            float k = target / lum;
            return new Color(Mathf.Min(0.9f, c.r * k), Mathf.Min(0.9f, c.g * k), Mathf.Min(0.9f, c.b * k), c.a);
        }

        private static Mesh LoadMesh(string path)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            Mesh best = null;
            foreach (Object asset in assets)
            {
                var mesh = asset as Mesh;
                if (mesh == null) continue;
                if (best == null || mesh.vertexCount > best.vertexCount) best = mesh;
            }
            return best;
        }

        private static Material PartMaterial(ModelRecipe recipe, PartRecipe part, PartCategory category, HardwareDynamic dyn)
        {
            string key = recipe.folder + "/" + part.file;
            Material cached;
            if (materialCache.TryGetValue(key, out cached) && cached != null) return cached;

            Material mat;
            if (part.emissive)
            {
                Color accent = CategoryColor(category);
                mat = dyn != null ? dyn.AddEmissive("EXT // " + part.file, accent, part.emissionPower) : Kit.NewSolid("EXT // " + part.file, Color.black, 0f, 0.5f, accent, part.emissionPower);
            }
            else
            {
                mat = new Material(Kit.StandardShader);
                mat.name = "EXT " + category + " " + part.file;
                Texture2D tex = string.IsNullOrEmpty(part.texture) ? null : LoadTexture(part.texture);
                if (tex != null)
                {
                    mat.mainTexture = tex;
                    mat.SetColor("_Color", new Color(0.94f, 0.95f, 0.97f, 1f));
                }
                else
                {
                    mat.SetColor("_Color", part.color);
                }
                mat.SetFloat("_Metallic", part.metallic);
                mat.SetFloat("_Glossiness", part.smoothness);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            materialCache[key] = mat;
            return mat;
        }

        private static Texture2D LoadTexture(string path)
        {
            Texture2D tex;
            if (textureCache.TryGetValue(path, out tex)) return tex;
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) Debug.LogWarning("[HardwareExternalModels] Missing texture " + path);
            textureCache[path] = tex;
            return tex;
        }

        private static Color CategoryColor(PartCategory category)
        {
            return Catalog.CategoryColor(category);
        }
    }
}
