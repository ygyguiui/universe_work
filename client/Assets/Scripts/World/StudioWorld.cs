using System.Collections.Generic;
using UnityEngine;

namespace Starforge
{
    /// <summary>The floating orbital workshop: hero view, PC desk, monitor desk and the quantum portal behind the player.</summary>
    public class StudioWorld : MonoBehaviour
    {
        public Transform portalTransform;
        public CaseController caseController;
        public PartsBenchController partsBench;
        public ScreenDisplay screens;
        public PortalVortex portalVortex;
        [SerializeField] private List<HardwareDynamic> powerLinked = new List<HardwareDynamic>();
        private readonly List<Material> roomDynamics = new List<Material>();
        private Material[] roomBaseColors;
        private float[] roomBasePowers;
        private Color roomAccent = UITheme.Cyan;

        public static StudioWorld Build(Transform parent, List<Interactable> interactables, List<PortalZone> zones)
        {
            var root = Kit.Node("STUDIO // Orbital Workshop", parent);
            var world = root.gameObject.AddComponent<StudioWorld>();
            world.Construct(root, interactables, zones);
            return world;
        }

        private void Construct(Transform root, List<Interactable> interactables, List<PortalZone> zones)
        {
            const float D = 8.9f;
            const float H = 4.0f;

            // --- Architectural shell --------------------------------------------------------------
            Material floorMat = Textured("Studio Floor", ProceduralTextures.Floor("studio", new Color(0.10f, 0.15f, 0.22f), new Color(0.012f, 0.022f, 0.04f), new Color(0.08f, 0.50f, 0.74f), 4, 7), new Vector2(4.6f, 4.5f), new Color(0.93f, 0.98f, 1f), 0.55f, 0.79f);
            Material wallMat = Textured("Studio Wall Panels", ProceduralTextures.Wall("studio", new Color(0.095f, 0.13f, 0.19f), new Color(0.018f, 0.028f, 0.048f), new Color(0.10f, 0.38f, 0.54f), 23), new Vector2(4.4f, 2.0f), new Color(0.92f, 0.96f, 1f), 0.50f, 0.52f);
            Material ceilMat = Textured("Studio Ceiling Panels", ProceduralTextures.Ceiling("studio", new Color(0.055f, 0.082f, 0.125f), new Color(0.015f, 0.026f, 0.050f), new Color(0.08f, 0.50f, 0.78f)), new Vector2(4.2f, 4.2f), new Color(0.95f, 0.98f, 1f), 0.45f, 0.45f);
            Material frameMat = Kit.Solid("studio_frame", new Color(0.07f, 0.10f, 0.145f), 0.84f, 0.66f);
            Material darkMat = Kit.Solid("studio_dark", new Color(0.035f, 0.05f, 0.075f), 0.62f, 0.50f);
            Material trimMat = Kit.Solid("studio_trim", new Color(0.18f, 0.25f, 0.35f), 0.90f, 0.78f);
            Material glassMat = Kit.Solid("studio_window_glass", new Color(0.08f, 0.25f, 0.42f), 0.12f, 0.96f, UITheme.Cyan, 0.03f, 0.065f);
            Material cyanEmit = Kit.Solid("studio_cyan_emit", new Color(0.06f, 0.16f, 0.19f), 0.3f, 0.65f, UITheme.Cyan, 2.15f);
            Material pinkEmit = Kit.Solid("studio_pink_emit", new Color(0.16f, 0.055f, 0.10f), 0.3f, 0.65f, UITheme.Pink, 2.0f);
            Material violetEmit = Kit.Solid("studio_violet_emit", new Color(0.10f, 0.07f, 0.17f), 0.3f, 0.65f, UITheme.Violet, 1.65f);

            var floor = Kit.SolidBox(root, "Deck Floor", new Vector3(0f, -0.08f, 0f), new Vector3(9.25f, 0.16f, 9.08f), floorMat);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            // Back wall, side shell and huge viewport openings.
            Kit.SolidBox(root, "Back Bulkhead", new Vector3(0f, H * 0.5f, -4.43f), new Vector3(9.15f, H, 0.16f), wallMat);
            Kit.Box(root, "Ceiling", new Vector3(0f, H + 0.09f, 0f), new Vector3(9.3f, 0.18f, 9.15f), ceilMat);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 4.59f;
                Kit.Box(root, side < 0 ? "Left Sill" : "Right Sill", new Vector3(x, 0.40f, 0f), new Vector3(0.18f, 0.80f, D + 0.1f), frameMat);
                Kit.Box(root, side < 0 ? "Left Header" : "Right Header", new Vector3(x, 3.82f, 0f), new Vector3(0.18f, 0.38f, D + 0.1f), frameMat);
                Kit.SolidBox(root, side < 0 ? "Left Rear Column" : "Right Rear Column", new Vector3(x, H * 0.5f, -4.34f), new Vector3(0.20f, H, 0.28f), frameMat);
                Kit.SolidBox(root, side < 0 ? "Left Front Column" : "Right Front Column", new Vector3(x, H * 0.5f, 4.32f), new Vector3(0.20f, H, 0.26f), frameMat);
                Kit.Box(root, side < 0 ? "Left Glass" : "Right Glass", new Vector3(x + side * 0.015f, 2.18f, 0.0f), new Vector3(0.018f, 2.68f, 8.55f), glassMat, null, false);
                // Large mullions break the window into a believable panoramic bay while keeping the vista open.
                for (int m = 0; m < 2; m++)
                {
                    float z = m == 0 ? -1.75f : 1.65f;
                    Kit.Box(root, "Side Window Mullion", new Vector3(x, 2.18f, z), new Vector3(0.075f, 2.68f, 0.065f), trimMat);
                    Kit.Box(root, "Mullion Accent", new Vector3(x - side * 0.048f, 2.18f, z), new Vector3(0.012f, 1.40f, 0.023f), side < 0 ? pinkEmit : cyanEmit, null, false);
                }
                Kit.Box(root, "Baseboard Glow", new Vector3(side * 4.405f, 0.072f, 0.05f), new Vector3(0.015f, 0.024f, 7.75f), side < 0 ? pinkEmit : cyanEmit, null, false);
                Kit.Box(root, "Sill Inlay", new Vector3(x, 0.805f, 0f), new Vector3(0.23f, 0.025f, 8.5f), trimMat);
            }
            Kit.Box(root, "Front Sill", new Vector3(0f, 0.36f, 4.55f), new Vector3(9.12f, 0.72f, 0.20f), frameMat);
            Kit.Box(root, "Front Header", new Vector3(0f, 3.81f, 4.55f), new Vector3(9.12f, 0.40f, 0.20f), frameMat);
            Kit.Box(root, "Front Window", new Vector3(0f, 2.17f, 4.53f), new Vector3(8.9f, 2.62f, 0.018f), glassMat, null, false);
            Kit.BoxColliderOnly(root, "Front Window Barrier", new Vector3(0f, 2.0f, 4.62f), new Vector3(9.15f, 4.0f, 0.18f));
            Kit.BoxColliderOnly(root, "Left Window Barrier", new Vector3(-4.62f, 2.0f, 0f), new Vector3(0.18f, 4.0f, 9.0f));
            Kit.BoxColliderOnly(root, "Right Window Barrier", new Vector3(4.62f, 2.0f, 0f), new Vector3(0.18f, 4.0f, 9.0f));
            // slim vertical viewport mullions, kept to the edges so the initial planet composition stays clean
            Kit.Box(root, "Window Fin Left", new Vector3(-3.36f, 2.16f, 4.49f), new Vector3(0.065f, 2.64f, 0.08f), trimMat);
            Kit.Box(root, "Window Fin Left Light", new Vector3(-3.36f, 2.16f, 4.445f), new Vector3(0.014f, 1.35f, 0.02f), cyanEmit, null, false);
            Kit.Box(root, "Window Fin Right", new Vector3(3.44f, 2.16f, 4.49f), new Vector3(0.065f, 2.64f, 0.08f), trimMat);
            Kit.Box(root, "Window Fin Right Light", new Vector3(3.44f, 2.16f, 4.445f), new Vector3(0.014f, 1.35f, 0.02f), pinkEmit, null, false);
            Kit.Box(root, "Front Window Sill LED", new Vector3(0f, 0.743f, 4.44f), new Vector3(8.5f, 0.022f, 0.018f), pinkEmit, null, false);

