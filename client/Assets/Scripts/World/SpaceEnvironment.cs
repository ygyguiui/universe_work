using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Starforge
{
    /// <summary>An always-on deep space vista: procedural starfield, ringed gas giant and distant moons.</summary>
    public static class SpaceEnvironment
    {
        public static Transform BuildDeepSpace(Transform parent)
        {
            var root = Kit.Node("Deep Space // Orbital Vista", parent);
            BuildStarfield(root);
            BuildNebula(root, "Nebula // Forward Dust", new Vector3(0f, 9f, 78f), new Color(0.28f, 0.12f, 0.72f), 0.34f, new Vector2(68f, 43f));
            BuildNebula(root, "Nebula // Violet Veil", new Vector3(22f, 14f, 82f), new Color(0.10f, 0.55f, 0.82f), 0.27f, new Vector2(51f, 35f));
            BuildNebula(root, "Nebula // Ember Cloud", new Vector3(-29f, 17f, 88f), new Color(0.84f, 0.16f, 0.43f), 0.21f, new Vector2(44f, 31f));

            // Main gas giant, ringed and lit by a nearby star.
            // Parked 34m out so the sphere, its rings and its halo all stay clear of the market's rear bulkhead (z = 51.3).
            BuildPlanet(root, "AURELIA // Ringed Giant", new Vector3(5.1f, 8.85f, 34f), 8.35f,
                new Color(0.018f, 0.040f, 0.10f), new Color(0.040f, 0.17f, 0.31f), new Color(0.12f, 0.42f, 0.58f), new Color(0.58f, 0.42f, 1.0f),
                new Vector3(14f, -26f, 8f), 11, true, new Color(0.22f, 0.52f, 1f), new Color(0.95f, 0.36f, 0.76f));

            // Cool satellite on the left side of the initial view.
            BuildPlanet(root, "CINDER // Ice Moon", new Vector3(-19f, 8.5f, 31f), 3.1f,
                new Color(0.09f, 0.12f, 0.23f), new Color(0.25f, 0.30f, 0.49f), new Color(0.55f, 0.58f, 0.76f), new Color(0.4f, 0.35f, 0.9f),
                new Vector3(18f, 38f, -22f), 29, false, new Color(0.35f, 0.38f, 0.9f), Color.black);

            // Warm distant giant visible above the market skyline.
            BuildPlanet(root, "SOLIS // Amber Giant", new Vector3(-26f, 20f, 73f), 6.8f,
                new Color(0.22f, 0.08f, 0.12f), new Color(0.64f, 0.29f, 0.13f), new Color(0.95f, 0.65f, 0.32f), new Color(1f, 0.46f, 0.2f),
                new Vector3(6f, 41f, 18f), 43, true, new Color(1f, 0.42f, 0.25f), new Color(0.38f, 0.5f, 1f));

            BuildPlanet(root, "MYRE // Azure Far World", new Vector3(39f, 16f, 64f), 4.9f,
                new Color(0.05f, 0.14f, 0.25f), new Color(0.09f, 0.33f, 0.48f), new Color(0.34f, 0.68f, 0.85f), new Color(0.18f, 0.6f, 0.9f),
                new Vector3(-9f, 17f, 25f), 57, false, new Color(0.16f, 0.52f, 0.8f), Color.black);

            // Floating rock fragments catch a little rim light from the giant.
            var rocks = Kit.Node("Asteroid Field", root);
            BuildRock(rocks, "Shard A", new Vector3(-10.5f, 3.0f, 14f), new Vector3(1.15f, 0.62f, 0.82f), new Vector3(21f, 42f, 12f));
            BuildRock(rocks, "Shard B", new Vector3(-11.8f, 1.9f, 15.5f), new Vector3(0.38f, 0.28f, 0.42f), new Vector3(8f, 17f, 35f));
            BuildRock(rocks, "Shard C", new Vector3(3.2f, 2.45f, 19f), new Vector3(0.46f, 0.31f, 0.50f), new Vector3(48f, 11f, 17f));
            BuildRock(rocks, "Shard D", new Vector3(-15f, 5.5f, 21f), new Vector3(0.68f, 0.38f, 0.55f), new Vector3(33f, 58f, 20f));
            return root;
        }

        private static void BuildStarfield(Transform parent)
        {
            var rng = new System.Random(73491);
            const int count = 4800;
            const float radius = 185f;
            Vector3 center = new Vector3(0f, 0f, 34f);
            var verts = new List<Vector3>(count * 4);
            var uvs = new List<Vector2>(count * 4);
            var colors = new List<Color>(count * 4);
            var tris = new List<int>(count * 6);
            Color[] palette = new[]
            {
                new Color(0.62f, 0.83f, 1f), new Color(0.86f, 0.93f, 1f), new Color(1f, 0.92f, 0.78f),
                new Color(0.45f, 0.85f, 1f), new Color(1f, 0.54f, 0.78f), new Color(0.72f, 0.64f, 1f)
            };
            for (int i = 0; i < count; i++)
            {
                double z, a, theta;
                if (i < count * 0.62f)
                {
                    // Concentrate near a tilted galactic band for a more natural sky than random salt.
                    z = 0.15 + (rng.NextDouble() - 0.5) * 0.55;
                    a = rng.NextDouble() * System.Math.PI * 2.0;
                    theta = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - z * z));
                }
                else
                {
                    z = rng.NextDouble() * 2.0 - 1.0;
                    a = rng.NextDouble() * System.Math.PI * 2.0;
                    theta = System.Math.Sqrt(System.Math.Max(0.0, 1.0 - z * z));
                }
                Vector3 dir = new Vector3((float)(theta * System.Math.Cos(a)), (float)(theta * System.Math.Sin(a)), (float)z);
                // Tilt the band across the forward windows.
                dir = Quaternion.Euler(0f, 0f, -24f) * (Quaternion.Euler(18f, 0f, 0f) * dir);
                Vector3 tangentA = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 tangentB = Vector3.Cross(dir, tangentA).normalized;
                double mag = rng.NextDouble();
                float size = 0.36f + Mathf.Pow((float)mag, 8f) * 2.0f + (float)rng.NextDouble() * 0.24f;
                Color tint = palette[rng.Next(palette.Length)];
                float bright = 0.45f + Mathf.Pow((float)rng.NextDouble(), 4f) * 2.8f;
                if (i < count * 0.62f) bright *= 0.62f;
                Color vc = new Color(tint.r * bright, tint.g * bright, tint.b * bright, 1f);
                Vector3 p = center + dir * radius;
                int start = verts.Count;
                verts.Add(p + (-tangentA - tangentB) * size);
                verts.Add(p + (tangentA - tangentB) * size);
                verts.Add(p + (tangentA + tangentB) * size);
                verts.Add(p + (-tangentA + tangentB) * size);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                colors.Add(vc); colors.Add(vc); colors.Add(vc); colors.Add(vc);
                tris.Add(start); tris.Add(start + 2); tris.Add(start + 1);
                tris.Add(start); tris.Add(start + 3); tris.Add(start + 2);
            }
            var mesh = new Mesh();
            mesh.name = "Starfield // " + count + " stars";
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("Starfield", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            var mat = new Material(Kit.StarShader);
            mat.name = "Runtime // Starfield";
            mat.SetFloat("_Intensity", 2.0f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        public static void BuildStudioNebula(Transform parent)
        {
            BuildNebula(parent, "Nebula // Orbital Studio", new Vector3(-22f, 10f, 74f), new Color(0.62f, 0.16f, 0.62f), 0.26f, new Vector2(47f, 30f));
            BuildNebula(parent, "Nebula // Cyan Drift", new Vector3(-2f, 15f, 81f), new Color(0.12f, 0.48f, 0.72f), 0.22f, new Vector2(44f, 27f));
            BuildNebula(parent, "Nebula // Far Magenta", new Vector3(34f, 11f, 86f), new Color(0.78f, 0.20f, 0.48f), 0.18f, new Vector2(37f, 26f));
        }

        public static void BuildMarketNebula(Transform parent)
        {
            BuildNebula(parent, "Nebula // Market Rose", new Vector3(-27f, 13f, 78f), new Color(0.82f, 0.18f, 0.45f), 0.27f, new Vector2(52f, 33f));
            BuildNebula(parent, "Nebula // Market Cyan", new Vector3(15f, 14f, 84f), new Color(0.10f, 0.54f, 0.82f), 0.24f, new Vector2(50f, 33f));
            BuildNebula(parent, "Nebula // Market Indigo", new Vector3(0f, 24f, 90f), new Color(0.27f, 0.16f, 0.82f), 0.22f, new Vector2(61f, 35f));
        }

        private static void BuildNebula(Transform parent, string name, Vector3 localPos, Color color, float intensity, Vector2 size)
        {
            var node = Kit.Node(name, parent, localPos);
            Kit.GlowQuad(node, "Core", Vector3.zero, size, color, intensity);
            Kit.GlowQuad(node, "Dust 2", new Vector3(size.x * 0.23f, -size.y * 0.06f, 0.4f), size * 0.72f,
                Color.Lerp(color, new Color(0.85f, 0.22f, 0.6f), 0.5f), intensity * 0.62f, new Vector3(0f, 0f, 18f));
            Kit.GlowQuad(node, "Dust 3", new Vector3(-size.x * 0.22f, size.y * 0.02f, -0.4f), size * 0.54f,
                Color.Lerp(color, new Color(0.12f, 0.72f, 0.85f), 0.52f), intensity * 0.55f, new Vector3(0f, 0f, -11f));
        }

        private static void BuildPlanet(Transform parent, string name, Vector3 pos, float radius, Color dark, Color mid, Color light, Color glow,
            Vector3 euler, int seed, bool ring, Color haloColor, Color ringColor)
        {
            var root = Kit.Node(name, parent, pos);
            Texture2D tex = ProceduralTextures.Planet("planet" + seed, dark, mid, light, glow, seed);
            var mat = new Material(Kit.UnlitTextureShader);
            mat.name = "Runtime // " + name + " surface";
            mat.mainTexture = tex;
            mat.mainTextureScale = new Vector2(1f, 1f);
            // Scale by the primitive's real mesh radius so 'radius' is the planet's world radius. The built-in
            // sphere mesh is 2 units across (radius 1), so a hard-coded radius * 2 made every planet twice as big.
            var body = Kit.Sphere(root, "Atmosphere / Surface", Vector3.zero, Vector3.one * (radius / Kit.SphereMesh.bounds.extents.x), mat, false, euler);
            body.GetComponent<MeshRenderer>().receiveShadows = false;

            // Soft halo behind the body. Orient toward the orbital studio for the hero planet.
            Vector3 toStudio = new Vector3(0f, 1.6f, -1.6f) - pos;
            Quaternion face = Quaternion.LookRotation(toStudio.normalized, Vector3.up);
            // Sit behind the opaque planet surface so the additive halo outlines its limb instead of washing out the texture.
            var halo = Kit.GlowQuad(parent, "Atmosphere Halo", pos - toStudio.normalized * radius * 1.08f, Vector2.one * (radius * 3.15f), haloColor, 0.34f);
            halo.transform.rotation = face;
            halo.GetComponent<MeshRenderer>().receiveShadows = false;
            var halo2 = Kit.GlowQuad(halo.transform, "Inner Halo", new Vector3(0f, 0f, -0.03f), Vector2.one * 0.56f, Color.Lerp(haloColor, Color.white, 0.35f), 0.68f);
            halo2.transform.localPosition = Vector3.zero;
            halo2.transform.localRotation = Quaternion.identity;

            if (ring)
            {
                Texture2D ringTex = BuildRingTexture(seed, ringColor, haloColor);
                var ringMat = new Material(Kit.StandardShader);
                ringMat.name = "Runtime // " + name + " rings";
                ringMat.SetColor("_Color", new Color(1f, 1f, 1f, 0.92f));
                ringMat.SetTexture("_MainTex", ringTex);
                ringMat.SetFloat("_Metallic", 0.0f);
                ringMat.SetFloat("_Glossiness", 0.15f);
                ringMat.EnableKeyword("_EMISSION");
                ringMat.SetTexture("_EmissionMap", ringTex);
                ringMat.SetColor("_EmissionColor", new Color(0.65f, 0.72f, 0.95f) * 0.72f);
                ringMat.SetFloat("_Mode", 3f);
                ringMat.SetOverrideTag("RenderType", "Transparent");
                ringMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                ringMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                ringMat.SetInt("_ZWrite", 0);
                ringMat.EnableKeyword("_ALPHABLEND_ON");
                ringMat.SetFloat("_Cull", 0f);
                ringMat.renderQueue = 2990;
                var ringMesh = BuildRingMesh(radius * 1.28f, radius * 2.25f, 180);
                var ringGo = new GameObject("Planetary Rings", typeof(MeshFilter), typeof(MeshRenderer));
                ringGo.transform.SetParent(parent, false);
                ringGo.transform.position = pos;
                ringGo.transform.rotation = Quaternion.Euler(54f, 15f, -25f);
                ringGo.GetComponent<MeshFilter>().sharedMesh = ringMesh;
                var rr = ringGo.GetComponent<MeshRenderer>();
                rr.sharedMaterial = ringMat;
                rr.shadowCastingMode = ShadowCastingMode.Off;
                rr.receiveShadows = false;
            }
        }

        private static Mesh BuildRingMesh(float inner, float outer, int segments)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                verts.Add(dir * inner); uvs.Add(new Vector2(0f, 0f));
                verts.Add(dir * outer); uvs.Add(new Vector2(1f, 0f));
                if (i < segments)
                {
                    int s = i * 2;
                    tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                    tris.Add(s + 2); tris.Add(s + 1); tris.Add(s + 3);
                }
            }
            var mesh = new Mesh();
            mesh.name = "Runtime // Annulus";
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Texture2D BuildRingTexture(int seed, Color a, Color b)
        {
            var rng = new System.Random(seed);
            int w = 512;
            var tex = new Texture2D(w, 8, TextureFormat.RGBA32, false);
            tex.name = "Runtime // Ring Bands";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[w * 8];
            float[] bands = new float[24];
            for (int i = 0; i < bands.Length; i++) bands[i] = (float)rng.NextDouble();
            for (int x = 0; x < w; x++)
            {
                float t = (x + 0.5f) / w;
                float fine = Mathf.Sin(t * 193f) * 0.5f + 0.5f;
                float medium = Mathf.Sin(t * 61f + 1.4f) * 0.5f + 0.5f;
                float broad = Mathf.Sin(t * 17f + 0.2f) * 0.5f + 0.5f;
                float gap = Mathf.SmoothStep(0.03f, 0.10f, Mathf.Abs(t - 0.46f)) * Mathf.SmoothStep(0.02f, 0.055f, Mathf.Abs(t - 0.72f));
                float alpha = (0.26f + fine * 0.20f + medium * 0.24f + broad * 0.22f) * gap;
                alpha *= Mathf.SmoothStep(0f, 0.07f, t) * Mathf.SmoothStep(1f, 0.95f, t);
                Color c = Color.Lerp(a, b, Mathf.Clamp01(medium * 0.55f + fine * 0.18f + broad * 0.3f));
                c.a = Mathf.Clamp01(alpha);
                for (int y = 0; y < 8; y++) pixels[y * w + x] = c;
            }
            tex.SetPixels(pixels);
            tex.Apply(true, true);
            return tex;
        }

        private static void BuildRock(Transform parent, string name, Vector3 localPos, Vector3 scale, Vector3 euler)
        {
            var mat = Kit.Solid("asteroid_rock", new Color(0.15f, 0.18f, 0.26f), 0.05f, 0.18f, new Color(0.18f, 0.3f, 0.55f), 0.12f);
            Kit.Sphere(parent, name, localPos, scale * 2f, mat, false, euler);
        }
    }
}
