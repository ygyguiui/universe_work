using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Starforge.EditorTools
{
    /// <summary>
    /// Turns the downloaded Sketchfab screwdriver + screw glTF assets into clean single-mesh prefabs under
    /// Resources/Tools with real-world pivots, fixed orientation and packed Standard materials.
    /// Source credits: "Low Poly Screw Driver" by TheoClarke (CC-BY-4.0) and "Just a screw" by XialiMu.Bell (CC-BY-4.0).
    /// </summary>
    public static class ToolModelBuilder
    {
        private const string ToolsFolder = "Assets/Resources/Tools";
        private const string MaterialsFolder = ToolsFolder + "/Materials";
        private const string DriverSource = "Assets/Models/low_poly_screw_driver/tool.obj";
        private const string ScrewSource = "Assets/Models/just_a_screw/tool.obj";
        private const float ScrewCanonicalHeadDiameter = 0.03f;

        [MenuItem("STARFORGE/QA/Build Tool Prefabs")]
        public static void BuildAll()
        {
            if (!AssetDatabase.IsValidFolder(ToolsFolder)) AssetDatabase.CreateFolder("Assets/Resources", "Tools");
            if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder(ToolsFolder, "Materials");

            Material driverMat = BuildMaterial("Driver", "Driver", 512, false, null);
            Material screwMat = BuildMaterial("Screw", "Screw", 256, true, null);
            Material screwDoneMat = BuildMaterial("Screw_Done", "Screw", 256, true, screwMat);

            BuildDriverPrefab(driverMat);
            BuildScrewPrefab(screwMat);
            AssetDatabase.SaveAssets();
            Debug.Log("[ToolModelBuilder] Built Resources/Tools/Screwdriver.prefab and Screw.prefab (driver=" +
                      (driverMat != null) + ", screw=" + (screwMat != null) + ", done=" + (screwDoneMat != null) + ").");
        }

        private static Matrix4x4 MatrixFrom(Transform root, Transform target)
        {
            var chain = new List<Transform>();
            Transform t = target;
            while (t != null && t != root)
            {
                chain.Add(t);
                t = t.parent;
            }
            Matrix4x4 m = Matrix4x4.identity;
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                Transform tr = chain[i];
                m *= Matrix4x4.TRS(tr.localPosition, tr.localRotation, tr.localScale);
            }
            return m;
        }

        private static void AnalyzeLongAxis(Vector3[] points, out Vector3 axisDir, out Vector3 tipDir, out Bounds bounds)
        {
            bounds = new Bounds(points[0], Vector3.zero);
            for (int i = 1; i < points.Length; i++) bounds.Encapsulate(points[i]);
            Vector3 size = bounds.size;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
            float min = bounds.min[axis];
            float max = bounds.max[axis];
            float span = Mathf.Max(max - min, 1e-5f);
            float minRadius = 0f;
            float maxRadius = 0f;
            for (int i = 0; i < points.Length; i++)
            {
                float c = points[i][axis];
                float radial = 0f;
                if (axis == 0) radial = Mathf.Sqrt(points[i].y * points[i].y + points[i].z * points[i].z);
                else if (axis == 1) radial = Mathf.Sqrt(points[i].x * points[i].x + points[i].z * points[i].z);
                else radial = Mathf.Sqrt(points[i].x * points[i].x + points[i].y * points[i].y);
                float norm = (c - min) / span;
                if (norm < 0.25f) minRadius = Mathf.Max(minRadius, radial);
                if (norm > 0.75f) maxRadius = Mathf.Max(maxRadius, radial);
            }
            Vector3 axisVector = axis == 0 ? Vector3.right : (axis == 1 ? Vector3.up : Vector3.forward);
            // The wider end is the handle (driver) or the head (screw).
            tipDir = maxRadius >= minRadius ? axisVector : -axisVector;
            axisDir = axisVector;
        }

        private static Vector3[] Reorient(Vector3[] points, Vector3 zAxis, out float minZ, out float maxZ, out float widthX, out float widthY)
        {
            // Build an orthonormal frame with +Z along the requested axis.
            Vector3 xAxis = Vector3.Cross(Vector3.up, zAxis);
            if (xAxis.sqrMagnitude < 1e-4f) xAxis = Vector3.Cross(Vector3.right, zAxis);
            xAxis.Normalize();
            Vector3 yAxis = Vector3.Cross(zAxis, xAxis);
            Vector3[] result = new Vector3[points.Length];
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                Vector3 q = new Vector3(Vector3.Dot(p, xAxis), Vector3.Dot(p, yAxis), Vector3.Dot(p, zAxis));
                result[i] = q;
                if (q.x < minX) minX = q.x;
                if (q.x > maxX) maxX = q.x;
                if (q.y < minY) minY = q.y;
                if (q.y > maxY) maxY = q.y;
                if (q.z < lo) lo = q.z;
                if (q.z > hi) hi = q.z;
            }
            minZ = lo; maxZ = hi; widthX = maxX - minX; widthY = maxY - minY;
            return result;
        }

        private static void BuildDriverPrefab(Material material)
        {
            ObjData obj = LoadObj(DriverSource);
            if (obj == null || obj.positions.Length == 0)
            {
                Debug.LogWarning("[ToolModelBuilder] Driver source missing: " + DriverSource + " (run python tools/convert_tool_models.py).");
                return;
            }
            Vector3[] raw = obj.positions;
            // AnalyzeLongAxis reports the wider end (the handle); the reusable prefab must have its tip along +Z.
            AnalyzeLongAxis(raw, out _, out Vector3 handleDir, out _);
            Vector3[] ordered = Reorient(raw, -handleDir, out float minZ, out float maxZ, out float widthX, out float widthY);
            float length = maxZ - minZ;
            float scale = 0.24f / Mathf.Max(length, 1e-4f);
            float gripZ = minZ + length * 0.32f;
            // Centre the grip cross-section on the handle end so the tool rotates around its own shaft.
            float cx = 0f, cy = 0f; int cn = 0;
            for (int i = 0; i < ordered.Length; i++)
            {
                if (ordered[i].z <= minZ + length * 0.30f) { cx += ordered[i].x; cy += ordered[i].y; cn++; }
            }
            if (cn > 0) { cx /= cn; cy /= cn; }
            Vector3[] finalPoints = new Vector3[ordered.Length];
            for (int i = 0; i < ordered.Length; i++)
            {
                finalPoints[i] = new Vector3((ordered[i].x - cx) * scale, (ordered[i].y - cy) * scale, (ordered[i].z - gripZ) * scale);
            }
            Mesh mesh = BuildToolMesh("ScrewdriverMesh", finalPoints, obj.uvs, obj.triangles);
            SaveMeshAsset(mesh, ToolsFolder + "/ScrewdriverMesh.asset");
            SaveToolPrefab("Screwdriver", mesh, material, ToolsFolder + "/Screwdriver.prefab");
            Debug.Log("[ToolModelBuilder] Screwdriver length=0.240m gripOffset=" + ((gripZ - minZ) / length).ToString("F2") + " headWidth=" + widthX.ToString("F2") + "x" + widthY.ToString("F2"));
        }

        private static void BuildScrewPrefab(Material material)
        {
            ObjData obj = LoadObj(ScrewSource);
            if (obj == null || obj.positions.Length == 0)
            {
                Debug.LogWarning("[ToolModelBuilder] Screw source missing: " + ScrewSource + " (run python tools/convert_tool_models.py).");
                return;
            }
            Vector3[] raw = obj.positions;
            AnalyzeLongAxis(raw, out _, out Vector3 headDir, out _);
            Vector3[] ordered = Reorient(raw, headDir, out float minZ, out float maxZ, out float widthX, out float widthY);
            float headDiameter = Mathf.Max(widthX, widthY);
            float scale = ScrewCanonicalHeadDiameter / Mathf.Max(headDiameter, 1e-5f);
            float bx = 0f, by = 0f, bxn = 0f, byn = 0f;
            for (int i = 0; i < ordered.Length; i++) { bx += ordered[i].x; by += ordered[i].y; bxn++; byn++; }
            bx = bxn > 0 ? bx / bxn : 0f;
            by = byn > 0 ? by / byn : 0f;
            Vector3[] finalPoints = new Vector3[ordered.Length];
            for (int i = 0; i < ordered.Length; i++)
            {
                finalPoints[i] = new Vector3((ordered[i].x - bx) * scale, (ordered[i].y - by) * scale, (ordered[i].z - maxZ) * scale);
            }
            Mesh mesh = BuildToolMesh("ScrewMesh", finalPoints, obj.uvs, obj.triangles);
            SaveMeshAsset(mesh, ToolsFolder + "/ScrewMesh.asset");
            SaveToolPrefab("Screw", mesh, material, ToolsFolder + "/Screw.prefab");
            Debug.Log("[ToolModelBuilder] Screw headDiameter=0.030m length=" + ((maxZ - minZ) * scale).ToString("F4") + "m");
        }

        private sealed class ObjData
        {
            public Vector3[] positions;
            public Vector2[] uvs;
            public int[] triangles;
        }

        private static ObjData LoadObj(string path)
        {
            if (!File.Exists(path)) return null;
            var rawPositions = new List<Vector3>();
            var rawUvs = new List<Vector2>();
            var outPositions = new List<Vector3>();
            var outUvs = new List<Vector2>();
            var triangles = new List<int>();
            var vertexMap = new Dictionary<string, int>();
            string[] lines = File.ReadAllLines(path);
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] parts = line.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;
                if (parts[0] == "v" && parts.Length >= 4)
                {
                    float x, y, z;
                    if (float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x) &&
                        float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y) &&
                        float.TryParse(parts[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out z))
                        rawPositions.Add(new Vector3(x, y, z));
                }
                else if (parts[0] == "vt" && parts.Length >= 3)
                {
                    float u, v;
                    if (float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out u) &&
                        float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
                        rawUvs.Add(new Vector2(u, v));
                }
                else if (parts[0] == "f" && parts.Length >= 4)
                {
                    int first = -1;
                    int second = -1;
                    for (int i = 1; i < parts.Length; i++)
                    {
                        string key = parts[i];
                        int idx;
                        if (!vertexMap.TryGetValue(key, out idx))
                        {
                            string[] ids = key.Split('/');
                            int vi;
                            int ui = -1;
                            if (!int.TryParse(ids[0], out vi) || vi < 1 || vi > rawPositions.Count) continue;
                            if (ids.Length > 1 && ids[1].Length > 0) int.TryParse(ids[1], out ui);
                            idx = outPositions.Count;
                            outPositions.Add(rawPositions[vi - 1]);
                            outUvs.Add(ui >= 1 && ui <= rawUvs.Count ? rawUvs[ui - 1] : Vector2.zero);
                            vertexMap[key] = idx;
                        }
                        // Fan-triangulate in case a face has more than three corners.
                        if (i == 1) first = idx;
                        else if (i == 2) second = idx;
                        else
                        {
                            triangles.Add(first);
                            triangles.Add(second);
                            triangles.Add(idx);
                            second = idx;
                        }
                    }
                }
            }
            if (outPositions.Count == 0) return null;
            return new ObjData { positions = outPositions.ToArray(), uvs = outUvs.ToArray(), triangles = triangles.ToArray() };
        }

        /// <summary>
        /// Builds the prefab mesh as a two-sided solid: the imported OBJ shells are open single-sided surfaces, so a
        /// mirrored copy (duplicated vertices + reversed winding) is baked in here. Without it the screw / screwdriver
        /// turn see-through from behind as soon as the camera moves around them.
        /// </summary>
        private static Mesh BuildToolMesh(string name, Vector3[] positions, Vector2[] uvs, int[] triangles)
        {
            int n = positions.Length;
            int triCount = triangles.Length - triangles.Length % 3;
            var verts = new Vector3[n * 2];
            var allUvs = new Vector2[n * 2];
            System.Array.Copy(positions, 0, verts, 0, n);
            System.Array.Copy(positions, 0, verts, n, n);
            System.Array.Copy(uvs, 0, allUvs, 0, n);
            System.Array.Copy(uvs, 0, allUvs, n, n);
            var allTris = new int[triCount * 2];
            for (int t = 0; t < triCount; t += 3)
            {
                allTris[t] = triangles[t];
                allTris[t + 1] = triangles[t + 1];
                allTris[t + 2] = triangles[t + 2];
                int back = triCount + t;
                allTris[back] = triangles[t] + n;
                allTris[back + 1] = triangles[t + 2] + n;
                allTris[back + 2] = triangles[t + 1] + n;
            }
            Mesh mesh = new Mesh { name = name + " (Double Sided)" };
            mesh.indexFormat = verts.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = verts;
            mesh.uv = allUvs;
            mesh.triangles = allTris;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void SaveMeshAsset(Mesh mesh, string path)
        {
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
        }

        private static void SaveToolPrefab(string name, Mesh mesh, Material material, string path)
        {
            var root = new GameObject(name);
            var model = new GameObject("Model");
            model.transform.SetParent(root.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = model.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        private static Material BuildMaterial(string materialName, string texturePrefix, int maxSize, bool withDoneVariant, Material copyFrom)
        {
            string basePath = ToolsFolder + "/Textures/" + texturePrefix + "_BaseColor.png";
            string normalPath = ToolsFolder + "/Textures/" + texturePrefix + "_Normal.png";
            string msPath = ToolsFolder + "/Textures/" + texturePrefix + "_MetallicSmooth.png";
            Texture2D baseTex = ConfigureTexture(basePath, false, false, maxSize);
            Texture2D normalTex = ConfigureTexture(normalPath, true, false, maxSize);
            Texture2D msTex = ConfigureTexture(msPath, false, true, maxSize);
            if (baseTex == null || normalTex == null || msTex == null)
            {
                Debug.LogWarning("[ToolModelBuilder] Missing tool textures for " + texturePrefix);
                return null;
            }
            Material mat;
            string matPath = MaterialsFolder + "/" + materialName + ".mat";
            if (File.Exists(matPath)) AssetDatabase.DeleteAsset(matPath);
            mat = new Material(Shader.Find("Standard")) { name = materialName };
            mat.mainTexture = baseTex;
            mat.SetTexture("_BumpMap", normalTex);
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", msTex);
            mat.SetFloat("_Metallic", 1f);
            mat.SetFloat("_GlossMapScale", 1f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.EnableKeyword("_METALLICGLOSSMAP");
            mat.color = Color.white;
            mat.SetFloat("_Mode", 0f);
            AssetDatabase.CreateAsset(mat, matPath);

            if (withDoneVariant)
            {
                string donePath = MaterialsFolder + "/Screw_Done.mat";
                if (File.Exists(donePath)) AssetDatabase.DeleteAsset(donePath);
                Material done = new Material(Shader.Find("Standard")) { name = "Screw_Done" };
                done.mainTexture = baseTex;
                done.SetTexture("_BumpMap", normalTex);
                done.SetFloat("_BumpScale", 1f);
                done.EnableKeyword("_NORMALMAP");
                done.SetTexture("_MetallicGlossMap", msTex);
                done.SetFloat("_Metallic", 1f);
                done.SetFloat("_GlossMapScale", 1f);
                done.SetFloat("_SmoothnessTextureChannel", 0f);
                done.EnableKeyword("_METALLICGLOSSMAP");
                done.SetColor("_Color", new Color(0.55f, 1f, 0.72f, 1f));
                done.EnableKeyword("_EMISSION");
                done.SetColor("_EmissionColor", new Color(0.10f, 0.55f, 0.24f) * 1.2f);
                done.SetFloat("_Mode", 0f);
                AssetDatabase.CreateAsset(done, donePath);
            }
            return mat;
        }

        private static Texture2D ConfigureTexture(string path, bool normalMap, bool linear, int maxSize)
        {
            if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !normalMap && !linear;
                importer.maxTextureSize = maxSize;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