            // Ceiling ribs and luminaires.
            for (int i = 0; i < 4; i++)
            {
                float z = -3.1f + i * 2.1f;
                Kit.Box(root, "Ceiling Cross Rib " + i, new Vector3(0f, 3.96f, z), new Vector3(9.0f, 0.10f, 0.085f), frameMat);
            }
            for (int i = 0; i < 3; i++)
            {
                float x = -2.8f + i * 2.8f;
                Kit.Box(root, "Ceiling Light Housing " + i, new Vector3(x, 3.972f, 0.65f), new Vector3(0.12f, 0.06f, 5.3f), darkMat);
                Kit.Box(root, "Ceiling Light Strip " + i, new Vector3(x, 3.932f, 0.65f), new Vector3(0.045f, 0.016f, 4.85f), i == 1 ? cyanEmit : Kit.Solid("studio_ceiling_soft", new Color(0.11f, 0.16f, 0.23f), 0.3f, 0.65f, new Color(0.50f, 0.62f, 0.78f), 1.20f), null, false);
                Kit.Box(root, "Ceiling Light End A " + i, new Vector3(x, 3.93f, -2.08f), new Vector3(0.16f, 0.03f, 0.11f), trimMat, null, false);
                Kit.Box(root, "Ceiling Light End B " + i, new Vector3(x, 3.93f, 3.38f), new Vector3(0.16f, 0.03f, 0.11f), trimMat, null, false);
            }
            // Linear wall sconces, geometric pipes and vertical light slots on the rear bulkhead.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int j = 0; j < 4; j++)
                {
                    float x = side * (2.25f + j * 0.46f);
                    float h = 1.45f + (j % 2) * 0.42f;
                    Kit.Box(root, "Bulkhead Light Slot", new Vector3(x, 1.30f + h * 0.5f, -4.335f), new Vector3(0.06f, h, 0.025f), j % 2 == 0 ? cyanEmit : violetEmit, null, false);
                    Kit.Box(root, "Bulkhead Slot Housing", new Vector3(x, 1.30f + h * 0.5f, -4.347f), new Vector3(0.13f, h + 0.12f, 0.020f), darkMat);
                }
                Kit.Box(root, "Bulkhead Base Glow", new Vector3(side * 2.4f, 0.16f, -4.33f), new Vector3(2.38f, 0.035f, 0.028f), side < 0 ? pinkEmit : cyanEmit, null, false);
                Kit.Box(root, "Bulkhead Horizontal Conduit", new Vector3(side * 2.45f, 3.42f, -4.31f), new Vector3(2.25f, 0.06f, 0.075f), trimMat);
                Kit.Box(root, "Bulkhead Upper Accent", new Vector3(side * 2.45f, 3.33f, -4.323f), new Vector3(1.35f, 0.022f, 0.025f), side < 0 ? cyanEmit : pinkEmit, null, false);
            }
            // Vertical corner light blades soften the window frames.
            Kit.Box(root, "Left Corner Blade", new Vector3(-4.36f, 1.80f, -4.28f), new Vector3(0.06f, 2.8f, 0.05f), pinkEmit, null, false);
            Kit.Box(root, "Right Corner Blade", new Vector3(4.36f, 1.80f, -4.28f), new Vector3(0.06f, 2.8f, 0.05f), cyanEmit, null, false);

            // Floor conduits and a subtle holographic landing circle.
            Kit.Box(root, "Floor Runner Left", new Vector3(-4.23f, 0.012f, 0.05f), new Vector3(0.032f, 0.012f, 7.72f), cyanEmit, null, false);
            Kit.Box(root, "Floor Runner Right", new Vector3(4.23f, 0.012f, 0.05f), new Vector3(0.032f, 0.012f, 7.72f), pinkEmit, null, false);
            Kit.GlowQuad(root, "Gate Floor Halo", new Vector3(0f, 0.022f, -3.08f), new Vector2(2.7f, 2.7f), UITheme.Cyan, 0.26f, new Vector3(90f, 0f, 0f));
            Kit.GlowQuad(root, "Start Floor Halo", new Vector3(0f, 0.022f, -1.45f), new Vector2(1.65f, 1.65f), UITheme.Pink, 0.18f, new Vector3(90f, 0f, 0f));
            Kit.Torus(root, "Floor Navigation Ring", new Vector3(0f, 0.020f, -1.45f), 0.62f, 0.012f, Kit.Solid("studio_floor_ring", new Color(0.06f, 0.14f, 0.20f), 0.4f, 0.6f, UITheme.Cyan, 1.1f), new Vector3(90f, 0f, 0f), 56, 6);
            for (int i = 0; i < 4; i++)
            {
                float z = -1.98f - i * 0.28f;
                Kit.Box(root, "Gate Guide Dash " + i, new Vector3(0f, 0.018f, z), new Vector3(0.24f - i * 0.03f, 0.012f, 0.035f), pinkEmit, null, false);
            }

            SpaceEnvironment.BuildStudioNebula(root);
            BuildExteriorHull(root);

