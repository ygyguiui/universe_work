using System;
using System.Collections.Generic;
using System.IO;
using Starforge;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Starforge.EditorTools
{
    /// <summary>
    /// Builds the floating AI companion prefab from the converted Miibot OBJ (tools/convert_miibot.py, lowest layer only).
    /// Output: Assets/Resources/Companions/Miibot.prefab. Also called automatically by the static world bake.
    /// The model is credited to itsmejhade (CC-BY-4.0) — keep the credit visible in any shared build.
    /// </summary>
    public static class CompanionModelBuilder
    {
        private const string ModelFolder = "Assets/Models/miibot_3d_model";
        private const string ObjPath = ModelFolder + "/obj/Miibot.obj";
        private const string MetaPath = ModelFolder + "/obj/miibot_meta.json";
        private const string TexPath = ModelFolder + "/textures/Material.001_baseColor.jpeg";
        private const string OutputFolder = "Assets/Resources/Companions";
        private const string MaterialFolder = OutputFolder + "/Materials";
        private const string PrefabPath = OutputFolder + "/Miibot.prefab";

        [Serializable]
        private class MiibotMeta
        {
            public string name;
            public int tris;
            public float heightUnits;
            public float prefabHeightMeters;
        }

        [MenuItem("STARFORGE/QA/Build Companion Prefab")]
        public static void Build()
        {
            if (!File.Exists(ObjPath))
            {
                Debug.LogWarning("[CompanionModelBuilder] " + ObjPath + " missing — run tools/convert_miibot.py first.");
                return;
            }
            AssetDatabase.Refresh();
            MiibotMeta meta = File.Exists(MetaPath) ? JsonUtility.FromJson<MiibotMeta>(File.ReadAllText(MetaPath)) : null;
            float heightUnits = meta != null && meta.heightUnits > 0.01f ? meta.heightUnits : 2.0f;
            float heightMeters = meta != null && meta.prefabHeightMeters > 0.01f ? meta.prefabHeightMeters : 0.48f;
            float scale = heightMeters / heightUnits;

            Mesh mesh = LoadMesh(ObjPath);
            if (mesh == null)
            {
                Debug.LogWarning("[CompanionModelBuilder] Could not load mesh from " + ObjPath);
                return;
            }

            Directory.CreateDirectory(OutputFolder);
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
            {
                Directory.CreateDirectory(MaterialFolder);
                AssetDatabase.Refresh();
            }

            string matPath = MaterialFolder + "/COMP_Miibot.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = Shader.Find("Standard");
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Metallic", 0.08f);
            mat.SetFloat("_Glossiness", 0.42f);
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            if (tex != null) mat.mainTexture = tex;
            EditorUtility.SetDirty(mat);

            var root = new GameObject("Miibot");
            root.transform.localScale = Vector3.one * scale;
            var go = new GameObject("Miibot Mesh");
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            if (prefab == null) throw new Exception("[CompanionModelBuilder] Could not save " + PrefabPath);
            Debug.Log("[CompanionModelBuilder] Saved " + PrefabPath + " (" + mesh.triangles.Length / 3 + " tris, scale " + scale.ToString("0.000") + ", height " + heightMeters.ToString("0.00") + " m).");
        }

        private static Mesh LoadMesh(string assetPath)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            Mesh best = null;
            foreach (Object asset in assets)
            {
                var mesh = asset as Mesh;
                if (mesh == null) continue;
                if (best == null || mesh.vertexCount > best.vertexCount) best = mesh;
            }
            return best;
        }
    }
}
