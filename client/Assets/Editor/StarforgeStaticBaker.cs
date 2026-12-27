using System;
using System.Collections.Generic;
using System.IO;
using Starforge;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Starforge.EditorTools
{
    /// <summary>
    /// One-time authoring pipeline: turns the procedural builders into a normal, fully editable Main.unity and persistent
    /// material/mesh/texture assets. Runtime Play never calls this pipeline or regenerates the 3D scene.
    /// Menu: STARFORGE/Bake Static World. Warning: rebuilding replaces manual edits to the generated scene.
    /// </summary>
    public static class StarforgeStaticBaker
    {
        private const string MainScenePath = "Assets/Scenes/Main.unity";
        private const string GeneratedRoot = "Assets/Generated";
        private const string GeneratedFolder = "Assets/Generated/StaticWorld";
        private static readonly Dictionary<int, string> savedPaths = new Dictionary<int, string>();
        private static readonly HashSet<string> usedFileNames = new HashSet<string>();
        private static readonly HashSet<string> skippedFontMaterials = new HashSet<string>();
        private static int savedMaterials, savedMeshes, savedTextures;

        [MenuItem("STARFORGE/Bake Static World (rebuilds Main scene)")]
        public static void BakeFromMenu()
        {
            if (EditorUtility.DisplayDialog("STARFORGE 静态世界烘焙", "将重新生成并用程序化世界覆盖 Main.unity 及其材质/网格/贴图资源。\n你已经手工做过的场景修改会被覆盖。是否继续？", "重新烘焙", "取消")) BakeInternal();
        }

        /// <summary>Dialog-free entry point so automated QA / CI can rebuild the baked scene.</summary>
        [MenuItem("STARFORGE/QA/Bake Static World (no prompt)")]
        public static void BakeWithoutPrompt()
        {
            BakeInternal();
        }

        public static void BakeInBatch()
        {
            try
            {
                BakeInternal();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void BakeInternal()
        {
            savedPaths.Clear();
            usedFileNames.Clear();
            skippedFontMaterials.Clear();
            savedMaterials = savedMeshes = savedTextures = 0;

            Directory.CreateDirectory(GeneratedRoot);
            if (AssetDatabase.IsValidFolder(GeneratedFolder)) AssetDatabase.DeleteAsset(GeneratedFolder);
            if (!AssetDatabase.IsValidFolder(GeneratedFolder)) AssetDatabase.CreateFolder(GeneratedRoot, "StaticWorld");
            Directory.CreateDirectory(GeneratedFolder + "/Textures");
            Directory.CreateDirectory(GeneratedFolder + "/Meshes");
            Directory.CreateDirectory(GeneratedFolder + "/Materials");
            AssetDatabase.Refresh();
            ToolModelBuilder.BuildAll();

            Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            foreach (GameObject existing in scene.GetRootGameObjects()) Object.DestroyImmediate(existing);

            var rootGo = new GameObject("STARFORGE Runtime");
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            var app = rootGo.AddComponent<CyberForgeApp>();
            app.EditorBuildWorldForBaking();
            Debug.Log("[StarforgeBaker] World generated in editor; persisting runtime-created resources...");
            BindPersistentScripts(rootGo);

            // TextMesh needs OS-dynamic fonts that Unity cannot serialize. Tag each label to restore its font in Edit/Play mode.
            var labels = rootGo.GetComponentsInChildren<TextMesh>(true);
            foreach (TextMesh tm in labels)
            {
                StaticWorldFontBinding binding = tm.GetComponent<StaticWorldFontBinding>();
                if (binding == null) binding = tm.gameObject.AddComponent<StaticWorldFontBinding>();
                binding.Configure(tm.font);
            }

            StaticSceneryBatcher.Apply(rootGo);
            PersistGeneratedAssets(rootGo);
            BuildHardwarePrefabs();

            // Rebind all editable references through Unity's serializer before saving.
            EditorUtility.SetDirty(app);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            bool ok = EditorSceneManager.SaveScene(scene, MainScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[StarforgeBaker] " + (ok ? "Saved " : "FAILED to save ") + MainScenePath + ". Saved " + savedMaterials + " materials, " + savedMeshes + " meshes, " + savedTextures + " textures. Root children=" + rootGo.transform.childCount + ".");
            if (!ok) throw new Exception("Failed to save baked Main scene.");
        }

        /// <summary>Authoring pipeline for B's deliverable: 15 editable part prefabs + tower cooler + Resources library used at runtime.</summary>
        private static void BuildHardwarePrefabs()
        {
            const string prefabDir = "Assets/Prefabs/Hardware";
            const string libraryPath = "Assets/Resources/HardwarePrefabLibrary.asset";
            if (AssetDatabase.IsValidFolder("Assets/Prefabs/Hardware")) AssetDatabase.DeleteAsset(prefabDir);
            if (AssetDatabase.IsValidFolder(prefabDir)) AssetDatabase.DeleteAsset(prefabDir);
            Directory.CreateDirectory(prefabDir);
            Directory.CreateDirectory("Assets/Resources");
            AssetDatabase.Refresh();
            if (File.Exists(libraryPath)) File.Delete(libraryPath);
            if (File.Exists(libraryPath + ".meta")) File.Delete(libraryPath + ".meta");
            HardwareExternalModels.ClearCache();

            var lib = ScriptableObject.CreateInstance<HardwarePrefabLibrary>();
            lib.models = new GameObject[Catalog.Categories.Length * 3];
            for (int c = 0; c < Catalog.Categories.Length; c++)
            {
                PartCategory category = Catalog.Categories[c];
                for (int tier = 0; tier < 3; tier++)
                {
                    PartSpec spec = Catalog.Parts[category][tier];
                    string fileName = category + "_" + SafeFile(spec.shortName);
                    var go = new GameObject(fileName);
                    var dyn = go.AddComponent<HardwareDynamic>();
                    // Editor-only authoring call. Runtime code never invokes BuildModel; it instantiates these prefabs.
                    // Categories with a downloaded real-product mesh use it; everything else stays procedural.
                    if (!HardwareExternalModels.TryBuild(category, go.transform, dyn, tier))
                        HardwareModels.BuildModel(category, go.transform, tier, dyn, false, true);
                    PersistGeneratedAssets(go);
                    string path = prefabDir + "/" + fileName + ".prefab";
                    GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
                    if (prefab == null) throw new Exception("Could not save hardware prefab " + path);
                    lib.models[c * 3 + tier] = prefab;
                    Object.DestroyImmediate(go);
                }
            }
            // Separate editable tower-cooler prefab used only when the CPU is installed in the chassis. The bench/hand show the CPU package itself.
            var coolerGo = new GameObject("CPU_AURORA_TowerCooler");
            var coolerDyn = coolerGo.AddComponent<HardwareDynamic>();
            HardwareModels.AddCaseCooler(coolerGo.transform, Catalog.CategoryColor(PartCategory.CPU), coolerDyn);
            PersistGeneratedAssets(coolerGo);
            GameObject coolerPrefab = PrefabUtility.SaveAsPrefabAsset(coolerGo, prefabDir + "/CPU_AURORA_TowerCooler.prefab");
            lib.cpuTowerCooler = coolerPrefab;
            Object.DestroyImmediate(coolerGo);

            AssetDatabase.CreateAsset(lib, libraryPath);
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Downloaded chassis: save it as a prefab and swap it into the baked hero case, keeping interior mounts intact.
            GameObject caseShell = HardwareExternalModels.BuildCase("Assets/Models/thermalright_a70_vision_black__pc_case", CaseController.Width, CaseController.Height, CaseController.Depth);
            if (caseShell != null)
            {
                PersistGeneratedAssets(caseShell);
                GameObject casePrefab = PrefabUtility.SaveAsPrefabAsset(caseShell, prefabDir + "/CASE_A70_EXTERNAL.prefab");
                Object.DestroyImmediate(caseShell);
                if (casePrefab != null)
                {
                    CaseController[] cabinets = Object.FindObjectsOfType<CaseController>();
                    for (int i = 0; i < cabinets.Length; i++) cabinets[i].ApplyExternalShell(casePrefab);
                    Debug.Log("[StarforgeBaker] Applied external chassis shell to " + cabinets.Length + " case(s).");
                }
            }

            // Player hands: robotic prosthetic arm glTF converted to rigid segments (Assets/Resources/Hands/ProstheticArm.prefab).
            HandModelBuilder.Build();
            // Floating AI companion shell: Miibot glTF reduced to its lowest layer (Assets/Resources/Companions/Miibot.prefab).
            CompanionModelBuilder.Build();

            Debug.Log("[StarforgeBaker] Saved 15 hardware prefabs + 1 tower cooler prefab under " + prefabDir + " and manifest " + libraryPath);
        }

        /// <summary>
        /// Rebuilds only the three CPU prefabs (and their EXT_CPU_* materials) from the current retail models and refreshes
        /// HardwarePrefabLibrary, without touching the baked Main scene or any other hardware prefab.
        /// Menu: STARFORGE/QA/Rebuild CPU Prefabs.
        /// </summary>
        [MenuItem("STARFORGE/QA/Rebuild CPU Prefabs")]
        public static void RebuildCpuPrefabs()
        {
            RebuildCategoryPrefabs(PartCategory.CPU, "CPU", "CPU_AURORA_TowerCooler");
        }

        /// <summary>
        /// Rebuilds only the three RAM prefabs (and their EXT_RAM_* materials) from the current retail memory kits and
        /// refreshes HardwarePrefabLibrary, without touching the baked Main scene or any other hardware prefab.
        /// Menu: STARFORGE/QA/Rebuild RAM Prefabs.
        /// </summary>
        [MenuItem("STARFORGE/QA/Rebuild RAM Prefabs")]
        public static void RebuildRamPrefabs()
        {
            RebuildCategoryPrefabs(PartCategory.RAM, "RAM", null);
        }

        /// <summary>
        /// Rebuilds the three PSU prefabs (and their EXT_PSU_* materials) from the retail power supplies and refreshes
        /// HardwarePrefabLibrary, without touching the baked Main scene or any other hardware prefab.
        /// Menu: STARFORGE/QA/Rebuild PSU Prefabs.
        /// </summary>
        [MenuItem("STARFORGE/QA/Rebuild PSU Prefabs")]
        public static void RebuildPsuPrefabs()
        {
            RebuildCategoryPrefabs(PartCategory.PSU, "PSU", null);
        }

        private static void RebuildCategoryPrefabs(PartCategory category, string prefix, string keepPrefabName)
        {
            const string prefabDir = "Assets/Prefabs/Hardware";
            const string libraryPath = "Assets/Resources/HardwarePrefabLibrary.asset";
            var lib = AssetDatabase.LoadAssetAtPath<HardwarePrefabLibrary>(libraryPath);
            if (lib == null) throw new Exception("Missing " + libraryPath);
            int c = Array.IndexOf(Catalog.Categories, category);
            if (c < 0) throw new Exception(category + " category missing from Catalog.Categories.");
            if (lib.models == null || lib.models.Length != Catalog.Categories.Length * 3) lib.models = new GameObject[Catalog.Categories.Length * 3];

            var newNames = new HashSet<string>();
            for (int tier = 0; tier < 3; tier++) newNames.Add(prefix + "_" + SafeFile(Catalog.Parts[category][tier].shortName));

            string[] existing = AssetDatabase.FindAssets("t:Prefab", new[] { prefabDir });
            for (int i = 0; i < existing.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(existing[i]);
                string name = Path.GetFileNameWithoutExtension(path);
                if (name.StartsWith(prefix + "_") && name != keepPrefabName && !newNames.Contains(name)) AssetDatabase.DeleteAsset(path);
            }
            // The previous materials of this category are only referenced by the prefabs being rebuilt; drop them so the
            // new materials reuse the same EXT_<category>_* asset names instead of accumulating __2 duplicates.
            string materialPrefix = "EXT_" + prefix + "_";
            string[] mats = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Generated/StaticWorld/Materials" });
            for (int i = 0; i < mats.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(mats[i]);
                string name = Path.GetFileNameWithoutExtension(path);
                if (name.StartsWith(materialPrefix)) AssetDatabase.DeleteAsset(path);
            }
            // Flush the deletions so the persisted materials get clean names instead of AllocatePath suffixes.
            AssetDatabase.Refresh();

            HardwareExternalModels.ClearCache();
            savedPaths.Clear();
            usedFileNames.Clear();
            skippedFontMaterials.Clear();
            savedMaterials = savedMeshes = savedTextures = 0;

            for (int tier = 0; tier < 3; tier++)
            {
                PartSpec spec = Catalog.Parts[category][tier];
                string fileName = prefix + "_" + SafeFile(spec.shortName);
                var go = new GameObject(fileName);
                var dyn = go.AddComponent<HardwareDynamic>();
                if (!HardwareExternalModels.TryBuild(category, go.transform, dyn, tier))
                {
                    Object.DestroyImmediate(go);
                    throw new Exception("Could not build external " + category + " model for tier " + tier + " (" + spec.name + ").");
                }
                PersistGeneratedAssets(go);
                string path = prefabDir + "/" + fileName + ".prefab";
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
                Object.DestroyImmediate(go);
                if (prefab == null) throw new Exception("Could not save hardware prefab " + path);
                lib.models[c * 3 + tier] = prefab;
                Debug.Log("[StarforgeBaker] Rebuilt " + path + " for " + spec.name + ".");
            }

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[StarforgeBaker] Rebuilt " + prefix + " prefabs: " + savedMaterials + " materials, " + savedMeshes + " meshes, " + savedTextures + " textures.");
        }

        private static string SafeFile(string text)
        {
            if (string.IsNullOrEmpty(text)) return "Hardware";
            char[] chars = text.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '-' && chars[i] != '_') chars[i] = '_';
            return new string(chars);
        }

        /// <summary>
        /// AddComponent from an executeMethod can capture an in-memory MonoScript handle. Rebind every component's m_Script
        /// to its real .cs asset so the saved scene has stable GUID references and components survive a domain reload.
        /// </summary>
        private static void BindPersistentScripts(GameObject root)
        {
            var byType = new Dictionary<Type, MonoScript>();
            foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/Scripts" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (script == null) continue;
                Type type = script.GetClass();
                if (type != null) byType[type] = script;
            }
            int fixedCount = 0;
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform) continue;
                var so = new SerializedObject(c);
                SerializedProperty scriptProp = so.FindProperty("m_Script");
                if (scriptProp == null) continue;
                var current = scriptProp.objectReferenceValue as MonoScript;
                if (current != null && !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(current))) continue;
                MonoScript persistent;
                if (byType.TryGetValue(c.GetType(), out persistent))
                {
                    scriptProp.objectReferenceValue = persistent;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    fixedCount++;
                }
                else Debug.LogWarning("[StarforgeBaker] No MonoScript asset found for " + c.GetType().FullName);
            }
            Debug.Log("[StarforgeBaker] Rebound " + fixedCount + " embedded MonoScript references to persistent assets.");
        }

        private static void PersistGeneratedAssets(GameObject root)
        {
            var materials = new HashSet<Material>();
            var meshes = new HashSet<Mesh>();
            var textures = new HashSet<Texture>();

            // Walk every serialized component property so references held only by scripts (e.g. ScreenDisplay.onMaterial,
            // HardwareDynamic lists) are captured too — not just what is assigned to a renderer at this instant.
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
            {
                if (component == null) continue;
                if (component is TextMesh) continue; // dynamic font is restored by StaticWorldFontBinding
                var so = new SerializedObject(component);
                SerializedProperty p = so.GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                    Object value = p.objectReferenceValue;
                    if (value == null) continue;
                    if (value is Material m)
                    {
                        if (m.shader != null && m.shader.name == "GUI/Text Shader") skippedFontMaterials.Add(m.name);
                        else materials.Add(m);
                    }
                    else if (value is Mesh mesh) meshes.Add(mesh);
                    else if (value is Texture tex) textures.Add(tex);
                }
            }

            // Gather textures referenced by material shader properties first (main, emission, normal, detail, etc.).
            foreach (Material mat in materials)
            {
                if (mat == null || IsAsset(mat)) continue;
                Shader sh = mat.shader;
                if (sh == null) continue;
                int count = sh.GetPropertyCount();
                for (int i = 0; i < count; i++)
                {
                    if (sh.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Texture) continue;
                    Texture tex = mat.GetTexture(sh.GetPropertyName(i));
                    if (tex != null && !IsAsset(tex)) textures.Add(tex);
                }
            }

            foreach (Texture texture in textures)
            {
                if (texture == null || IsAsset(texture)) continue;
                string path = AllocatePath("Textures", texture.name, texture.GetType().Name, ".asset");
                AssetDatabase.CreateAsset(texture, path);
                savedPaths[texture.GetInstanceID()] = path;
                savedTextures++;
            }

            foreach (Mesh mesh in meshes)
            {
                if (mesh == null || IsAsset(mesh)) continue;
                string path = AllocatePath("Meshes", mesh.name, "Mesh", ".asset");
                AssetDatabase.CreateAsset(mesh, path);
                savedPaths[mesh.GetInstanceID()] = path;
                savedMeshes++;
            }

            foreach (Material mat in materials)
            {
                if (mat == null || IsAsset(mat)) continue;
                string path = AllocatePath("Materials", mat.name, "Mat", ".mat");
                AssetDatabase.CreateAsset(mat, path);
                savedPaths[mat.GetInstanceID()] = path;
                savedMaterials++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[StarforgeBaker] Persist pass: materials=" + materials.Count + " meshes=" + meshes.Count + " textures=" + textures.Count + " textLabels=" + root.GetComponentsInChildren<TextMesh>(true).Length + " skippedFontMaterials=" + skippedFontMaterials.Count);
        }

        private static bool IsAsset(Object obj)
        {
            return obj != null && !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(obj));
        }

        private static string AllocatePath(string subfolder, string rawName, string fallback, string extension)
        {
            string dir = GeneratedFolder + "/" + subfolder;
            Directory.CreateDirectory(dir);
            string clean = string.IsNullOrWhiteSpace(rawName) ? fallback : rawName.Trim();
            char[] chars = clean.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '-') chars[i] = '_';
            }
            clean = new string(chars).Trim('_');
            if (clean.Length == 0) clean = fallback;
            if (clean.Length > 80) clean = clean.Substring(0, 80);
            string candidate = dir + "/" + clean;
            int suffix = 2;
            while (!usedFileNames.Add(candidate.ToLowerInvariant()) || File.Exists(candidate + extension))
            {
                candidate = dir + "/" + clean + "__" + (suffix++);
            }
            return candidate + extension;
        }
    }
}