            // --- The monitor desk on the left -------------------------------------------------------
            Material deskMat = Kit.Solid("studio_desktop", new Color(0.085f, 0.115f, 0.16f), 0.55f, 0.62f);
            Material deskTrim = Kit.Solid("studio_desktop_edge", new Color(0.18f, 0.25f, 0.34f), 0.82f, 0.72f);
            const float monitorDeskShift = 0.72f;
            // Standing-height workbenches so the player's eyes (desktop 1.68 m, VR ~1.6 m) face the PC case squarely instead of looking down at it.
            const float DeskLift = 0.34f;
            BuildDesk(root, "Monitor Desk", new Vector3(-2.30f + monitorDeskShift, 0.79f + DeskLift, 2.95f), new Vector3(2.14f, 0.065f, 0.90f), deskMat, deskTrim, pinkEmit);
            var monitorDeskGroup = Kit.Node("Monitor Desk // Display and Accessories", root, new Vector3(monitorDeskShift, DeskLift, 0f));
            BuildMonitors(monitorDeskGroup, deskMat, trimMat, darkMat, cyanEmit, pinkEmit);
            // Small desktop speaker pair and a stylus tumbler on the monitor desk.
            BuildSpeaker(root, new Vector3(-3.16f + monitorDeskShift, 0.865f + DeskLift, 2.61f), pinkEmit, 0.13f, -8f);
            BuildSpeaker(root, new Vector3(-1.40f + monitorDeskShift, 0.865f + DeskLift, 2.66f), cyanEmit, 0.12f, 12f);
            Kit.Cylinder(root, "Stylus Tumbler", new Vector3(-1.60f + monitorDeskShift, 0.90f + DeskLift, 3.12f), new Vector3(0.085f, 0.075f, 0.085f), Kit.Solid("studio_cup_dark", new Color(0.1f, 0.14f, 0.20f), 0.55f, 0.55f));
            Kit.Cylinder(root, "Stylus 1", new Vector3(-1.60f + monitorDeskShift, 1.005f + DeskLift, 3.12f), new Vector3(0.014f, 0.13f, 0.014f), pinkEmit, new Vector3(0f, 0f, 8f), false);
            Kit.Cylinder(root, "Stylus 2", new Vector3(-1.62f + monitorDeskShift, 1.00f + DeskLift, 3.11f), new Vector3(0.012f, 0.105f, 0.012f), trimMat, new Vector3(4f, 0f, -10f), false);
            // Desk mat + stylus tablet.
            Kit.Box(root, "Monitor Desk Mat", new Vector3(-2.13f + monitorDeskShift, 0.825f + DeskLift, 2.63f), new Vector3(0.92f, 0.008f, 0.31f), Kit.Solid("studio_deskmat_pink", new Color(0.07f, 0.055f, 0.09f), 0.1f, 0.35f), new Vector3(0f, 3f, 0f), false);
            Kit.Box(root, "Drawing Tablet", new Vector3(-2.17f + monitorDeskShift, 0.844f + DeskLift, 2.67f), new Vector3(0.46f, 0.024f, 0.28f), darkMat, new Vector3(0f, 4f, 0f));
            Kit.Box(root, "Drawing Tablet Screen", new Vector3(-2.185f + monitorDeskShift, 0.858f + DeskLift, 2.67f), new Vector3(0.37f, 0.006f, 0.20f), Kit.Solid("studio_tablet_screen", new Color(0.04f, 0.11f, 0.16f), 0.4f, 0.90f, UITheme.Cyan, 0.26f), new Vector3(0f, 4f, 0f), false);

            // --- Hero PC desk on the right ----------------------------------------------------------
            BuildDesk(root, "PC Desk", new Vector3(1.115f, 0.79f + DeskLift, 2.99f), new Vector3(3.06f, 0.065f, 1.06f), deskMat, deskTrim, cyanEmit);
            // Raised edge and coiled cable detail.
            Kit.Box(root, "PC Desk Back Riser", new Vector3(1.12f, 0.86f + DeskLift, 3.48f), new Vector3(2.96f, 0.08f, 0.048f), darkMat);
            Kit.Box(root, "PC Desk Riser Light", new Vector3(1.12f, 0.881f + DeskLift, 3.449f), new Vector3(2.56f, 0.018f, 0.018f), cyanEmit, null, false);
            Kit.Box(root, "PC Desk Front Glow", new Vector3(1.12f, 0.742f + DeskLift, 2.458f), new Vector3(2.62f, 0.018f, 0.016f), cyanEmit, null, false);
            Kit.Box(root, "PC Desk Catwalk Pad", new Vector3(1.10f, 0.826f + DeskLift, 2.94f), new Vector3(2.80f, 0.008f, 0.84f), Kit.Solid("studio_deskmat_dark", new Color(0.035f, 0.056f, 0.082f), 0.1f, 0.38f), null, false);
            Kit.Box(root, "Desk Pad Edge Pink", new Vector3(0.34f, 0.832f + DeskLift, 2.527f), new Vector3(0.88f, 0.008f, 0.018f), Kit.Solid("studio_deskmat_pink_line", new Color(0.14f, 0.06f, 0.1f), 0.2f, 0.6f, UITheme.Pink, 1.25f), null, false);
            Kit.Box(root, "Desk Pad Edge Cyan", new Vector3(1.42f, 0.832f + DeskLift, 3.352f), new Vector3(0.70f, 0.008f, 0.018f), Kit.Solid("studio_deskmat_cyan_line", new Color(0.06f, 0.12f, 0.15f), 0.2f, 0.6f, UITheme.Cyan, 1.25f), null, false);
            // The desktop meshes carry no colliders, so add an invisible surface: it is the landing spot for the
            // removable glass cover once it is lifted off the rig.
            Kit.BoxColliderOnly(root, "PC Desk Surface", new Vector3(1.115f, 0.8125f + DeskLift, 2.99f), new Vector3(3.06f, 0.02f, 1.06f));

            // Hero PC case stands upright on the desk with the tempered-glass / motherboard side turned squarely toward the player's spawn.
            // Keep the rig's base seated on the desk pad (y = 0.830 + DeskLift) at the hardware-fitted WorldScale.
            caseController = CaseController.Build(root, new Vector3(1.300f, 0.830f + DeskLift + 0.43f * CaseController.WorldScale, 2.880f), new Vector3(0f, -72f, 0f));
            // Extra staging table right beside the rig: chosen parts are physically laid out here after returning from the market.
            partsBench = PartsBenchController.Build(root, new Vector3(3.43f, 0.79f + DeskLift, 2.99f));

            // The desktop stays clear beside the rig so the removable glass cover can be set down there.
            BuildPlant(root, new Vector3(2.38f, 0.86f + DeskLift, 3.16f), 0.32f);
            BuildMug(root, new Vector3(2.28f, 0.90f + DeskLift, 2.69f), pinkEmit);
            BuildHeadsetStand(root, new Vector3(-0.20f, 0.85f + DeskLift, 3.24f), trimMat, cyanEmit);

