using UnityEngine;

namespace Starforge
{
    /// <summary>Shared quantum gate architecture for both rooms; only its palette, title and destination text change.</summary>
    public static class PortalBuilder
    {
        public static Transform Build(Transform parent, Vector3 localPos, Material darkMat, Material trimMat, Color colorA, Color colorB,
            string englishTitle, string subtitle, string destination)
        {
            var root = Kit.Node("Quantum Gate // " + destination, parent, localPos);
            Color mixed = Color.Lerp(colorA, colorB, 0.44f);

            Material neonA = Kit.NewSolid("Runtime // Gate Neon A", new Color(colorA.r * 0.2f, colorA.g * 0.2f, colorA.b * 0.2f), 0.3f, 0.70f, colorA, 3.0f);
            Material neonB = Kit.NewSolid("Runtime // Gate Neon B", new Color(colorB.r * 0.2f, colorB.g * 0.2f, colorB.b * 0.2f), 0.3f, 0.70f, colorB, 2.7f);
            Material coreWhite = Kit.NewSolid("Runtime // Gate Core", new Color(0.25f, 0.35f, 0.45f), 0.3f, 0.75f, new Color(0.82f, 0.95f, 1f), 2.5f);
            Material hull = Kit.NewSolid("Runtime // Gate Hull", new Color(0.055f, 0.075f, 0.11f), 0.85f, 0.62f);
            Material baseMat = Kit.NewSolid("Runtime // Gate Base", new Color(0.08f, 0.105f, 0.15f), 0.78f, 0.58f);

            // Soft atmosphere behind the hardware.
            Kit.GlowQuad(root, "Gate Aura", new Vector3(0f, 0f, 0.12f), new Vector2(5.0f, 5.0f), mixed, 0.16f);
            Kit.GlowQuad(root, "Gate Inner Bloom", new Vector3(0f, 0f, 0.13f), new Vector2(2.95f, 2.95f), colorA, 0.21f);

            // Circular mounting plate with concentric machined rings.
            HardwareModels.Coin(root, "Octa Mounting Plate", new Vector3(0f, 0f, -0.06f), 3.38f, 0.10f, darkMat);
            HardwareModels.Coin(root, "Mounting Plate Inset", new Vector3(0f, 0f, -0.02f), 3.08f, 0.055f, hull);
            Kit.Torus(root, "Outer Armored Ring", new Vector3(0f, 0f, -0.01f), 1.54f, 0.060f, darkMat, null, 80, 10);
            Kit.Torus(root, "Primary Containment Ring", new Vector3(0f, 0f, 0.015f), 1.335f, 0.112f, trimMat, null, 80, 12);
            Kit.Torus(root, "Primary Neon Channel", new Vector3(0f, 0f, 0.123f), 1.205f, 0.040f, neonA, null, 80, 8);
            Kit.Torus(root, "Inner White Channel", new Vector3(0f, 0f, 0.128f), 1.115f, 0.012f, coreWhite, null, 80, 6);

            // Rotating partial arcs, one pair per palette color.
            var pivotA = Kit.Node("Vortex Arc Rotor A", root, new Vector3(0f, 0f, 0.085f));
            Kit.Arc(pivotA, "Arc A1", Vector3.zero, 1.454f, 0.024f, 12f, 94f, neonA, null, 36, 6);
            Kit.Arc(pivotA, "Arc A2", Vector3.zero, 1.454f, 0.024f, 192f, 245f, neonA, null, 24, 6);
            var pivotB = Kit.Node("Vortex Arc Rotor B", root, new Vector3(0f, 0f, 0.095f));
            Kit.Arc(pivotB, "Arc B1", Vector3.zero, 1.642f, 0.019f, 44f, 118f, neonB, null, 36, 6);
            Kit.Arc(pivotB, "Arc B2", Vector3.zero, 1.642f, 0.019f, 220f, 266f, neonB, null, 24, 6);
            Kit.Arc(pivotB, "Arc B3", Vector3.zero, 1.642f, 0.019f, 312f, 332f, neonB, null, 14, 6);
            var pivotC = Kit.Node("Vortex Arc Rotor C", root, new Vector3(0f, 0f, 0.105f));
            Kit.Arc(pivotC, "Arc C1", Vector3.zero, 0.99f, 0.012f, 20f, 88f, neonB, null, 28, 5);
            Kit.Arc(pivotC, "Arc C2", Vector3.zero, 0.99f, 0.012f, 205f, 262f, neonB, null, 22, 5);
            Kit.Arc(pivotC, "Arc C3", Vector3.zero, 0.99f, 0.012f, 286f, 345f, neonA, null, 24, 5);

            // Gate structural pylons, header and floor plinth.
            for (int side = -1; side <= 1; side += 2)
            {
                Kit.Box(root, "Pylon Main", new Vector3(side * 1.70f, -0.05f, -0.015f), new Vector3(0.25f, 2.99f, 0.30f), darkMat);
                Kit.Box(root, "Pylon Bevel", new Vector3(side * 1.552f, -0.05f, 0.095f), new Vector3(0.035f, 2.71f, 0.075f), trimMat);
                Kit.Box(root, "Pylon Light A", new Vector3(side * 1.526f, 0.45f, 0.10f), new Vector3(0.025f, 1.04f, 0.037f), neonA, null, false);
                Kit.Box(root, "Pylon Light B", new Vector3(side * 1.526f, -0.65f, 0.10f), new Vector3(0.025f, 0.72f, 0.037f), neonB, null, false);
                Kit.Box(root, "Pylon Foot", new Vector3(side * 1.70f, -1.47f, 0.06f), new Vector3(0.38f, 0.18f, 0.49f), baseMat);
                Kit.Box(root, "Pylon Foot LED", new Vector3(side * 1.70f, -1.373f, 0.20f), new Vector3(0.27f, 0.018f, 0.028f), side < 0 ? neonA : neonB, null, false);
                for (int i = 0; i < 4; i++)
                    Kit.Box(root, "Pylon Screw", new Vector3(side * 1.70f, 1.02f - i * 0.66f, 0.142f), new Vector3(0.055f, 0.055f, 0.022f), trimMat, new Vector3(0f, 0f, 45f), false);
            }
            Kit.Box(root, "Gate Header", new Vector3(0f, 1.69f, -0.01f), new Vector3(3.88f, 0.25f, 0.31f), darkMat);
            Kit.Box(root, "Gate Header Inset", new Vector3(0f, 1.69f, 0.142f), new Vector3(3.55f, 0.15f, 0.026f), hull);
            Kit.Box(root, "Header Light Left", new Vector3(-1.60f, 1.694f, 0.162f), new Vector3(0.30f, 0.03f, 0.02f), neonA, null, false);
            Kit.Box(root, "Header Light Right", new Vector3(1.60f, 1.694f, 0.162f), new Vector3(0.30f, 0.03f, 0.02f), neonB, null, false);
            Kit.WorldText(root, "Gate Title", englishTitle, new Vector3(0f, 1.746f, 0.168f), 0.112f, new Color(0.89f, 0.97f, 1f), TextAnchor.MiddleCenter, true, false, true);
            Kit.WorldText(root, "Gate Subtitle", subtitle, new Vector3(0f, 1.633f, 0.168f), 0.046f, Color.Lerp(colorA, Color.white, 0.25f), TextAnchor.MiddleCenter, true, false, false);
            Kit.Box(root, "Gate Plinth", new Vector3(0f, -1.525f, 0.12f), new Vector3(3.90f, 0.145f, 0.82f), baseMat);
            Kit.Box(root, "Gate Plinth Top Inlay", new Vector3(0f, -1.448f, 0.19f), new Vector3(3.52f, 0.018f, 0.47f), trimMat);
            Kit.Box(root, "Gate Plinth Front Neon", new Vector3(0f, -1.497f, 0.548f), new Vector3(3.25f, 0.024f, 0.018f), mixed.ToNeon());
            Kit.WorldText(root, "Gate Destination", "DESTINATION  //  " + destination, new Vector3(0f, -1.404f, 0.46f), 0.052f, Color.Lerp(colorB, Color.white, 0.32f), TextAnchor.MiddleCenter, true, true, false);
            // Stepped approach pad in front of the plinth.
            Kit.Box(root, "Gate Approach Step", new Vector3(0f, -1.558f, 0.84f), new Vector3(2.65f, 0.085f, 0.55f), baseMat);
            Kit.Box(root, "Step Neon Inlay", new Vector3(0f, -1.510f, 0.80f), new Vector3(2.0f, 0.010f, 0.032f), mixed.ToNeon(), null, false);

            // Energy membrane rendered with the animated CyberForge/Portal shader.
            Material energy = new Material(Kit.PortalShader);
            energy.name = "Runtime // Portal Energy " + destination;
            energy.SetColor("_ColorA", colorA);
            energy.SetColor("_ColorB", colorB);
            energy.SetColor("_ColorC", new Color(0.84f, 0.96f, 1f, 1f));
            energy.SetFloat("_Intensity", 1.72f);
            energy.SetFloat("_Speed", 1.0f);
            energy.SetFloat("_Aspect", 1f);
            var disc = Kit.Quad(root, "Vortex Membrane", new Vector3(0f, 0f, 0.111f), new Vector2(2.23f, 2.23f), energy);
            disc.GetComponent<MeshRenderer>().receiveShadows = false;

            // Tiny orbiting plasma motes.
            var motes = Kit.Node("Plasma Motes", root, new Vector3(0f, 0f, 0.15f));
            for (int i = 0; i < 9; i++)
            {
                float a = i * 40f * Mathf.Deg2Rad;
                float radius = 0.95f + (i % 3) * 0.11f;
                var mote = Kit.Sphere(motes, "Mote " + i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f), Vector3.one * (0.026f + (i % 2) * 0.018f), i % 2 == 0 ? neonA : neonB);
                mote.AddComponent<Spin>().degreesPerSecond = i % 2 == 0 ? 65f : -55f;
            }
            var moteOrbit = motes.gameObject.AddComponent<Spin>();
            moteOrbit.degreesPerSecond = 16f;

            var light = Kit.PointLight(root, "Portal Core Light", new Vector3(0f, 0f, 1.02f), mixed, 2.15f, 6.8f);
            var vortex = root.gameObject.AddComponent<PortalVortex>();
            vortex.rings = new[] { pivotA, pivotB, pivotC };
            vortex.ringSpeeds = new[] { new Vector3(0f, 0f, 15f), new Vector3(0f, 0f, -22f), new Vector3(0f, 0f, 34f) };
            vortex.energyMaterial = energy;
            vortex.portalLight = light;
            vortex.baseLightIntensity = 2.15f;
            vortex.baseIntensity = 1.72f;
            vortex.colorA = colorA;
            vortex.colorB = colorB;
            return root;
        }

        private static Material ToNeon(this Color color)
        {
            string key = "runtime_gate_plinth_" + ColorUtility.ToHtmlStringRGB(color);
            return Kit.Solid(key, new Color(color.r * 0.2f, color.g * 0.2f, color.b * 0.2f), 0.4f, 0.65f, color, 2.0f);
        }
    }
}
