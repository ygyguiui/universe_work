using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Starforge
{
    /// <summary>Small procedural modeling kit. Everything is built from reusable primitives and generated meshes.</summary>
    public static class Kit
    {
        private static readonly Dictionary<string, Material> materialCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
        private static readonly Dictionary<Mesh, Mesh> doubleSidedCache = new Dictionary<Mesh, Mesh>();
        private static Mesh cubeMesh, sphereMesh, cylinderMesh, quadMesh;
        private static Shader standardShader, glowShader, starShader, portalShader, unlitTextureShader;

        public static void ResetCaches()
        {
            materialCache.Clear();
            meshCache.Clear();
            doubleSidedCache.Clear();
            cubeMesh = sphereMesh = cylinderMesh = quadMesh = null;
        }

        public static Shader StandardShader
        {
            get
            {
                if (standardShader == null) standardShader = Shader.Find("Standard");
                return standardShader;
            }
        }

        public static Shader GlowShader
        {
            get
            {
                if (glowShader == null) glowShader = Shader.Find("CyberForge/Glow");
                return glowShader;
            }
        }

        public static Shader StarShader
        {
            get
            {
                if (starShader == null) starShader = Shader.Find("CyberForge/Star");
                return starShader;
            }
        }

        public static Shader PortalShader
        {
            get
            {
                if (portalShader == null) portalShader = Shader.Find("CyberForge/Portal");
                return portalShader;
            }
        }

        public static Shader UnlitTextureShader
        {
            get
            {
                if (unlitTextureShader == null) unlitTextureShader = Shader.Find("Unlit/Texture");
                return unlitTextureShader;
            }
        }

        public static Mesh CubeMesh
        {
            get
            {
                if (cubeMesh == null) cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                return cubeMesh;
            }
        }

        public static Mesh SphereMesh
        {
            get
            {
                if (sphereMesh == null) sphereMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                return sphereMesh;
            }
        }

        public static Mesh CylinderMesh
        {
            get
            {
                if (cylinderMesh == null) cylinderMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
                return cylinderMesh;
            }
        }

        public static Mesh QuadMesh
        {
            get
            {
                if (quadMesh == null) quadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                return quadMesh;
            }
        }

        public static Material Solid(string key, Color color, float metallic = 0.35f, float smoothness = 0.5f,
            Color? emission = null, float emissionPower = 0f, float alpha = 1f)
        {
            Material existing;
            if (materialCache.TryGetValue(key, out existing) && existing != null) return existing;
            var mat = new Material(StandardShader);
            mat.name = key;
            Color lifted = Lift(color);
            mat.SetColor("_Color", new Color(lifted.r, lifted.g, lifted.b, alpha));
            mat.SetFloat("_Metallic", metallic * 0.52f);
            mat.SetFloat("_Glossiness", smoothness);
            if (emission.HasValue && emissionPower > 0f)
            {
                var e = emission.Value;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(e.r, e.g, e.b, 1f) * emissionPower * 0.56f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            if (alpha < 0.999f)
            {
                mat.SetFloat("_Mode", 3f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.DisableKeyword("_ALPHABLEND_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = 3000;
            }
            materialCache[key] = mat;
            return mat;
        }

        public static Material NewSolid(string name, Color color, float metallic = 0.25f, float smoothness = 0.45f,
            Color? emission = null, float emissionPower = 0f, float alpha = 1f)
        {
            var mat = new Material(StandardShader);
            mat.name = name;
            Color lifted = Lift(color);
            mat.SetColor("_Color", new Color(lifted.r, lifted.g, lifted.b, alpha));
            mat.SetFloat("_Metallic", metallic * 0.52f);
            mat.SetFloat("_Glossiness", smoothness);
            SetEmission(mat, emission ?? Color.black, emission.HasValue ? emissionPower * 0.56f : 0f);
            if (alpha < 0.999f)
            {
                mat.SetFloat("_Mode", 3f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.renderQueue = 3000;
            }
            return mat;
        }

        public static void SetEmission(Material mat, Color color, float power)
        {
            if (mat == null) return;
            if (power > 0.0001f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(color.r, color.g, color.b, 1f) * power);
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
            }
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }

        /// <summary>Lifts dark PBR base colours so the procedural world reads well under the dark-space ambient lighting.</summary>
        private static Color Lift(Color color)
        {
            return new Color(Mathf.Pow(Mathf.Clamp01(color.r), 0.72f), Mathf.Pow(Mathf.Clamp01(color.g), 0.72f), Mathf.Pow(Mathf.Clamp01(color.b), 0.72f), color.a);
        }

        public static Material Glow(string key, Color color, float intensity)
        {
            Material existing;
            if (materialCache.TryGetValue(key, out existing) && existing != null) return existing;
            var mat = new Material(GlowShader);
            mat.name = key;
            mat.SetColor("_Color", new Color(color.r, color.g, color.b, color.a));
            mat.SetFloat("_Intensity", intensity);
            mat.renderQueue = 3100;
            materialCache[key] = mat;
            return mat;
        }

        public static Material NewGlow(string name, Color color, float intensity)
        {
            var mat = new Material(GlowShader);
            mat.name = name;
            mat.SetColor("_Color", color);
            mat.SetFloat("_Intensity", intensity);
            mat.renderQueue = 3100;
            return mat;
        }

        public static Transform Node(string name, Transform parent, Vector3 localPos = default(Vector3), Vector3 localEuler = default(Vector3))
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        public static Transform Node(string name, Transform parent, Vector3 localPos, Quaternion localRotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRotation;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        private static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material material, Vector3 localPos, Vector3 localEuler, Vector3 localScale, bool shadows = true, bool receive = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = receive;
            return go;
        }

        /// <summary>
        /// Two-sided copy of a single-sided mesh: duplicates the vertices and appends the same triangles with reversed
        /// winding and mirrored normals, so imported open shells (screws, tools, stamped brackets) stay solid instead of
        /// turning see-through the moment the viewer sees their unpainted back side. Cached per source mesh.
        /// </summary>
        public static Mesh DoubleSided(Mesh source)
        {
            if (source == null) return null;
            Mesh cached;
            if (doubleSidedCache.TryGetValue(source, out cached) && cached != null) return cached;
            if (!source.isReadable) return source;
            // Already two-sided (baked by the editor tooling, or a mesh this function produced earlier): never mirror twice.
            if (source.name.Contains("Double Sided") || source.name.Contains("Double_Sided")) return source;
            if (AlreadyTwoSided(source)) return source;
            Vector3[] srcVerts = source.vertices;
            int n = srcVerts.Length;
            if (n == 0) return source;
            Vector3[] srcNormals = source.normals;
            bool hasNormals = srcNormals != null && srcNormals.Length == n;
            Vector2[] srcUvs = source.uv;
            bool hasUvs = srcUvs != null && srcUvs.Length == n;
            Vector4[] srcTangents = source.tangents;
            bool hasTangents = srcTangents != null && srcTangents.Length == n;

            var verts = new Vector3[n * 2];
            var norms = new Vector3[n * 2];
            var uvs = new Vector2[n * 2];
            var tangents = hasTangents ? new Vector4[n * 2] : null;
            for (int i = 0; i < n; i++)
            {
                verts[i] = srcVerts[i];
                verts[i + n] = srcVerts[i];
                norms[i] = hasNormals ? srcNormals[i] : Vector3.up;
                norms[i + n] = hasNormals ? -srcNormals[i] : Vector3.down;
                if (hasUvs)
                {
                    uvs[i] = srcUvs[i];
                    uvs[i + n] = srcUvs[i];
                }
                if (hasTangents)
                {
                    tangents[i] = srcTangents[i];
                    Vector4 t = srcTangents[i];
                    tangents[i + n] = new Vector4(t.x, t.y, t.z, -t.w);
                }
            }

            var mesh = new Mesh();
            mesh.name = source.name + " (Double Sided)";
            if (verts.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            if (hasUvs) mesh.SetUVs(0, uvs);
            if (hasTangents) mesh.SetTangents(tangents);
            int subCount = Mathf.Max(1, source.subMeshCount);
            for (int s = 0; s < subCount; s++)
            {
                int[] src = source.GetTriangles(s);
                int count = src.Length - src.Length % 3;
                var tris = new int[count * 2];
                for (int t = 0; t < count; t += 3)
                {
                    tris[t] = src[t];
                    tris[t + 1] = src[t + 1];
                    tris[t + 2] = src[t + 2];
                    int back = count + t;
                    tris[back] = src[t] + n;
                    tris[back + 1] = src[t + 2] + n;
                    tris[back + 2] = src[t + 1] + n;
                }
                mesh.SetTriangles(tris, s, false);
            }
            mesh.RecalculateBounds();
            doubleSidedCache[source] = mesh;
            return mesh;
        }

        /// <summary>
        /// True when the mesh already carries its own mirrored back faces: even vertex count, and the trailing half of
        /// the buffer sits on the exact same positions as the leading half with opposite normals.
        /// </summary>
        private static bool AlreadyTwoSided(Mesh source)
        {
            int n = source.vertexCount;
            if (n < 4 || (n & 1) != 0) return false;
            Vector3[] normals = source.normals;
            if (normals == null || normals.Length != n) return false;
            Vector3[] verts = source.vertices;
            if (verts == null || verts.Length != n) return false;
            int half = n / 2;
            int probe = Mathf.Min(4, half);
            for (int i = 0; i < probe; i++)
            {
                int j = i + half;
                if ((verts[i] - verts[j]).sqrMagnitude > 1e-10f) return false;
                if (Vector3.Dot(normals[i], normals[j]) > -0.99f) return false;
            }
            int last = half - 1;
            if ((verts[last] - verts[last + half]).sqrMagnitude > 1e-10f) return false;
            if (Vector3.Dot(normals[last], normals[last + half]) > -0.99f) return false;
            return true;
        }

        /// <summary>Swaps every mesh under root for its two-sided copy and, optionally, restores shadow casting on it.</summary>
        public static void MakeDoubleSided(GameObject root, bool castShadows = true)
        {
            if (root == null) return;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Mesh twoSided = DoubleSided(mf.sharedMesh);
                if (twoSided != null && twoSided != mf.sharedMesh) mf.sharedMesh = twoSided;
            }
            if (!castShadows) return;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].shadowCastingMode = ShadowCastingMode.On;
                renderers[i].receiveShadows = true;
            }
        }

        public static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, Vector3? euler = null, bool castShadows = true)
        {
            return MeshObject(name, parent, CubeMesh, mat, localPos, euler ?? Vector3.zero, size, castShadows);
        }

        public static GameObject SolidBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool trigger = false, Vector3? euler = null)
        {
            var go = Box(parent, name, localPos, size, mat, euler);
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = trigger;
            return go;
        }

        /// <summary>Invisible physics boundary. Use this for walls/window barriers so they never block the vista behind them.</summary>
        public static BoxCollider BoxColliderOnly(Transform parent, string name, Vector3 localPos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var col = go.AddComponent<BoxCollider>();
            col.size = size;
            return col;
        }

        public static GameObject Sphere(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, bool castShadows = false, Vector3? euler = null)
        {
            return MeshObject(name, parent, SphereMesh, mat, localPos, euler ?? Vector3.zero, localScale, castShadows, true);
        }

        public static GameObject Cylinder(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, Vector3? euler = null, bool castShadows = true)
        {
            return MeshObject(name, parent, CylinderMesh, mat, localPos, euler ?? Vector3.zero, localScale, castShadows, true);
        }

        /// <summary>Quad lies in local XY. Glow shaders are two-sided. For unlit screen textures the face looks toward -Z (rotate 180 Y for +Z-facing).</summary>
        public static GameObject Quad(Transform parent, string name, Vector3 localPos, Vector2 size, Material mat, Vector3? euler = null, bool shadows = false)
        {
            return MeshObject(name, parent, QuadMesh, mat, localPos, euler ?? Vector3.zero, new Vector3(size.x, size.y, 1f), shadows, false);
        }

        public static GameObject GlowQuad(Transform parent, string name, Vector3 localPos, Vector2 size, Color color, float intensity, Vector3? euler = null)
        {
            var mat = Glow("glow_" + ColorUtility.ToHtmlStringRGB(color) + "_" + intensity.ToString("F2"), color, intensity);
            return Quad(parent, name, localPos, size, mat, euler);
        }

        public static GameObject BarBetween(Transform parent, string name, Vector3 a, Vector3 b, float thickness, Material mat, bool shadows = false)
        {
            Vector3 delta = b - a;
            var go = Cylinder(parent, name, (a + b) * 0.5f, new Vector3(thickness, delta.magnitude * 0.5f, thickness), mat, null, shadows);
            if (delta.sqrMagnitude > 0.000001f)
                go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            return go;
        }

        public static GameObject Torus(Transform parent, string name, Vector3 localPos, float majorRadius, float tubeRadius, Material mat, Vector3? euler = null, int segments = 64, int tubeSegments = 10, bool shadows = false)
        {
            string key = "torus_" + majorRadius.ToString("F3") + "_" + tubeRadius.ToString("F3") + "_" + segments + "_" + tubeSegments;
            Mesh mesh;
            if (!meshCache.TryGetValue(key, out mesh) || mesh == null)
            {
                mesh = BuildTorusMesh(majorRadius, tubeRadius, 0f, 360f, segments, tubeSegments);
                mesh.name = key;
                meshCache[key] = mesh;
            }
            return MeshObject(name, parent, mesh, mat, localPos, euler ?? Vector3.zero, Vector3.one, shadows, true);
        }

        public static GameObject Arc(Transform parent, string name, Vector3 localPos, float majorRadius, float tubeRadius, float startDeg, float endDeg, Material mat, Vector3? euler = null, int segments = 24, int tubeSegments = 8)
        {
            string key = "arc_" + majorRadius.ToString("F3") + "_" + tubeRadius.ToString("F3") + "_" + startDeg.ToString("F1") + "_" + endDeg.ToString("F1") + "_" + segments + "_" + tubeSegments;
            Mesh mesh;
            if (!meshCache.TryGetValue(key, out mesh) || mesh == null)
            {
                mesh = BuildTorusMesh(majorRadius, tubeRadius, startDeg, endDeg, segments, tubeSegments, true);
                mesh.name = key;
                meshCache[key] = mesh;
            }
            return MeshObject(name, parent, mesh, mat, localPos, euler ?? Vector3.zero, Vector3.one, false, false);
        }

        private static Mesh BuildTorusMesh(float majorRadius, float tubeRadius, float startDeg, float endDeg, int segments, int tubeSegments, bool caps = false)
        {
            bool partial = Mathf.Abs((endDeg - startDeg) - 360f) > 0.01f;
            int ringCount = segments + 1;
            int tubeCount = tubeSegments + 1;
            var verts = new List<Vector3>(ringCount * tubeCount);
            var norms = new List<Vector3>(ringCount * tubeCount);
            var uvs = new List<Vector2>(ringCount * tubeCount);
            var tris = new List<int>(segments * tubeSegments * 6);
            float start = startDeg * Mathf.Deg2Rad;
            float end = endDeg * Mathf.Deg2Rad;
            for (int i = 0; i < ringCount; i++)
            {
                float u = Mathf.Lerp(start, end, i / (float)segments);
                Vector3 radial = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f);
                for (int j = 0; j < tubeCount; j++)
                {
                    float v = (j % tubeSegments) / (float)tubeSegments * Mathf.PI * 2f;
                    Vector3 normal = radial * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                    verts.Add(radial * majorRadius + normal * tubeRadius);
                    norms.Add(normal);
                    uvs.Add(new Vector2(i / (float)segments, j / (float)tubeSegments));
                }
            }
            for (int i = 0; i < segments; i++)
            {
                for (int j = 0; j < tubeSegments; j++)
                {
                    int a = i * tubeCount + j;
                    int b = (i + 1) * tubeCount + j;
                    int c = a + 1;
                    int d = b + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(c); tris.Add(b); tris.Add(d);
                }
            }
            if (partial && caps)
            {
                // End caps give the decorative neon arcs a finished silhouette.
                AddTorusCap(verts, norms, uvs, tris, start, majorRadius, tubeRadius, tubeSegments, true);
                AddTorusCap(verts, norms, uvs, tris, end, majorRadius, tubeRadius, tubeSegments, false);
            }
            var mesh = new Mesh();
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddTorusCap(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris, float angle, float majorRadius, float tubeRadius, int tubeSegments, bool reverse)
        {
            Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            Vector3 tangent = new Vector3(-Mathf.Sin(angle), Mathf.Cos(angle), 0f) * (reverse ? 1f : -1f);
            int startIndex = verts.Count;
            verts.Add(radial * majorRadius);
            norms.Add(tangent);
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int j = 0; j < tubeSegments; j++)
            {
                float v = j / (float)tubeSegments * Mathf.PI * 2f;
                Vector3 normal = radial * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                verts.Add(radial * majorRadius + normal * tubeRadius);
                norms.Add(tangent);
                uvs.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(v), 0.5f + 0.5f * Mathf.Sin(v)));
            }
            for (int j = 0; j < tubeSegments; j++)
            {
                int a = startIndex + 1 + j;
                int b = startIndex + 1 + ((j + 1) % tubeSegments);
                if (reverse) { tris.Add(startIndex); tris.Add(a); tris.Add(b); }
                else { tris.Add(startIndex); tris.Add(b); tris.Add(a); }
            }
        }

        public static GameObject RingDisc(Transform parent, string name, Vector3 localPos, Vector2 size, Material mat, Vector3? euler = null)
        {
            // A soft additive halo built from the quad + glow shader.
            return Quad(parent, name, localPos, size, mat, euler);
        }

        /// <summary>TextMesh looks along local +Z in the same direction as the viewing camera, so labels are pre-rotated 180° Y with their root front facing +Z.</summary>
        public static TextMesh WorldText(Transform parent, string name, string text, Vector3 localPos, float worldHeight, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = true, bool mono = false, bool display = false, float localYaw = 180f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = new Vector3(0f, localYaw, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = mono ? UITheme.FontMono : (display ? UITheme.FontDisplay : (bold ? UITheme.FontBold : UITheme.FontCN));
            tm.fontSize = 64;
            tm.characterSize = worldHeight / 6.4f;
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Center;
            tm.lineSpacing = 1.0f;
            tm.color = color;
            tm.richText = false;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = tm.font.material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return tm;
        }

        public static Light PointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        public static Light SpotLight(Transform parent, string name, Vector3 localPos, Vector3 localEuler, Color color, float intensity, float range, float angle = 45f, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.6f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }
    }
}