            // Holographic overhead wordmark above the rig, with a soft additive aura.
            var holo = Kit.Node("Hologram // Studio Wordmark", root, new Vector3(1.16f, 3.16f, 3.26f), new Vector3(0f, 180f, 0f));
            Kit.GlowQuad(holo, "Holo Title Bloom", new Vector3(0f, 0.02f, -0.04f), new Vector2(2.7f, 1.0f), UITheme.Cyan, 0.15f);
            var titleGradient = UITheme.Hex("#B9F6FF");
            Kit.WorldText(holo, "STARFORGE", "STARFORGE", new Vector3(0f, 0.01f, 0f), 0.245f, titleGradient, TextAnchor.MiddleCenter, true, false, true);
            Kit.WorldText(holo, "Lab Caption", "ORBITAL HARDWARE LAB   //   BAY 07", new Vector3(0f, -0.17f, 0f), 0.050f, UITheme.Cyan, TextAnchor.MiddleCenter, true, true, false);
            Kit.Box(holo, "Holo Rule Left", new Vector3(-0.98f, -0.168f, -0.005f), new Vector3(0.41f, 0.008f, 0.008f), cyanEmit, null, false);
            Kit.Box(holo, "Holo Rule Right", new Vector3(0.98f, -0.168f, -0.005f), new Vector3(0.41f, 0.008f, 0.008f), cyanEmit, null, false);
            Kit.Torus(holo, "Holo Orbit", new Vector3(0f, 0.02f, -0.03f), 1.39f, 0.008f, cyanEmit, new Vector3(82f, 0f, 9f), 96, 5);
            holo.gameObject.AddComponent<Bob>().amplitude = new Vector3(0f, 0.024f, 0f);
            holo.gameObject.GetComponent<Bob>().speed = 0.72f;
            Kit.GlowQuad(root, "Rim Glow // Cyan", new Vector3(3.38f, 2.48f, 3.65f), new Vector2(2.1f, 2.1f), UITheme.Cyan, 0.11f, new Vector3(0f, 0f, 18f));
            Kit.GlowQuad(root, "Rim Glow // Pink", new Vector3(-3.95f, 2.45f, 2.77f), new Vector2(2.6f, 2.6f), UITheme.Pink, 0.11f);

            // A small hovering maintenance drone adds life without blocking the desks.
            BuildDrone(root, new Vector3(-0.95f, 2.86f, 1.78f), cyanEmit, pinkEmit, darkMat, trimMat);

            // --- Portal on the rear bulkhead (behind initial player heading) -------------------------
            var portal = PortalBuilder.Build(root, new Vector3(0f, 1.59f, -4.31f), darkMat, trimMat, new Color(0.05f, 0.85f, 1f), new Color(1f, 0.18f, 0.72f), "QUANTUM GATE", "ORBITAL TRANSIT  //  GATE 07", "NEON BAZAAR");
            portalTransform = portal;
            portalVortex = portal.GetComponent<PortalVortex>();
            zones.Add(new PortalZone { targetRoom = "market", center = new Vector3(0f, 1.6f, -4.18f), radius = 0.95f });

            // --- Lighting ----------------------------------------------------------------------------
            var key = Kit.PointLight(root, "Key // Ceiling Softbox", new Vector3(0.35f, 3.48f, 1.25f), new Color(0.65f, 0.80f, 1f), 1.75f, 8.8f);
            var fillPink = Kit.PointLight(root, "Fill // Magenta Bounce", new Vector3(-2.45f, 2.65f, 1.0f), new Color(1f, 0.36f, 0.66f), 0.9f, 6.0f);
            var fillCyan = Kit.PointLight(root, "Rim // Cyan From Window", new Vector3(2.9f, 2.65f, 1.3f), new Color(0.28f, 0.85f, 1f), 0.85f, 5.5f);
            var portalGlow = Kit.PointLight(portal, "Portal Bounce", new Vector3(0f, 0.05f, 0.85f), new Color(0.36f, 0.6f, 1f), 2.2f, 6.5f);

