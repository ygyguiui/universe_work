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
    /// Builds the player's robotic prosthetic arm prefab from the converted glTF parts (tools/convert_prosthetic_arm.py).
    /// The model is a rigid-segment robot: every mesh is skinned to one bone, so the prefab is a plain transform
    /// hierarchy with a MeshRenderer per segment plus a HandModel component holding the open / fist rotations.
    /// Output: Assets/Resources/Hands/ProstheticArm.prefab. Also called automatically by the static world bake.
    /// </summary>
    public static class HandModelBuilder
    {
        private const string Folder = "Assets/Models/robotic_prosthetic_arm";
        private const string ObjFolder = Folder + "/obj";
        private const string OutputFolder = "Assets/Resources/Hands";
        private const string MaterialFolder = OutputFolder + "/Materials";
        private const string PrefabPath = OutputFolder + "/ProstheticArm.prefab";
        private const string WristBone = "Bone.002_02";

        [Serializable]
        private class BoneMeta
        {
            public string name;
            public string parent;
            public float[] pos;
            public float[] rot;
            public float[] scale;
        }

        [Serializable]
        private class PartMeta
        {
            public string file;
            public string bone;
            public string material;
            public int tris;
        }

        [Serializable]
        private class MatMeta
        {
            public string name;
            public string baseColor;
            public string metalRough;
            public string normal;
            public string emissive;
            public float[] emissiveFactor;
            public bool doubleSided;
        }

        [Serializable]
        private class HandMeta
        {
            public string name;
            public BoneMeta[] bones;
            public PartMeta[] parts;
            public MatMeta[] materials;
            public string[] fistBones;
            public float[] fistRotFlat;
        }

        [MenuItem("STARFORGE/QA/Build Hand Prefab")]
        public static void Build()
        {
            string metaPath = ObjFolder + "/hand_meta.json";
            if (!File.Exists(metaPath))
            {
                Debug.LogWarning("[HandModelBuilder] " + metaPath + " missing — run tools/convert_prosthetic_arm.py first.");
                return;
            }
            AssetDatabase.Refresh();
            HandMeta meta = JsonUtility.FromJson<HandMeta>(File.ReadAllText(metaPath));
            if (meta == null || meta.bones == null || meta.parts == null) return;

            Directory.CreateDirectory(OutputFolder);
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
            {
                Directory.CreateDirectory(MaterialFolder);
                AssetDatabase.Refresh();
            }

            Dictionary<string, Material> materials = BuildMaterials(meta);

            var root = new GameObject("ProstheticArm");
            var boneByMeta = new Dictionary<string, Transform>();
            foreach (BoneMeta bone in meta.bones)
            {
                if (bone == null || string.IsNullOrEmpty(bone.name)) continue;
                var go = new GameObject(bone.name);
                Transform parent = root.transform;
                if (!string.IsNullOrEmpty(bone.parent) && boneByMeta.ContainsKey(bone.parent)) parent = boneByMeta[bone.parent];
                go.transform.SetParent(parent, false);
                go.transform.localPosition = ToVector(bone.pos);
                go.transform.localRotation = ToQuaternion(bone.rot);
                go.transform.localScale = bone.scale != null && bone.scale.Length >= 3 ? ToVector(bone.scale) : Vector3.one;
                boneByMeta[bone.name] = go.transform;
            }

            int added = 0;
            int skipped = 0;
            foreach (PartMeta part in meta.parts)
            {
                // The full upper arm is kept in the source model but hidden here: first-person / VR hands only need the forearm.
                if (part.material == "UpperArm")
                {
                    skipped++;
                    continue;
                }
                Mesh mesh = LoadMesh(ObjFolder + "/" + part.file + ".obj");
                if (mesh == null)
                {
                    Debug.LogWarning("[HandModelBuilder] Missing mesh " + part.file + ".obj");
                    continue;
                }
                Transform bone;
                if (!boneByMeta.TryGetValue(part.bone, out bone)) bone = root.transform;
                var go = new GameObject(part.file);
                go.transform.SetParent(bone, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                Material mat;
                if (materials.TryGetValue(part.material, out mat)) renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                added++;
            }

            var hand = root.AddComponent<HandModel>();
            Transform wrist;
            if (boneByMeta.TryGetValue(WristBone, out wrist))
            {
                hand.wrist = wrist;
                hand.wristRestLocal = root.transform.InverseTransformPoint(wrist.position);
            }
            var gripBones = new List<Transform>();
            var openRots = new List<Quaternion>();
            var gripRots = new List<Quaternion>();
            if (meta.fistBones != null && meta.fistRotFlat != null)
            {
                for (int i = 0; i < meta.fistBones.Length; i++)
                {
                    Transform b;
                    if (!boneByMeta.TryGetValue(meta.fistBones[i], out b)) continue;
                    int o = i * 4;
                    if (o + 3 >= meta.fistRotFlat.Length) break;
                    gripBones.Add(b);
                    openRots.Add(b.localRotation);
                    gripRots.Add(new Quaternion(meta.fistRotFlat[o], meta.fistRotFlat[o + 1], meta.fistRotFlat[o + 2], meta.fistRotFlat[o + 3]));
                }
            }
            hand.gripBones = gripBones.ToArray();
            hand.openRot = openRots.ToArray();
            hand.gripRot = gripRots.ToArray();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            if (prefab == null) throw new Exception("[HandModelBuilder] Could not save " + PrefabPath);
            Debug.Log("[HandModelBuilder] Saved " + PrefabPath + " (" + added + " rigid parts, " + skipped + " upper-arm parts hidden, " + gripBones.Count + " pose bones).");
        }

        private static Dictionary<string, Material> BuildMaterials(HandMeta meta)
        {
            var result = new Dictionary<string, Material>();
            if (meta.materials == null) return result;
            foreach (MatMeta mm in meta.materials)
            {
                if (mm == null || string.IsNullOrEmpty(mm.name)) continue;
                string matPath = MaterialFolder + "/ARM_" + mm.name + ".mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(Shader.Find("Standard"));
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                mat.shader = Shader.Find("Standard");
                bool soft = mm.name == "Hand" || mm.name == "Fingers";
                mat.SetColor("_Color", Color.white);
                mat.SetFloat("_Metallic", soft ? 0.74f : 0.86f);
                mat.SetFloat("_Glossiness", soft ? 0.58f : 0.64f);
                // Left hand is rendered by mirroring the right arm; double-sided rendering keeps the mirrored winding visible.
                mat.SetFloat("_Cull", mm.doubleSided ? 0f : 2f);
                mat.mainTexture = LoadTexture(mm.baseColor);
                if (!string.IsNullOrEmpty(mm.emissive))
                {
                    Texture2D em = LoadTexture(mm.emissive);
                    if (em != null)
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetTexture("_EmissionMap", em);
                        mat.SetColor("_EmissionColor", new Color(0.85f, 0.92f, 1f) * 1.35f);
                    }
                }
                EditorUtility.SetDirty(mat);
                result[mm.name] = mat;
            }
            return result;
        }

        private static Texture2D LoadTexture(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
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

        private static Vector3 ToVector(float[] v)
        {
            return v != null && v.Length >= 3 ? new Vector3(v[0], v[1], v[2]) : Vector3.zero;
        }

        private static Quaternion ToQuaternion(float[] q)
        {
            return q != null && q.Length >= 4 ? new Quaternion(q[0], q[1], q[2], q[3]) : Quaternion.identity;
        }
    }
}