            // Interaction registration.
            var caseIt = MakeInteractable(root, "Open Assembly // Case", new Vector3(1.17f, 1.34f + 0.34f, 2.90f), InteractionKind.Case, PartCategory.CPU, "AURORA-X 主机", "打开装机台", UITheme.Cyan, 5.4f, 11.5f);
            caseIt.available = false; // The old modal/open-workbench path is retired: assembly is done directly in first person.
            interactables.Add(caseIt);
            var powerIt = MakeInteractable(root, "Power Key // Focus", caseController.PowerButtonWorld, InteractionKind.Power, PartCategory.CPU, "电源键  //  POWER", "按下电源键开机", new Color(1f, 0.30f, 0.42f), 5.5f, 5.0f);
            powerIt.available = false; // Becomes active in RefreshUiOnly once all five parts are physically seated.
            interactables.Add(powerIt);
            var portalIt = MakeInteractable(root, "Quantum Gate // Focus", new Vector3(0f, 1.64f, -4.18f), InteractionKind.Portal, PartCategory.CPU, "量子传送门", "前往霓虹集市", UITheme.Pink, 6.2f, 16f);
            interactables.Add(portalIt);
        }

        private static Interactable MakeInteractable(Transform root, string name, Vector3 pos, InteractionKind kind, PartCategory cat, string title, string action, Color accent, float range, float angle)
        {
            var t = Kit.Node(name, root, pos);
            var it = t.gameObject.AddComponent<Interactable>();
            it.kind = kind;
            it.category = cat;
            it.title = title;
            it.actionHint = action;
            it.accent = accent;
            it.range = range;
            it.focusAngle = angle;
            return it;
        }

        public static Material Textured(string name, Texture2D tex, Vector2 tiling, Color color, float metallic, float smoothness, Color? emission = null, float emissionPower = 0f)
        {
            var mat = new Material(Kit.StandardShader);
            mat.name = name;
            mat.mainTexture = tex;
            mat.mainTextureScale = tiling;
            mat.SetColor("_Color", color);
            mat.SetFloat("_Metallic", metallic * 0.35f);
            mat.SetFloat("_Glossiness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", emission.Value * emissionPower);
            }
            return mat;
        }

        private static void BuildDesk(Transform root, string name, Vector3 topCenter, Vector3 topSize, Material deskMat, Material trimMat, Material glowMat)
        {
            var top = Kit.SolidBox(root, name + " // Top", topCenter, topSize, deskMat);
            float half = topSize.y * 0.5f;
            Kit.Box(root, name + " // Front Edge", new Vector3(topCenter.x, topCenter.y - 0.008f, topCenter.z - topSize.z * 0.5f + 0.012f), new Vector3(topSize.x, 0.032f, 0.035f), trimMat);
            float legH = topCenter.y - half;
            float legX = topSize.x * 0.5f - 0.13f;
            float legZ = topSize.z * 0.5f - 0.14f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                var leg = Kit.SolidBox(root, name + " // Side Frame", new Vector3(topCenter.x + sx * legX, legH * 0.5f, topCenter.z), new Vector3(0.075f, legH, topSize.z - 0.19f), deskMat);
                Kit.Box(root, name + " // Frame Trim", new Vector3(topCenter.x + sx * legX + sx * 0.041f, legH * 0.5f + 0.03f, topCenter.z - (topSize.z - 0.19f) * 0.5f + 0.012f), new Vector3(0.016f, legH - 0.14f, 0.024f), trimMat);
                Kit.Box(root, name + " // Side Neon", new Vector3(topCenter.x + sx * legX, legH * 0.5f + 0.12f, topCenter.z - topSize.z * 0.5f + 0.27f), new Vector3(0.032f, legH * 0.58f, 0.014f), glowMat, null, false);
                Kit.Box(root, name + " // Foot", new Vector3(topCenter.x + sx * legX, 0.035f, topCenter.z), new Vector3(0.12f, 0.07f, topSize.z - 0.12f), Kit.Solid("studio_foot", new Color(0.05f, 0.07f, 0.1f), 0.7f, 0.55f));
            }
            Kit.Box(root, name + " // Rear Beam", new Vector3(topCenter.x, legH - 0.09f, topCenter.z + topSize.z * 0.5f - 0.15f), new Vector3(topSize.x - 0.36f, 0.065f, 0.05f), trimMat);
            // cable tray and a soft light haze beneath the desk
            Kit.Box(root, name + " // Cable Tray", new Vector3(topCenter.x, legH - 0.13f, topCenter.z + 0.10f), new Vector3(topSize.x - 0.56f, 0.045f, 0.16f), Kit.Solid("studio_tray", new Color(0.035f, 0.05f, 0.07f), 0.55f, 0.44f));
            Kit.Box(root, name + " // Under Desk LED", new Vector3(topCenter.x, topCenter.y - half - 0.026f, topCenter.z - topSize.z * 0.5f + 0.12f), new Vector3(topSize.x - 0.34f, 0.016f, 0.025f), glowMat, null, false);
        }

        private void BuildMonitors(Transform root, Material deskMat, Material trimMat, Material darkMat, Material cyanEmit, Material pinkEmit)
        {
            Material screenOff = Kit.Solid("monitor_off", new Color(0.012f, 0.022f, 0.036f), 0.30f, 0.90f);
            Material screenPost = new Material(Kit.UnlitTextureShader);
            screenPost.name = "Monitor // Screen Startup";
            screenPost.mainTexture = ProceduralTextures.BootDisplay(0);
            Material screenLogo = new Material(Kit.UnlitTextureShader);
            screenLogo.name = "Monitor // Screen Starting";
            screenLogo.mainTexture = ProceduralTextures.BootDisplay(1);
            Material screenWelcome = new Material(Kit.UnlitTextureShader);
            screenWelcome.name = "Monitor // Screen Welcome";
            screenWelcome.mainTexture = ProceduralTextures.BootDisplay(2);
            Material screenOnMain = new Material(Kit.UnlitTextureShader);
            screenOnMain.name = "Monitor // Screen Standard Desktop";
            screenOnMain.mainTexture = ProceduralTextures.BootDisplay(3);
            Material screenOnSide = new Material(Kit.UnlitTextureShader);
            screenOnSide.name = "Monitor // Screen Secondary Lock";
            screenOnSide.mainTexture = ProceduralTextures.PortraitDesktop();
            Color housing = new Color(0.052f, 0.07f, 0.105f);
            Material monitorMat = Kit.Solid("monitor_housing", housing, 0.68f, 0.62f);
            Material monitorEdge = Kit.Solid("monitor_edge", new Color(0.17f, 0.24f, 0.32f), 0.83f, 0.73f);

            // Main 21:9-style ultrawide.
            var main = Kit.Node("Monitor // Ultra-Wide", root, new Vector3(-2.10f, 1.39f, 3.04f), new Vector3(0f, 180f, 0f));
            Kit.Box(main, "Housing", Vector3.zero, new Vector3(1.36f, 0.62f, 0.055f), monitorMat);
            Kit.Box(main, "Backplate", new Vector3(0f, 0f, -0.038f), new Vector3(1.26f, 0.52f, 0.038f), darkMat);
            Kit.Box(main, "Top Edge", new Vector3(0f, 0.307f, 0.018f), new Vector3(1.35f, 0.018f, 0.048f), monitorEdge);
            Kit.Box(main, "Bottom Chin", new Vector3(0f, -0.306f, 0.017f), new Vector3(1.35f, 0.026f, 0.053f), monitorEdge);
            Kit.Box(main, "Side Edge L", new Vector3(-0.675f, 0f, 0.016f), new Vector3(0.018f, 0.60f, 0.047f), monitorEdge);
            Kit.Box(main, "Side Edge R", new Vector3(0.675f, 0f, 0.016f), new Vector3(0.018f, 0.60f, 0.047f), monitorEdge);
            var mainScreenGo = Kit.Quad(main, "Screen Panel", new Vector3(0f, 0f, 0.0315f), new Vector2(1.18f, 0.535f), screenOff, new Vector3(0f, 180f, 0f));
            var mainRenderer = mainScreenGo.GetComponent<MeshRenderer>();
            Kit.WorldText(main, "Bezel Wordmark", "STARFORGE  VISION", new Vector3(0f, -0.305f, 0.048f), 0.026f, new Color(0.45f, 0.59f, 0.70f), TextAnchor.MiddleCenter, true, true, false);
            Kit.Box(main, "Status LED", new Vector3(0.63f, -0.306f, 0.045f), new Vector3(0.022f, 0.008f, 0.013f), cyanEmit, null, false);
            Kit.Box(main, "Stand Neck", new Vector3(0f, -0.415f, -0.075f), new Vector3(0.075f, 0.27f, 0.065f), monitorMat);
            Kit.Box(main, "Stand Foot", new Vector3(0f, -0.5275f, -0.055f), new Vector3(0.39f, 0.025f, 0.25f), monitorEdge);
            Kit.Box(main, "Stand Foot Inset", new Vector3(0f, -0.53f, -0.035f), new Vector3(0.22f, 0.016f, 0.19f), darkMat);
            Kit.Box(main, "Rear Light Bar", new Vector3(0f, 0f, -0.07f), new Vector3(0.95f, 0.03f, 0.035f), pinkEmit);

            // Portrait telemetry display.
            var side = Kit.Node("Monitor // Telemetry Portrait", root, new Vector3(-3.03f, 1.365f, 3.00f), new Vector3(0f, 174f, 0f));
            Kit.Box(side, "Housing", Vector3.zero, new Vector3(0.505f, 0.68f, 0.055f), monitorMat);
            Kit.Box(side, "Backplate", new Vector3(0f, 0f, -0.038f), new Vector3(0.44f, 0.60f, 0.035f), darkMat);
            Kit.Box(side, "Top Edge", new Vector3(0f, 0.337f, 0.018f), new Vector3(0.50f, 0.018f, 0.048f), monitorEdge);
            Kit.Box(side, "Bottom Chin", new Vector3(0f, -0.337f, 0.018f), new Vector3(0.50f, 0.022f, 0.05f), monitorEdge);
            var sideScreenGo = Kit.Quad(side, "Screen Panel", new Vector3(0f, 0f, 0.0315f), new Vector2(0.425f, 0.61f), screenOff, new Vector3(0f, 180f, 0f));
            var sideRenderer = sideScreenGo.GetComponent<MeshRenderer>();
            Kit.Box(side, "Status LED", new Vector3(0.20f, -0.337f, 0.045f), new Vector3(0.018f, 0.007f, 0.013f), pinkEmit, null, false);
            Kit.Box(side, "Stand Neck", new Vector3(0f, -0.445f, -0.065f), new Vector3(0.065f, 0.24f, 0.06f), monitorMat);
            Kit.Box(side, "Stand Foot", new Vector3(0f, -0.5225f, -0.05f), new Vector3(0.31f, 0.025f, 0.22f), monitorEdge);

            // Main monitor overlays are unparented from the rotated quads so Chinese glyphs stay upright. This is an ordinary Chinese desktop.
            var osRoot = Kit.Node("OS Overlay // Standard Desktop", root);
            osRoot.gameObject.SetActive(false);
            string[] desktopLabels = { "此电脑", "回收站", "浏览器", "文档", "图片", "设置" };
            float[] labelX = { -2.605f, -2.507f };
            float[] labelY = { 1.518f, 1.422f, 1.325f };
            for (int col = 0; col < 2; col++)
                for (int row = 0; row < 3; row++)
                    Kit.WorldText(osRoot, "Desktop Icon Label // " + desktopLabels[col * 3 + row], desktopLabels[col * 3 + row],
                        new Vector3(labelX[col], labelY[row], 2.999f), 0.026f, new Color(0.96f, 0.985f, 1f), TextAnchor.MiddleCenter, true, true, false, 0f);
            Kit.WorldText(osRoot, "Search Label", "搜索", new Vector3(-2.471f, 1.1535f, 2.999f), 0.026f, new Color(0.79f, 0.89f, 0.97f), TextAnchor.MiddleCenter, true, false, false, 0f);
            Kit.WorldText(osRoot, "Input Method", "中", new Vector3(-1.672f, 1.153f, 2.999f), 0.025f, new Color(0.86f, 0.94f, 1f), TextAnchor.MiddleCenter, true, false, false, 0f);
            Kit.WorldText(osRoot, "Desktop Clock", "22:48", new Vector3(-1.565f, 1.160f, 2.999f), 0.028f, new Color(0.96f, 0.985f, 1f), TextAnchor.MiddleRight, true, true, false, 0f);
            Kit.WorldText(osRoot, "Desktop Date", "2026/12/19", new Vector3(-1.565f, 1.137f, 2.999f), 0.017f, new Color(0.80f, 0.90f, 0.97f), TextAnchor.MiddleRight, true, true, false, 0f);

            // Normal Chinese PC startup: black brand splash -> blue starting screen -> welcome -> desktop.
            var postRoot = Kit.Node("OS Overlay // Startup Logo", root);
            Kit.WorldText(postRoot, "Startup Brand", "STARFORGE", new Vector3(-2.10f, 1.438f, 2.999f), 0.096f, new Color(0.92f, 0.96f, 1f), TextAnchor.MiddleCenter, true, true, false, 0f);
            Kit.WorldText(postRoot, "Startup Message", "正在启动，请稍候…", new Vector3(-2.10f, 1.32f, 2.999f), 0.036f, new Color(0.80f, 0.87f, 0.95f), TextAnchor.MiddleCenter, true, false, false, 0f);
            Kit.WorldText(postRoot, "Startup Hint", "正在初始化硬件", new Vector3(-2.10f, 1.226f, 2.999f), 0.025f, new Color(0.52f, 0.63f, 0.75f), TextAnchor.MiddleCenter, true, false, false, 0f);
            postRoot.gameObject.SetActive(false);

            var logoRoot = Kit.Node("OS Overlay // Starting", root);
            Kit.WorldText(logoRoot, "Starting Message", "正在启动", new Vector3(-2.10f, 1.245f, 2.999f), 0.042f, new Color(0.97f, 0.99f, 1f), TextAnchor.MiddleCenter, true, false, false, 0f);
            Kit.WorldText(logoRoot, "Starting Hint", "请稍候…", new Vector3(-2.10f, 1.19f, 2.999f), 0.025f, new Color(0.84f, 0.94f, 1f), TextAnchor.MiddleCenter, true, false, false, 0f);
            logoRoot.gameObject.SetActive(false);

            var welcomeRoot = Kit.Node("OS Overlay // Chinese Welcome", root);
            Kit.WorldText(welcomeRoot, "Welcome Title", "欢迎", new Vector3(-2.10f, 1.347f, 2.999f), 0.062f, new Color(0.97f, 0.99f, 1f), TextAnchor.MiddleCenter, true, false, false, 0f);
            Kit.WorldText(welcomeRoot, "Welcome Sub", "正在准备你的桌面…", new Vector3(-2.10f, 1.267f, 2.999f), 0.031f, new Color(0.88f, 0.96f, 1f), TextAnchor.MiddleCenter, true, false, false, 0f);
            Kit.WorldText(welcomeRoot, "Welcome Hint", "你的文件和应用即将就绪", new Vector3(-2.10f, 1.207f, 2.999f), 0.021f, new Color(0.75f, 0.89f, 0.97f), TextAnchor.MiddleCenter, true, false, false, 0f);
            welcomeRoot.gameObject.SetActive(false);

            // The portrait display shows a clean Chinese lock screen with a clock and date.
            var sideOverlay = Kit.Node("OS Overlay // Secondary Lock Screen", root);
            Kit.WorldText(sideOverlay, "Secondary Brand", "星隙电脑", new Vector3(-3.03f, 1.585f, 2.941f), 0.032f, new Color(0.92f, 0.97f, 1f), TextAnchor.MiddleCenter, true, false, false, 0f);
            Kit.WorldText(sideOverlay, "Secondary Clock", "22:48", new Vector3(-3.03f, 1.448f, 2.941f), 0.132f, new Color(0.97f, 0.99f, 1f), TextAnchor.MiddleCenter, true, true, false, 0f);
            Kit.WorldText(sideOverlay, "Secondary Date", "2026年12月19日  星期六", new Vector3(-3.03f, 1.323f, 2.941f), 0.025f, new Color(0.93f, 0.97f, 1f), TextAnchor.MiddleCenter, true, false, false, 0f);
            Kit.WorldText(sideOverlay, "Secondary Hint", "按任意键继续", new Vector3(-3.03f, 1.17f, 2.941f), 0.026f, new Color(0.85f, 0.93f, 0.99f), TextAnchor.MiddleCenter, true, false, false, 0f);
            sideOverlay.gameObject.SetActive(false);

            var glowLight = Kit.PointLight(root, "Monitor Screen Bounce", new Vector3(-2.25f, 1.43f, 2.52f), new Color(0.30f, 0.78f, 1f), 0.0f, 3.35f);
            screens = root.gameObject.AddComponent<ScreenDisplay>();
            screens.screenRenderer = mainRenderer;
            screens.offMaterial = screenOff;
            screens.onMaterial = screenOnMain;
            screens.onOnlyOverlays = new[] { osRoot.gameObject };
            screens.postMaterial = screenPost;
            screens.logoMaterial = screenLogo;
            screens.welcomeMaterial = screenWelcome;
            screens.desktopMaterial = screenOnMain;
            screens.postOverlays = new[] { postRoot.gameObject };
            screens.logoOverlays = new[] { logoRoot.gameObject };
            screens.welcomeOverlays = new[] { welcomeRoot.gameObject };
            screens.desktopOverlays = new[] { osRoot.gameObject };
            // Side renderer should simply be driven explicitly; register it as an extra on/off pair below.
            screens.screenGlow = glowLight;
            screens.glowIntensity = 1.25f;
            var sideExtra = sideScreenGo.AddComponent<MonitorLinkedPanel>();
            sideExtra.screenRenderer = sideRenderer;
            sideExtra.offMaterial = screenOff;
            sideExtra.onMaterial = screenOnSide;
            sideExtra.overlay = sideOverlay.gameObject;
            sideExtra.glow = glowLight;
            sideExtra.glowIntensity = 1.25f;
            screens.SetPowered(false);
            sideExtra.SetPowered(false);
        }

        private void BuildPlant(Transform root, Vector3 pos, float scale)
        {
            var plant = Kit.Node("Desk Succulent", root, pos);
            Material pot = Kit.Solid("plant_pot", new Color(0.08f, 0.11f, 0.15f), 0.2f, 0.45f);
            Material leafA = Kit.Solid("plant_leaf_a", new Color(0.12f, 0.42f, 0.25f), 0.05f, 0.48f);
            Material leafB = Kit.Solid("plant_leaf_b", new Color(0.28f, 0.66f, 0.36f), 0.05f, 0.5f);
            Kit.Cylinder(plant, "Ceramic Pot", new Vector3(0f, 0.07f * scale * 2f, 0f), new Vector3(0.16f * scale * 2f, 0.075f * scale, 0.16f * scale * 2f), pot);
            Kit.Torus(plant, "Pot Rim", new Vector3(0f, 0.145f * scale * 2f, 0f), 0.083f * scale * 2f, 0.013f * scale * 2f, Kit.Solid("plant_rim", new Color(0.20f, 0.28f, 0.38f), 0.7f, 0.62f), new Vector3(90f, 0f, 0f), 24, 6);
            for (int i = 0; i < 9; i++)
            {
                float ang = i * 137.5f * Mathf.Deg2Rad;
                float r = (0.035f + (i % 3) * 0.018f) * scale;
                var leaf = Kit.Node("Leaf " + i, plant, new Vector3(Mathf.Cos(ang) * r, (0.22f + (i % 4) * 0.035f) * scale, Mathf.Sin(ang) * r));
                leaf.localEulerAngles = new Vector3(-22f + (i % 3) * 15f, -ang * Mathf.Rad2Deg, 25f * Mathf.Sin(i * 1.7f));
                Kit.Sphere(leaf, "Blade", Vector3.zero, new Vector3(0.065f, 0.16f, 0.045f) * scale * 2f, i % 2 == 0 ? leafA : leafB, false);
            }
        }

        private void BuildMug(Transform root, Vector3 pos, Material neonMat)
        {
            var mug = Kit.Node("Ceramic Mug", root, pos);
            Kit.Cylinder(mug, "Body", new Vector3(0f, 0.058f, 0f), new Vector3(0.088f, 0.058f, 0.088f), Kit.Solid("mug_body", new Color(0.72f, 0.81f, 0.88f), 0.12f, 0.76f));
            Kit.Cylinder(mug, "Coffee", new Vector3(0f, 0.117f, 0f), new Vector3(0.077f, 0.004f, 0.077f), Kit.Solid("mug_coffee", new Color(0.10f, 0.04f, 0.02f), 0.05f, 0.82f));
            Kit.Torus(mug, "Stripe", new Vector3(0f, 0.066f, 0f), 0.0455f, 0.006f, neonMat, new Vector3(90f, 0f, 0f), 32, 5);
            Kit.Torus(mug, "Handle", new Vector3(0.053f, 0.058f, 0f), 0.032f, 0.008f, Kit.Solid("mug_body", new Color(0.72f, 0.81f, 0.88f), 0.12f, 0.76f), new Vector3(0f, 0f, 0f), 28, 6);
        }

        private void BuildHeadsetStand(Transform root, Vector3 pos, Material metal, Material glow)
        {
            var stand = Kit.Node("Headset Stand", root, pos);
            Kit.Cylinder(stand, "Weighted Base", new Vector3(0f, 0.014f, 0f), new Vector3(0.19f, 0.014f, 0.19f), Kit.Solid("headset_base", new Color(0.06f, 0.08f, 0.115f), 0.72f, 0.55f));
            Kit.Box(stand, "Stem", new Vector3(0f, 0.20f, 0f), new Vector3(0.035f, 0.37f, 0.04f), metal);
            Kit.Torus(stand, "Stem Light", new Vector3(0f, 0.13f, 0f), 0.027f, 0.007f, glow, new Vector3(90f, 0f, 0f), 20, 5);
            Kit.Box(stand, "Headrest", new Vector3(0f, 0.385f, 0f), new Vector3(0.19f, 0.035f, 0.055f), metal);
            Kit.Torus(stand, "Headband", new Vector3(0f, 0.40f, 0f), 0.10f, 0.024f, Kit.Solid("headset_dark", new Color(0.07f, 0.09f, 0.125f), 0.35f, 0.5f), new Vector3(0f, 0f, 0f), 32, 8);
            Kit.Sphere(stand, "Left Cup", new Vector3(-0.137f, 0.315f, 0.015f), new Vector3(0.085f, 0.14f, 0.11f), Kit.Solid("headset_cup", new Color(0.09f, 0.12f, 0.17f), 0.42f, 0.56f));
            Kit.Sphere(stand, "Right Cup", new Vector3(0.137f, 0.315f, 0.015f), new Vector3(0.085f, 0.14f, 0.11f), Kit.Solid("headset_cup", new Color(0.09f, 0.12f, 0.17f), 0.42f, 0.56f));
            Kit.Torus(stand, "Left Cup Glow", new Vector3(-0.146f, 0.315f, 0.064f), 0.056f, 0.007f, glow, null, 28, 6);
            Kit.Torus(stand, "Right Cup Glow", new Vector3(0.128f, 0.315f, 0.064f), 0.056f, 0.007f, glow, null, 28, 6);
        }

        private void BuildSpeaker(Transform root, Vector3 pos, Material accent, float size, float yaw)
        {
            var sp = Kit.Node("Desktop Speaker", root, pos, new Vector3(0f, yaw + 180f, 0f));
            Material shell = Kit.Solid("speaker_shell", new Color(0.08f, 0.105f, 0.145f), 0.42f, 0.52f);
            Material coneMat = Kit.Solid("speaker_cone", new Color(0.03f, 0.042f, 0.06f), 0.25f, 0.46f);
            Kit.Box(sp, "Cabinet", new Vector3(0f, size * 0.5f, 0f), new Vector3(size * 1.25f, size * 2.0f, size), shell, new Vector3(18f, 0f, 0f));
            HardwareModels.Coin(sp, "Woofer", new Vector3(0f, size * 0.65f, -size * 0.47f), size * 0.82f, size * 0.09f, coneMat);
            Kit.Torus(sp, "Woofer Ring", new Vector3(0f, size * 0.65f, -size * 0.515f), size * 0.33f, size * 0.032f, accent, null, 28, 6);
            HardwareModels.Coin(sp, "Tweeter", new Vector3(0f, size * 1.42f, -size * 0.37f), size * 0.33f, size * 0.07f, coneMat);
        }

        private void BuildDrone(Transform root, Vector3 pos, Material cyan, Material pink, Material dark, Material trim)
        {
            var drone = Kit.Node("Maintenance Drone // KITE-3", root, pos);
            Kit.Sphere(drone, "Core", Vector3.zero, new Vector3(0.23f, 0.115f, 0.20f), Kit.Solid("drone_core", new Color(0.34f, 0.42f, 0.52f), 0.85f, 0.72f));
            Kit.Torus(drone, "Equator Light", Vector3.zero, 0.114f, 0.013f, cyan, new Vector3(90f, 0f, 0f), 36, 6);
            HardwareModels.Coin(drone, "Eye", new Vector3(0f, 0.01f, -0.098f), 0.09f, 0.027f, dark);
            HardwareModels.Coin(drone, "Eye Iris", new Vector3(0f, 0.01f, -0.116f), 0.036f, 0.012f, pink);
            BuildRotorRig(drone, "Rotor Arm L", new Vector3(-0.19f, 0.04f, 0f), new Vector3(0f, 0f, 1f), cyan, trim);
            BuildRotorRig(drone, "Rotor Arm R", new Vector3(0.19f, 0.04f, 0f), new Vector3(0f, 0f, 1f), pink, trim);
            var bob = drone.gameObject.AddComponent<Bob>();
            bob.amplitude = new Vector3(0.08f, 0.09f, 0.05f);
            bob.speed = 0.82f;
            bob.rotateAmplitude = new Vector3(2.5f, 6f, 3f);
            bob.phase = 1.7f;
            Kit.GlowQuad(drone, "Thruster Haze", new Vector3(0f, -0.13f, 0f), new Vector2(0.54f, 0.26f), UITheme.Cyan, 0.24f, new Vector3(90f, 0f, 0f));
        }

        private void BuildRotorRig(Transform parent, string name, Vector3 localPos, Vector3 axis, Material glowMat, Material trim)
        {
            var arm = Kit.Node(name, parent, localPos);
            Kit.BarBetween(parent, name + " Boom", new Vector3(localPos.x * 0.45f, 0.02f, 0f), localPos, 0.028f, trim);
            HardwareModels.Coin(arm, "Rotor Hub", Vector3.zero, 0.105f, 0.032f, trim);
            Kit.Torus(arm, "Rotor Halo", new Vector3(0f, 0f, 0.02f), 0.045f, 0.007f, glowMat, null, 24, 5);
            var disc = Kit.Node("Rotor Blur", arm, new Vector3(0f, 0f, 0.026f));
            for (int i = 0; i < 3; i++)
            {
                var b = Kit.Box(disc, "Prop", Vector3.zero, new Vector3(0.145f, 0.018f, 0.006f), Kit.Solid("drone_prop", new Color(0.20f, 0.28f, 0.37f), 0.65f, 0.58f), new Vector3(0f, 0f, i * 60f), false);
            }
            var spin = disc.gameObject.AddComponent<Spin>();
            spin.axis = Vector3.forward;
            spin.degreesPerSecond = 720f;
        }

        private void BuildExteriorHull(Transform root)
        {
            Material hull = Kit.Solid("studio_hull", new Color(0.055f, 0.075f, 0.11f), 0.78f, 0.48f);
            Material hullTrim = Kit.Solid("studio_hull_trim", new Color(0.14f, 0.19f, 0.26f), 0.75f, 0.55f);
            Material cyanE = Kit.Solid("studio_cyan_emit", new Color(0.06f, 0.16f, 0.19f), 0.3f, 0.65f, UITheme.Cyan, 2.15f);
            Material pinkE = Kit.Solid("studio_pink_emit", new Color(0.16f, 0.055f, 0.10f), 0.3f, 0.65f, UITheme.Pink, 2.0f);
            Kit.Cylinder(root, "Orbital Pod // Saucer Hull", new Vector3(0f, -0.69f, 0.15f), new Vector3(15.4f, 0.23f, 16.6f), hull);
            Kit.Cylinder(root, "Orbital Pod // Lower Keel", new Vector3(0f, -0.99f, 0.15f), new Vector3(10.8f, 0.19f, 12.0f), hullTrim);
            Kit.Torus(root, "Orbital Pod // Halo", new Vector3(0f, -0.705f, 0.15f), 7.56f, 0.045f, cyanE, new Vector3(90f, 0f, 0f), 120, 6);
            Kit.Torus(root, "Orbital Pod // Halo Pink", new Vector3(0f, -0.93f, 0.15f), 5.05f, 0.038f, pinkE, new Vector3(90f, 0f, 0f), 96, 6);
            for (int i = 0; i < 10; i++)
            {
                float a = (i * 36f + 8f) * Mathf.Deg2Rad;
                float x = Mathf.Cos(a) * 6.25f;
                float z = Mathf.Sin(a) * 6.75f + 0.15f;
                var fin = Kit.Node("Hull Stabilizer Fin " + i, root, new Vector3(x, -0.72f, z), new Vector3(0f, -Mathf.Atan2(z - 0.15f, x) * Mathf.Rad2Deg, 0f));
                Kit.Box(fin, "Radiator Fin", new Vector3(1.12f, 0f, 0f), new Vector3(2.1f, 0.075f, 0.16f), hullTrim, new Vector3(0f, 0f, i % 2 == 0 ? 4f : -4f));
                Kit.Box(fin, "Fin Navigation Light", new Vector3(2.16f, 0.005f, 0f), new Vector3(0.11f, 0.036f, 0.065f), i % 2 == 0 ? cyanE : pinkE, null, false);
            }
            // Thruster pods glimpsed through the side windows.
            for (int side = -1; side <= 1; side += 2)
            {
                var pod = Kit.Node("RCS Thruster Pod", root, new Vector3(side * 5.42f, 0.25f, 1.62f), new Vector3(0f, side * -35f, 0f));
                Kit.Cylinder(pod, "Pod Body", Vector3.zero, new Vector3(0.58f, 0.87f, 0.93f), hull, new Vector3(90f, 0f, 0f));
                Kit.Torus(pod, "Thruster Intake", new Vector3(0f, 0f, -0.825f), 0.28f, 0.028f, hullTrim, null, 32, 6);
                Kit.GlowQuad(pod, "Thruster Wash", new Vector3(0f, 0f, -0.86f), new Vector2(0.95f, 0.95f), side < 0 ? UITheme.Cyan : UITheme.Pink, 0.50f);
                Kit.Box(pod, "Pod Strut", new Vector3(-side * 0.48f, -0.08f, 0.08f), new Vector3(0.80f, 0.09f, 0.13f), hullTrim);
            }
        }

        public void SetPowered(bool on)
        {
            if (screens != null) screens.SetPowered(on);
            foreach (var m in GetComponentsInChildren<MonitorLinkedPanel>(true)) m.SetPowered(on);
            for (int i = 0; i < powerLinked.Count; i++)
            {
                if (powerLinked[i] != null) powerLinked[i].SetTarget(on ? 1f : 0f);
            }
        }

        [ContextMenu("Debug/Power On Monitors")]
        private void DebugPowerOn() { SetPowered(true); }
    }

}
