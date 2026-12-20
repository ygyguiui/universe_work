using System.Collections.Generic;
using UnityEngine;

namespace Starforge
{
    /// <summary>Larger floating night market in a fan layout, with seven bespoke parts boutiques and a kinetic ceiling sculpture.</summary>
    public class MarketWorld : MonoBehaviour
    {
        public const float OffsetZ = 60f;
        public Transform portalTransform;
        public PortalVortex portalVortex;
        public Transform spawnTransform;
        [SerializeField] private List<ShopKiosk> kiosks = new List<ShopKiosk>();

        public static MarketWorld Build(Transform parent, List<Interactable> interactables, List<PortalZone> zones)
        {
            var root = Kit.Node("MARKET // Neon Bazaar", parent, new Vector3(0f, 0f, OffsetZ));
            var world = root.gameObject.AddComponent<MarketWorld>();
            world.Construct(root, interactables, zones);
            return world;
        }

        private void Construct(Transform root, List<Interactable> interactables, List<PortalZone> zones)
        {
            const float W = 14.2f;
            const float D = 17.0f;
            const float H = 5.3f;

            Material floorMat = StudioWorld.Textured("Market Deck Floor", ProceduralTextures.Floor("market", new Color(0.075f, 0.105f, 0.17f), new Color(0.012f, 0.019f, 0.037f), new Color(0.11f, 0.38f, 0.66f), 4, 19), new Vector2(6.4f, 7.4f), new Color(0.93f, 0.98f, 1f), 0.58f, 0.82f);
            Material wallMat = StudioWorld.Textured("Market Wall Panels", ProceduralTextures.Wall("market", new Color(0.085f, 0.105f, 0.165f), new Color(0.016f, 0.023f, 0.043f), new Color(0.10f, 0.35f, 0.58f), 41), new Vector2(4.8f, 2.0f), new Color(0.92f, 0.96f, 1f), 0.52f, 0.54f);
            Material ceilMat = StudioWorld.Textured("Market Ceiling Panels", ProceduralTextures.Ceiling("market", new Color(0.05f, 0.066f, 0.112f), new Color(0.014f, 0.022f, 0.043f), new Color(0.12f, 0.38f, 0.64f)), new Vector2(5.0f, 4.0f), new Color(0.95f, 0.98f, 1f), 0.48f, 0.46f);
            Material frameMat = Kit.Solid("market_frame", new Color(0.068f, 0.088f, 0.13f), 0.84f, 0.64f);
            Material darkMat = Kit.Solid("market_dark", new Color(0.032f, 0.043f, 0.072f), 0.64f, 0.52f);
            Material trimMat = Kit.Solid("market_trim", new Color(0.20f, 0.26f, 0.37f), 0.9f, 0.77f);
            Material glassMat = Kit.Solid("market_glass", new Color(0.08f, 0.21f, 0.38f), 0.1f, 0.95f, UITheme.Violet, 0.025f, 0.055f);
            Material cyanEmit = Kit.Solid("market_cyan_emit", new Color(0.06f, 0.14f, 0.19f), 0.3f, 0.65f, UITheme.Cyan, 2.15f);
            Material pinkEmit = Kit.Solid("market_pink_emit", new Color(0.15f, 0.055f, 0.11f), 0.3f, 0.65f, UITheme.Pink, 2.15f);
            Material violetEmit = Kit.Solid("market_violet_emit", new Color(0.095f, 0.07f, 0.18f), 0.3f, 0.65f, UITheme.Violet, 1.95f);
            Material limeEmit = Kit.Solid("market_lime_emit", new Color(0.07f, 0.14f, 0.07f), 0.3f, 0.65f, UITheme.Lime, 1.8f);
            Material amberEmit = Kit.Solid("market_amber_emit", new Color(0.16f, 0.105f, 0.045f), 0.3f, 0.65f, UITheme.Amber, 1.95f);

            // Floor, perimeter and windows.
            Kit.SolidBox(root, "Market Deck Floor", new Vector3(0f, -0.08f, 0f), new Vector3(W + 0.25f, 0.16f, D + 0.3f), floorMat);
            // Rear wall and portal alignment.
            Kit.SolidBox(root, "Rear Bulkhead", new Vector3(0f, H * 0.5f, -8.67f), new Vector3(W + 0.25f, H, 0.18f), wallMat);
            // Side sills / headers / columns with space-facing glass panels.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 7.22f;
                Kit.Box(root, "Side Sill", new Vector3(x, 0.42f, 0f), new Vector3(0.22f, 0.84f, D + 0.30f), frameMat);
                Kit.Box(root, "Side Header", new Vector3(x, 4.97f, 0f), new Vector3(0.22f, 0.66f, D + 0.30f), frameMat);
                Kit.Box(root, "Side Window Glass", new Vector3(x + side * 0.025f, 2.79f, 0f), new Vector3(0.02f, 3.78f, D - 0.1f), glassMat, null, false);
                float[] columns = { -8.45f, -5.85f, -2.05f, 1.72f, 5.55f, 8.45f };
                for (int i = 0; i < columns.Length; i++)
                {
                    Kit.SolidBox(root, "Window Column " + i, new Vector3(x, 2.75f, columns[i]), new Vector3(0.26f, 3.90f, 0.22f), frameMat);
                    Kit.Box(root, "Column Neon " + i, new Vector3(x - side * 0.145f, 2.80f, columns[i]), new Vector3(0.028f, 2.28f, 0.052f), (i % 2 == 0) ? (side < 0 ? pinkEmit : cyanEmit) : violetEmit, null, false);
                }
                Kit.Box(root, "Side Sill Inlay", new Vector3(x, 0.848f, 0f), new Vector3(0.29f, 0.022f, D - 0.1f), trimMat);
                Kit.Box(root, "Side Floor Runner", new Vector3(side * 6.95f, 0.014f, 0f), new Vector3(0.032f, 0.016f, 15.8f), side < 0 ? pinkEmit : cyanEmit, null, false);
                // Tall structural corner light blades.
                Kit.Box(root, "Rear Corner Blade", new Vector3(side * 6.96f, 2.64f, -8.44f), new Vector3(0.058f, 4.05f, 0.058f), side < 0 ? pinkEmit : cyanEmit, null, false);
                Kit.Box(root, "Front Corner Blade", new Vector3(side * 6.96f, 2.64f, 8.38f), new Vector3(0.058f, 4.05f, 0.058f), side < 0 ? violetEmit : pinkEmit, null, false);
            }
            // Front viewing wall: floor-to-ceiling panoramic glass.
            Kit.Box(root, "Front Sill", new Vector3(0f, 0.41f, 8.57f), new Vector3(W + 0.20f, 0.82f, 0.22f), frameMat);
            Kit.Box(root, "Front Header", new Vector3(0f, 4.94f, 8.57f), new Vector3(W + 0.20f, 0.72f, 0.22f), frameMat);
            Kit.Box(root, "Front Window Glass", new Vector3(0f, 2.85f, 8.55f), new Vector3(W - 0.15f, 3.78f, 0.02f), glassMat, null, false);
            Kit.BoxColliderOnly(root, "Front Window Barrier", new Vector3(0f, 2.5f, 8.67f), new Vector3(W + 0.2f, H, 0.18f));
            Kit.BoxColliderOnly(root, "Left Window Barrier", new Vector3(-7.28f, 2.5f, 0f), new Vector3(0.20f, H, D + 0.25f));
            Kit.BoxColliderOnly(root, "Right Window Barrier", new Vector3(7.28f, 2.5f, 0f), new Vector3(0.20f, H, D + 0.25f));
            for (int i = 0; i < 3; i++)
            {
                float x = -4.82f + i * 4.82f;
                Kit.Box(root, "Front Window Mullion " + i, new Vector3(x, 2.85f, 8.49f), new Vector3(0.085f, 3.78f, 0.10f), frameMat);
                Kit.Box(root, "Front Mullion Light " + i, new Vector3(x, 2.85f, 8.43f), new Vector3(0.022f, 2.15f, 0.022f), i == 1 ? pinkEmit : violetEmit, null, false);
            }
            Kit.Box(root, "Front Sill LED", new Vector3(0f, 0.854f, 8.42f), new Vector3(13.35f, 0.022f, 0.022f), pinkEmit, null, false);

            // Roof with a central open skylight, cross beams and suspended light blades.
            float ceilY = H + 0.10f;
            Kit.Box(root, "Ceiling Left Slab", new Vector3(-4.88f, ceilY, 0f), new Vector3(5.00f, 0.18f, D + 0.3f), ceilMat);
            Kit.Box(root, "Ceiling Right Slab", new Vector3(4.88f, ceilY, 0f), new Vector3(5.00f, 0.18f, D + 0.3f), ceilMat);
            Kit.Box(root, "Ceiling Rear Slab", new Vector3(0f, ceilY, -5.35f), new Vector3(4.86f, 0.18f, 6.65f), ceilMat);
            Kit.Box(root, "Ceiling Front Slab", new Vector3(0f, ceilY, 7.44f), new Vector3(4.86f, 0.18f, 2.48f), ceilMat);
            Kit.Box(root, "Skylight Glass", new Vector3(0f, ceilY + 0.06f, 2.03f), new Vector3(4.78f, 0.025f, 8.07f), glassMat, null, false);
            Kit.Box(root, "Skylight Frame L", new Vector3(-2.42f, ceilY - 0.06f, 2.03f), new Vector3(0.10f, 0.14f, 8.22f), frameMat);
            Kit.Box(root, "Skylight Frame R", new Vector3(2.42f, ceilY - 0.06f, 2.03f), new Vector3(0.10f, 0.14f, 8.22f), frameMat);
            Kit.Box(root, "Skylight Frame Rear", new Vector3(0f, ceilY - 0.06f, -2.03f), new Vector3(4.9f, 0.14f, 0.10f), frameMat);
            Kit.Box(root, "Skylight Frame Front", new Vector3(0f, ceilY - 0.06f, 6.06f), new Vector3(4.9f, 0.14f, 0.10f), frameMat);
            foreach (float z in new[] { 0.14f, 2.10f, 4.08f })
                Kit.Box(root, "Skylight Cross Rib", new Vector3(0f, ceilY - 0.07f, z), new Vector3(4.85f, 0.085f, 0.055f), trimMat);
            Kit.Box(root, "Skylight Edge Cyan", new Vector3(-2.36f, ceilY - 0.145f, 2.03f), new Vector3(0.024f, 0.022f, 7.75f), cyanEmit, null, false);
            Kit.Box(root, "Skylight Edge Pink", new Vector3(2.36f, ceilY - 0.145f, 2.03f), new Vector3(0.024f, 0.022f, 7.75f), pinkEmit, null, false);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    float z = -6.4f + i * 3.9f;
                    Kit.Box(root, "Outer Ceiling Light Housing", new Vector3(side * 4.88f, ceilY - 0.12f, z), new Vector3(1.48f, 0.08f, 0.49f), darkMat);
                    Kit.Box(root, "Outer Ceiling Light Blade", new Vector3(side * 4.88f, ceilY - 0.17f, z), new Vector3(1.26f, 0.025f, 0.085f), (i % 2 == 0) ? violetEmit : cyanEmit, null, false);
                }
            }
            for (int i = 0; i < 5; i++)
            {
                float z = -6.1f + i * 3.0f;
                Kit.Box(root, "Roof Cross Truss " + i, new Vector3(0f, ceilY - 0.22f, z), new Vector3(W + 0.1f, 0.16f, 0.15f), frameMat);
                Kit.Box(root, "Roof Truss Inlay " + i, new Vector3(0f, ceilY - 0.31f, z), new Vector3(W - 3.8f, 0.022f, 0.042f), trimMat);
            }

            // Rear wall vertical light slots and geometric trim around the portal.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = side * (2.55f + i * 0.52f);
                    float h = 1.80f + (i % 2) * 0.55f;
                    Kit.Box(root, "Rear Light Slot Housing", new Vector3(x, 1.15f + h * 0.5f, -8.553f), new Vector3(0.15f, h + 0.14f, 0.025f), darkMat);
                    Kit.Box(root, "Rear Light Slot", new Vector3(x, 1.15f + h * 0.5f, -8.532f), new Vector3(0.055f, h, 0.026f), (i % 2 == 0) ? violetEmit : cyanEmit, null, false);
                }
                Kit.Box(root, "Rear Pipe High", new Vector3(side * 4.85f, 4.23f, -8.52f), new Vector3(3.80f, 0.075f, 0.095f), trimMat);
                Kit.Box(root, "Rear Pipe Mid", new Vector3(side * 4.85f, 3.85f, -8.49f), new Vector3(2.58f, 0.05f, 0.08f), trimMat);
                Kit.Box(root, "Rear Wall Accent Lower", new Vector3(side * 4.90f, 0.27f, -8.532f), new Vector3(3.85f, 0.025f, 0.028f), side < 0 ? cyanEmit : pinkEmit, null, false);
            }

            // Market deck emblem and guide lanes.
            Vector3 emblem = new Vector3(0f, 0.022f, 0.85f);
            Kit.GlowQuad(root, "Market Emblem Halo", emblem, new Vector2(7.0f, 7.0f), UITheme.Violet, 0.19f, new Vector3(90f, 0f, 0f));
            Kit.Torus(root, "Market Emblem Outer", emblem, 2.74f, 0.025f, Kit.Solid("market_floor_ring_a", new Color(0.05f, 0.12f, 0.2f), 0.4f, 0.65f, UITheme.Cyan, 1.35f), new Vector3(90f, 0f, 0f), 100, 6);
            Kit.Torus(root, "Market Emblem Mid", emblem, 2.32f, 0.018f, Kit.Solid("market_floor_ring_b", new Color(0.12f, 0.07f, 0.19f), 0.4f, 0.65f, UITheme.Pink, 1.4f), new Vector3(90f, 0f, 0f), 90, 6);
            Kit.Torus(root, "Market Emblem Inner", emblem, 1.88f, 0.027f, Kit.Solid("market_floor_ring_c", new Color(0.06f, 0.12f, 0.18f), 0.4f, 0.65f, UITheme.Violet, 1.45f), new Vector3(90f, 0f, 0f), 84, 6);
            for (int i = 0; i < 24; i++)
            {
                var tick = Kit.Node("Emblem Tick " + i, root, emblem, new Vector3(0f, i * 15f, 0f));
                float len = i % 2 == 0 ? 0.24f : 0.12f;
                Kit.Box(tick, "Tick", new Vector3(2.52f + len * 0.5f, 0.007f, 0f), new Vector3(len, 0.012f, i % 2 == 0 ? 0.042f : 0.026f), i % 2 == 0 ? cyanEmit : violetEmit, null, false);
            }
            // Approach chevrons from portal towards the centre.
            for (int i = 0; i < 6; i++)
            {
                float z = -5.1f + i * 0.46f;
                float w = 0.38f - i * 0.035f;
                Kit.Box(root, "Approach Light L " + i, new Vector3(-0.24f - w * 0.35f, 0.018f, z), new Vector3(w, 0.012f, 0.042f), (i % 2 == 0) ? pinkEmit : cyanEmit, new Vector3(0f, -26f, 0f), false);
                Kit.Box(root, "Approach Light R " + i, new Vector3(0.24f + w * 0.35f, 0.018f, z), new Vector3(w, 0.012f, 0.042f), (i % 2 == 0) ? pinkEmit : cyanEmit, new Vector3(0f, 26f, 0f), false);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 8; i++)
                {
                    float z = -6.3f + i * 0.63f;
                    Kit.Box(root, "Deck Center Lane", new Vector3(side * 0.88f, 0.016f, z), new Vector3(0.028f, 0.012f, 0.33f), trimMat, null, false);
                }
            }

            // Space is visible on every side through the shell; add a larger exterior hull and local nebulae.
            SpaceEnvironment.BuildMarketNebula(root);
            BuildMarketExterior(root, frameMat, cyanEmit, pinkEmit, violetEmit);

            // Floating ceiling centrepiece: a gyroscopic orbital core.
            BuildOrbitalCore(root, new Vector3(0f, 4.17f, 2.35f), cyanEmit, pinkEmit, violetEmit, trimMat, darkMat, 0.82f);

            // Overhead market wordmark near the entrance; large, readable, and not covering any shop.
            var banner = Kit.Node("Hologram // NEON BAZAAR", root, new Vector3(0f, 3.74f, -1.66f), new Vector3(0f, 180f, 0f));
            Kit.GlowQuad(banner, "Title Aura Pink", new Vector3(-0.72f, 0.015f, -0.045f), new Vector2(3.1f, 1.35f), UITheme.Pink, 0.16f);
            Kit.GlowQuad(banner, "Title Aura Cyan", new Vector3(0.95f, 0.015f, -0.044f), new Vector2(3.3f, 1.35f), UITheme.Cyan, 0.16f);
            Kit.WorldText(banner, "Bazaar Title", "NEON BAZAAR", new Vector3(0f, 0.055f, 0f), 0.33f, new Color(0.90f, 0.98f, 1f), TextAnchor.MiddleCenter, true, false, true);
            Kit.WorldText(banner, "Bazaar Subtitle", "霓 虹 集 市   //   ORBITAL FREE PORT", new Vector3(0f, -0.17f, 0f), 0.064f, new Color(1f, 0.52f, 0.78f), TextAnchor.MiddleCenter, true, true, false);
            Kit.Box(banner, "Bazaar Rule L", new Vector3(-1.58f, -0.06f, -0.008f), new Vector3(0.62f, 0.012f, 0.01f), pinkEmit, null, false);
            Kit.Box(banner, "Bazaar Rule R", new Vector3(1.58f, -0.06f, -0.008f), new Vector3(0.62f, 0.012f, 0.01f), cyanEmit, null, false);
            Kit.Box(banner, "Bazaar Top L", new Vector3(-1.36f, 0.243f, -0.008f), new Vector3(0.64f, 0.011f, 0.01f), cyanEmit, null, false);
            Kit.Box(banner, "Bazaar Top R", new Vector3(1.36f, 0.243f, -0.008f), new Vector3(0.64f, 0.011f, 0.01f), pinkEmit, null, false);
            var bannerBob = banner.gameObject.AddComponent<Bob>();
            bannerBob.amplitude = new Vector3(0f, 0.02f, 0f);
            bannerBob.speed = 0.58f;

            // Seven boutiques, arranged left to right as a friendly crescent around the central deck.
            AddShop(root, PartCategory.GPU, new Vector3(-4.72f, 0f, 2.72f), new Vector3(0f, 0f, -1.1f), interactables);
            AddShop(root, PartCategory.CPU, new Vector3(-2.60f, 0f, 4.66f), new Vector3(0f, 0f, -0.85f), interactables);
            AddShop(root, PartCategory.RAM, new Vector3(0f, 0f, 6.10f), new Vector3(0f, 0f, -0.5f), interactables);
            AddShop(root, PartCategory.Storage, new Vector3(2.58f, 0f, 4.74f), new Vector3(0f, 0f, -0.85f), interactables);
            AddShop(root, PartCategory.Motherboard, new Vector3(4.74f, 0f, 2.84f), new Vector3(0f, 0f, -1.15f), interactables);
            // Cooling and power boutiques flank the entrance walkway, both angled back towards the deck.
            AddShop(root, PartCategory.Cooler, new Vector3(-5.35f, 0f, -1.05f), new Vector3(0f, 0f, 1.0f), interactables);
            AddShop(root, PartCategory.PSU, new Vector3(5.35f, 0f, -1.05f), new Vector3(0f, 0f, 1.0f), interactables);

            // A pair of alien planters and supply crates frame the walkway without cluttering shop fronts.
            BuildPlanter(root, new Vector3(-6.05f, 0f, -3.55f), cyanEmit, violetEmit, darkMat, trimMat);
            BuildPlanter(root, new Vector3(6.02f, 0f, -3.42f), pinkEmit, limeEmit, darkMat, trimMat);
            BuildCrates(root, new Vector3(-6.15f, 0f, 6.85f), 15f, trimMat, darkMat, pinkEmit);
            BuildCrates(root, new Vector3(6.15f, 0f, 6.92f), -11f, trimMat, darkMat, cyanEmit);
            BuildHoverBot(root, new Vector3(-4.95f, 3.45f, 0.2f), cyanEmit, pinkEmit, trimMat, 0f);
            BuildHoverBot(root, new Vector3(4.85f, 3.65f, -1.1f), pinkEmit, amberEmit, trimMat, 2.2f);

            // Portal.
            portalTransform = PortalBuilder.Build(root, new Vector3(0f, 1.67f, -8.43f), darkMat, trimMat, new Color(1f, 0.22f, 0.68f), new Color(0.16f, 0.86f, 1f),
                "QUANTUM GATE", "RETURN LINK  //  GATE 07  ·  ORBITAL WORKSHOP", "星隙工坊");
            portalVortex = portalTransform.GetComponent<PortalVortex>();
            zones.Add(new PortalZone { targetRoom = "studio", center = root.TransformPoint(new Vector3(0f, 1.6f, -8.20f)), radius = 1.0f });
            // Return link is both a walk-in zone and a normal focusable portal (E / left click) like the studio gate.
            var returnGateIt = Kit.Node("Return Gate // Focus", root, new Vector3(0f, 1.64f, -8.18f)).gameObject.AddComponent<Interactable>();
            returnGateIt.kind = InteractionKind.Portal;
            returnGateIt.title = "量子传送门  //  QUANTUM GATE";
            returnGateIt.actionHint = "穿过返回门 · 回星隙工坊亲手装机";
            returnGateIt.accent = new Color(1f, 0.22f, 0.68f);
            returnGateIt.range = 6.2f;
            returnGateIt.focusAngle = 16f;
            interactables.Add(returnGateIt);
            spawnTransform = Kit.Node("Market Arrival Marker", root, new Vector3(0f, 0f, -5.8f));

            // Lighting: a readable cool base with coloured boutique spill and entrance path lights.
            Kit.PointLight(root, "Market // Main Softbox", new Vector3(0f, 4.34f, -1.4f), new Color(0.65f, 0.78f, 1f), 2.15f, 14.5f);
            Kit.PointLight(root, "Market // Centre Violet Bounce", new Vector3(0f, 3.45f, 3.2f), new Color(0.70f, 0.48f, 1f), 1.25f, 11.5f);
            Kit.PointLight(root, "Market // Entrance Cyan Wash", new Vector3(0f, 3.25f, -6.0f), new Color(0.32f, 0.76f, 1f), 1.1f, 8.5f);
            Kit.PointLight(root, "Market // Skylight Bounce", new Vector3(0f, 5.03f, 2.2f), new Color(0.44f, 0.60f, 1f), 0.85f, 8.0f);
            Kit.PointLight(root, "Market // PC Corner Warm Fill", new Vector3(2.4f, 2.8f, 6.2f), new Color(1f, 0.68f, 0.58f), 0.75f, 7.0f);
        }

        private void AddShop(Transform root, PartCategory category, Vector3 pos, Vector3 targetHint, List<Interactable> interactables)
        {
            Vector3 target = targetHint;
            Quaternion rot = Quaternion.LookRotation(new Vector3(target.x - pos.x, 0f, target.z - pos.z), Vector3.up);
            var kiosk = Kit.Node("BOUTIQUE // " + Catalog.CategoryShort(category), root, pos, rot);
            Color accent = Catalog.CategoryColor(category);
            Material body = Kit.Solid("kiosk_body", new Color(0.045f, 0.060f, 0.094f), 0.70f, 0.58f);
            Material bodyLight = Kit.Solid("kiosk_body_light", new Color(0.075f, 0.095f, 0.14f), 0.74f, 0.60f);
            Material metal = Kit.Solid("kiosk_metal", new Color(0.19f, 0.24f, 0.32f), 0.88f, 0.76f);
            Material rubber = Kit.Solid("kiosk_rubber", new Color(0.02f, 0.028f, 0.045f), 0.25f, 0.36f);
            Material accentMat = Kit.Solid("kiosk_emit_" + category, new Color(accent.r * 0.17f, accent.g * 0.17f, accent.b * 0.17f), 0.32f, 0.68f, accent, 2.65f);
            Material accentSoft = Kit.Solid("kiosk_emit_soft_" + category, new Color(accent.r * 0.12f, accent.g * 0.12f, accent.b * 0.12f), 0.32f, 0.66f, accent, 1.08f);
            Material accentDark = Kit.Solid("kiosk_plate_" + category, Color.Lerp(accent, new Color(0.02f, 0.035f, 0.06f), 0.75f), 0.45f, 0.50f);
            Material signDark = Kit.Solid("market_dark", new Color(0.032f, 0.043f, 0.072f), 0.64f, 0.52f);

            // Stepped floor platform and under-glow.
            var platform = Kit.SolidBox(kiosk, "Boutique Platform", new Vector3(0f, 0.085f, 0.02f), new Vector3(2.92f, 0.17f, 1.68f), body);
            Kit.Box(kiosk, "Platform Top Trim", new Vector3(0f, 0.174f, 0.02f), new Vector3(2.72f, 0.014f, 1.48f), metal);
            Kit.Box(kiosk, "Platform Glow", new Vector3(0f, 0.184f, 0.82f), new Vector3(2.39f, 0.012f, 0.035f), accentMat, null, false);
            Kit.Torus(kiosk, "Boutique Entry Ring", new Vector3(0f, 0.015f, 1.62f), 0.69f, 0.022f, accentSoft, new Vector3(90f, 0f, 0f), 52, 6);
            Kit.Arc(kiosk, "Boutique Entry Ring Accent", new Vector3(0f, 0.018f, 1.62f), 0.89f, 0.016f, 28f, 152f, accentMat, new Vector3(90f, 0f, 0f), 28, 5);
            // Soft floor halo for the shop's colour.
            Kit.GlowQuad(kiosk, "Boutique Floor Halo", new Vector3(0f, 0.014f, 1.28f), new Vector2(2.6f, 1.6f), accent, 0.13f, new Vector3(90f, 0f, 0f));

            // Counter body, wrap-around knee wall and metallic front armor.
            var counter = Kit.SolidBox(kiosk, "Counter Body", new Vector3(0f, 0.62f, 0.48f), new Vector3(2.60f, 0.91f, 0.47f), body);
            Kit.Box(kiosk, "Counter Front Plate", new Vector3(0f, 0.60f, 0.72f), new Vector3(2.44f, 0.76f, 0.045f), bodyLight);
            Kit.Box(kiosk, "Counter Upper Metal Strip", new Vector3(0f, 0.995f, 0.748f), new Vector3(2.48f, 0.034f, 0.025f), metal);
            Kit.Box(kiosk, "Counter Lower LED", new Vector3(0f, 0.248f, 0.752f), new Vector3(2.30f, 0.024f, 0.022f), accentMat, null, false);
            // Angular panel cuts across the front.
            for (int side = -1; side <= 1; side += 2)
            {
                Kit.Box(kiosk, "Counter Wing " + side, new Vector3(side * 1.09f, 0.55f, 0.745f), new Vector3(0.066f, 0.59f, 0.026f), metal, new Vector3(0f, 0f, side * -15f), false);
                Kit.Box(kiosk, "Counter Edge Light " + side, new Vector3(side * 1.185f, 0.67f, 0.753f), new Vector3(0.022f, 0.39f, 0.022f), accentMat, new Vector3(0f, 0f, side * -13f), false);
            }
            Kit.WorldText(kiosk, "Counter Watermark", Catalog.CategoryGlyph(category), new Vector3(-0.70f, 0.655f, 0.746f), 0.31f, Color.Lerp(accent, new Color(0.10f, 0.15f, 0.22f), 0.32f), TextAnchor.MiddleCenter, true, false, true);
            Kit.WorldText(kiosk, "Counter Caption", "SELECT  •  UPGRADE  •  BUILD", new Vector3(0.35f, 0.54f, 0.746f), 0.040f, new Color(0.62f, 0.74f, 0.86f), TextAnchor.MiddleCenter, true, true, false);
            for (int i = 0; i < 3; i++)
                Kit.Box(kiosk, "Counter Status Pip " + i, new Vector3(0.70f + i * 0.09f, 0.85f, 0.751f), new Vector3(0.048f, 0.032f, 0.018f), accentMat, new Vector3(0f, 0f, 45f), false);

            // Counter top, chamfered lip, side cheeks and control pad.
            Kit.Box(kiosk, "Counter Top", new Vector3(0f, 1.123f, 0.23f), new Vector3(2.82f, 0.105f, 1.22f), bodyLight);
            Kit.Box(kiosk, "Counter Top Edge", new Vector3(0f, 1.123f, 0.849f), new Vector3(2.84f, 0.113f, 0.035f), metal);
            Kit.Box(kiosk, "Counter Top Inlay", new Vector3(0f, 1.180f, 0.22f), new Vector3(2.58f, 0.01f, 0.93f), body);
            Kit.Box(kiosk, "Counter Front LED", new Vector3(0f, 1.123f, 0.873f), new Vector3(2.26f, 0.026f, 0.012f), accentMat, null, false);
            // Emitter on the counter gives the floating product a plausible holographic source.
            Kit.Cylinder(kiosk, "Holo Emitter Base", new Vector3(0f, 1.195f, 0.14f), new Vector3(0.51f, 0.016f, 0.51f), Kit.Solid("kiosk_emitter_base_" + category, new Color(0.04f, 0.055f, 0.085f), 0.78f, 0.64f));
            Kit.Torus(kiosk, "Holo Emitter Ring Outer", new Vector3(0f, 1.216f, 0.14f), 0.245f, 0.016f, accentMat, new Vector3(90f, 0f, 0f), 40, 6);
            Kit.Torus(kiosk, "Holo Emitter Ring Inner", new Vector3(0f, 1.219f, 0.14f), 0.155f, 0.009f, accentMat, new Vector3(90f, 0f, 0f), 32, 5);
            Kit.Cylinder(kiosk, "Holo Emitter Lens", new Vector3(0f, 1.215f, 0.14f), new Vector3(0.36f, 0.004f, 0.36f), accentSoft);
            Kit.GlowQuad(kiosk, "Holo Projection Haze", new Vector3(0f, 1.68f, 0.20f), new Vector2(1.38f, 1.32f), accent, 0.145f);
            // Right-hand touch terminal and left-hand service accessories.
            var pad = Kit.Node("Order Terminal", kiosk, new Vector3(0.93f, 1.22f, 0.62f), new Vector3(-18f, -13f, 0f));
            Kit.Box(pad, "Terminal Housing", Vector3.zero, new Vector3(0.38f, 0.035f, 0.29f), body);
            Kit.Box(pad, "Terminal Glass", new Vector3(0f, 0.021f, 0f), new Vector3(0.31f, 0.011f, 0.212f), accentSoft);
            Kit.Box(pad, "Terminal Scan", new Vector3(0f, 0.028f, 0f), new Vector3(0.23f, 0.004f, 0.03f), accentMat, null, false);
            Kit.Cylinder(kiosk, "Sensor Puck Left", new Vector3(-0.93f, 1.215f, 0.60f), new Vector3(0.13f, 0.033f, 0.13f), metal);
            Kit.Torus(kiosk, "Sensor Puck Glow", new Vector3(-0.93f, 1.234f, 0.60f), 0.043f, 0.008f, accentMat, new Vector3(90f, 0f, 0f), 24, 5);

            // Tall aft display frame with two armored uprights and an overhead sign canopy.
            for (int side = -1; side <= 1; side += 2)
            {
                Kit.Box(kiosk, "Display Frame Column " + side, new Vector3(side * 1.28f, 2.02f, -0.035f), new Vector3(0.165f, 1.90f, 0.310f), body);
                Kit.Box(kiosk, "Display Frame Trim " + side, new Vector3(side * 1.28f, 2.04f, 0.123f), new Vector3(0.032f, 1.68f, 0.045f), metal);
                Kit.Box(kiosk, "Display Frame LED " + side, new Vector3(side * 1.270f, 1.99f, 0.149f), new Vector3(0.018f, 1.10f, 0.023f), accentMat, null, false);
                Kit.Box(kiosk, "Display Frame Foot " + side, new Vector3(side * 1.28f, 1.21f, -0.02f), new Vector3(0.24f, 0.15f, 0.38f), metal);
            }
            Kit.Box(kiosk, "Display Backdrop", new Vector3(0f, 2.04f, -0.185f), new Vector3(2.42f, 1.72f, 0.075f), Kit.Solid("kiosk_backdrop_" + category, new Color(0.035f, 0.050f, 0.083f), 0.52f, 0.50f));
            // Vertical glowing bars on the display backdrop.
            for (int i = 0; i < 7; i++)
            {
                float x = -0.96f + i * 0.32f;
                float h = i % 2 == 0 ? 1.22f : 0.82f;
                Kit.Box(kiosk, "Backdrop Glyph Bar " + i, new Vector3(x, 2.03f, -0.141f), new Vector3(0.026f, h, 0.016f), i == 3 ? accentMat : accentSoft, null, false);
            }
            Kit.WorldText(kiosk, "Backdrop Ghost Label", Catalog.CategoryEnglish(category), new Vector3(0f, 2.75f, -0.132f), 0.10f, Color.Lerp(accent, new Color(0.25f, 0.35f, 0.48f), 0.42f), TextAnchor.MiddleCenter, true, true, false);
            // Overhead canopy.
            Kit.Box(kiosk, "Sign Canopy", new Vector3(0f, 3.37f, 0.005f), new Vector3(2.85f, 0.16f, 0.55f), body);
            Kit.Box(kiosk, "Sign Canopy Lower Lip", new Vector3(0f, 3.27f, 0.25f), new Vector3(2.76f, 0.035f, 0.06f), metal);
            for (int side = -1; side <= 1; side += 2)
                Kit.Box(kiosk, "Canopy Under Light " + side, new Vector3(side * 0.72f, 3.278f, 0.16f), new Vector3(0.63f, 0.018f, 0.085f), accentMat, null, false);

            // Signboard: a dark glass slab with a bright perimeter and crisp category typography.
            var sign = Kit.Node("Boutique Sign", kiosk, new Vector3(0f, 3.01f, 0.09f));
            Kit.GlowQuad(sign, "Sign Aura", new Vector3(0f, 0f, -0.06f), new Vector2(2.95f, 1.12f), accent, 0.20f);
            Kit.Box(sign, "Sign Casing", Vector3.zero, new Vector3(2.65f, 0.68f, 0.085f), signDark);
            Kit.Box(sign, "Sign Face", new Vector3(0f, 0f, 0.051f), new Vector3(2.55f, 0.58f, 0.02f), accentDark);
            Kit.Box(sign, "Sign Top Rule", new Vector3(0f, 0.297f, 0.07f), new Vector3(2.48f, 0.024f, 0.025f), accentMat, null, false);
            Kit.Box(sign, "Sign Bottom Rule", new Vector3(0f, -0.297f, 0.07f), new Vector3(2.48f, 0.022f, 0.025f), accentMat, null, false);
            Kit.Box(sign, "Sign Left Bracket", new Vector3(-1.22f, 0f, 0.071f), new Vector3(0.025f, 0.492f, 0.025f), accentMat, null, false);
            Kit.Box(sign, "Sign Right Bracket", new Vector3(1.22f, 0f, 0.071f), new Vector3(0.025f, 0.492f, 0.025f), accentMat, null, false);
            Kit.Box(sign, "Sign Corner Light L", new Vector3(-1.22f, 0.34f, 0.075f), new Vector3(0.22f, 0.024f, 0.025f), accentMat, null, false);
            Kit.Box(sign, "Sign Corner Light R", new Vector3(1.22f, 0.34f, 0.075f), new Vector3(0.22f, 0.024f, 0.025f), accentMat, null, false);
            Kit.WorldText(sign, "Boutique Title", Catalog.CategoryGlyph(category) + "  //  " + Catalog.CategoryName(category) + "商店", new Vector3(0f, 0.058f, 0.075f), 0.178f, Color.Lerp(accent, Color.white, 0.45f), TextAnchor.MiddleCenter, true, false, false);
            Kit.WorldText(sign, "Boutique Subtitle", "NEON BAZAAR  ·  " + Catalog.CategoryEnglish(category) + "  ·  3 MODELS", new Vector3(0f, -0.158f, 0.075f), 0.047f, new Color(0.76f, 0.87f, 0.95f), TextAnchor.MiddleCenter, true, true, false);
            // Tiny corner model-count pips.
            for (int i = 0; i < 3; i++)
                Kit.Box(sign, "Sign Model Pip " + i, new Vector3(1.00f + i * 0.065f, 0.21f, 0.074f), new Vector3(0.032f, 0.032f, 0.02f), accentMat, new Vector3(0f, 0f, 45f), false);

            // Floating hero product displays the top tier for each category to advertise the range.
            Vector3 modelEuler;
            float modelScale;
            switch (category)
            {
                case PartCategory.CPU: modelEuler = new Vector3(22f, -24f, -4f); modelScale = 0.63f; break;
                case PartCategory.GPU: modelEuler = new Vector3(-10f, -17f, -3f); modelScale = 0.59f; break;
                case PartCategory.RAM: modelEuler = new Vector3(7f, -20f, -3f); modelScale = 0.66f; break;
                case PartCategory.Storage: modelEuler = new Vector3(11f, -18f, -5f); modelScale = 0.65f; break;
                case PartCategory.Cooler: modelEuler = new Vector3(16f, -22f, -4f); modelScale = 0.63f; break;
                case PartCategory.PSU: modelEuler = new Vector3(12f, -20f, -3f); modelScale = 0.56f; break;
                default: modelEuler = new Vector3(7f, -19f, -2f); modelScale = 0.67f; break;
            }
            var holo = HardwareModels.BuildShowcase(category, kiosk, new Vector3(0f, 2.055f, 0.04f), modelScale, modelEuler, 2);
            var holoBob = holo.AddComponent<Bob>();
            holoBob.amplitude = new Vector3(0.012f, 0.055f, 0.01f);
            holoBob.speed = 0.95f;
            holoBob.rotateAmplitude = new Vector3(2.2f, 5.5f, 1.3f);
            holoBob.phase = (int)category * 1.37f;

            // Selection tag above the front lip. Inactive until the player chooses a part from this shop.
            var tagRoot = Kit.Node("Selected Configuration Tag", kiosk, new Vector3(0f, 1.307f, 0.785f));
            Kit.GlowQuad(tagRoot, "Tag Backplate Glow", new Vector3(0f, 0f, -0.04f), new Vector2(2.7f, 0.55f), accent, 0.38f);
            Kit.Box(tagRoot, "Tag Badge Surface", new Vector3(0f, 0f, -0.014f), new Vector3(2.12f, 0.265f, 0.024f), signDark);
            Kit.Box(tagRoot, "Tag Badge Top Line", new Vector3(0f, 0.121f, 0.002f), new Vector3(2.02f, 0.017f, 0.014f), accentMat, null, false);
            Kit.Box(tagRoot, "Tag Badge Bottom Line", new Vector3(0f, -0.121f, 0.002f), new Vector3(2.02f, 0.017f, 0.014f), accentMat, null, false);
            var tag = Kit.WorldText(tagRoot, "Selected Part", "✓ 已选用  //  GPU", new Vector3(0f, 0f, 0.006f), 0.108f, new Color(0.93f, 1f, 0.96f), TextAnchor.MiddleCenter, true, false, false);
            tagRoot.gameObject.SetActive(false);

            var light = Kit.PointLight(kiosk, "Boutique Accent Bounce", new Vector3(0f, 2.55f, 1.47f), Color.Lerp(accent, Color.white, 0.12f), 1.15f, 5.4f);
            var shop = kiosk.gameObject.AddComponent<ShopKiosk>();
            shop.category = category;
            shop.selectedTag = tag;
            shop.selectedBadge = tagRoot.gameObject;
            shop.accentLight = light;
            shop.baseLight = 1.15f;
            kiosks.Add(shop);

            var it = kiosk.gameObject.AddComponent<Interactable>();
            it.kind = InteractionKind.Shop;
            it.category = category;
            it.title = Catalog.CategoryName(category) + "配件商店";
            it.actionHint = "进入商店 · 选购" + Catalog.CategoryName(category);
            it.accent = accent;
            it.range = 4.35f;
            it.focusAngle = 14.5f;
            it.focusOffset = new Vector3(0f, 1.72f, 0.48f);
            interactables.Add(it);
        }

        public void RefreshSelection()
        {
            foreach (var kiosk in kiosks)
            {
                PartSpec spec = GameState.GetSelected(kiosk.category);
                kiosk.SetSelected(spec);
            }
        }

        private void Update()
        {
            for (int i = 0; i < kiosks.Count; i++)
            {
                var k = kiosks[i];
                if (k == null || k.accentLight == null) continue;
                float wave = 0.82f + 0.18f * Mathf.Sin(Time.time * 1.7f + i * 1.6f);
                k.accentLight.intensity = k.baseLight * wave;
            }
        }

        private void BuildOrbitalCore(Transform root, Vector3 pos, Material cyanEmit, Material pinkEmit, Material violetEmit, Material trim, Material dark, float scale = 1f)
        {
            var core = Kit.Node("Kinetic Sculpture // Orbis", root, pos);
            core.localScale = Vector3.one * scale;
            Kit.Sphere(core, "Orb Core", Vector3.zero, new Vector3(0.32f, 0.32f, 0.32f), Kit.Solid("market_core_glow", new Color(0.12f, 0.18f, 0.25f), 0.4f, 0.8f, new Color(0.62f, 0.9f, 1f), 2.2f));
            Kit.Torus(core, "Orb Shell Ring", Vector3.zero, 0.27f, 0.018f, trim, new Vector3(28f, 16f, 0f), 40, 6);
            var ringA = Kit.Node("Orbit A", core, Vector3.zero, new Vector3(76f, 0f, 12f));
            Kit.Torus(ringA, "Orbit Ring Cyan", Vector3.zero, 0.86f, 0.024f, cyanEmit, null, 72, 6);
            Kit.Arc(ringA, "Orbit Accent A", Vector3.zero, 0.99f, 0.016f, 15f, 115f, pinkEmit, null, 32, 5);
            Kit.Sphere(ringA, "Satellite A", new Vector3(0.86f, 0f, 0f), Vector3.one * 0.105f, pinkEmit);
            var spinA = ringA.gameObject.AddComponent<Spin>();
            spinA.axis = Vector3.forward;
            spinA.degreesPerSecond = 22f;
            var ringB = Kit.Node("Orbit B", core, Vector3.zero, new Vector3(-66f, 26f, -16f));
            Kit.Torus(ringB, "Orbit Ring Violet", Vector3.zero, 1.04f, 0.025f, violetEmit, null, 80, 6);
            Kit.Arc(ringB, "Orbit Accent B", Vector3.zero, 0.76f, 0.014f, 85f, 210f, cyanEmit, null, 32, 5);
            Kit.Sphere(ringB, "Satellite B", new Vector3(0f, 1.04f, 0f), Vector3.one * 0.09f, cyanEmit);
            var spinB = ringB.gameObject.AddComponent<Spin>();
            spinB.axis = Vector3.forward;
            spinB.degreesPerSecond = -17f;
            var ringC = Kit.Node("Orbit C", core, Vector3.zero, new Vector3(24f, 12f, 68f));
            Kit.Torus(ringC, "Orbit Ring Pink", Vector3.zero, 1.24f, 0.026f, pinkEmit, null, 88, 6);
            Kit.Arc(ringC, "Orbit Accent C", Vector3.zero, 1.40f, 0.012f, -30f, 48f, cyanEmit, null, 26, 5);
            Kit.Sphere(ringC, "Satellite C", new Vector3(-1.24f, 0f, 0f), Vector3.one * 0.075f, violetEmit);
            var spinC = ringC.gameObject.AddComponent<Spin>();
            spinC.axis = Vector3.forward;
            spinC.degreesPerSecond = 12f;
            // Suspension cables vanish into the roof structure.
            for (int i = 0; i < 3; i++)
            {
                float a = (i * 120f + 24f) * Mathf.Deg2Rad;
                Vector3 low = new Vector3(Mathf.Cos(a) * 1.38f, 0.02f, Mathf.Sin(a) * 1.38f);
                Vector3 high = new Vector3(Mathf.Cos(a) * 1.25f, 0.79f, Mathf.Sin(a) * 1.25f);
                Kit.BarBetween(core, "Suspension Cable " + i, low, high, 0.020f, trim);
            }
            Kit.GlowQuad(core, "Orb Glow", Vector3.zero, new Vector2(2.1f, 2.1f), new Color(0.32f, 0.65f, 1f), 0.18f, new Vector3(0f, 0f, 0f));
            core.gameObject.AddComponent<Bob>().amplitude = new Vector3(0f, 0.035f, 0f);
            core.gameObject.GetComponent<Bob>().speed = 0.55f;
        }

        private void BuildMarketExterior(Transform root, Material frame, Material cyan, Material pink, Material violet)
        {
            Material hull = Kit.Solid("market_hull", new Color(0.048f, 0.062f, 0.10f), 0.80f, 0.46f);
            Material hullTrim = Kit.Solid("market_hull_trim", new Color(0.15f, 0.19f, 0.27f), 0.74f, 0.55f);
            Kit.Cylinder(root, "Market Pod // Outer Hull", new Vector3(0f, -0.72f, 0.05f), new Vector3(16.6f, 0.24f, 19.6f), hull);
            Kit.Cylinder(root, "Market Pod // Lower Keel", new Vector3(0f, -1.05f, 0.05f), new Vector3(12.0f, 0.21f, 14.3f), hullTrim);
            Kit.Torus(root, "Market Pod // Hull Halo A", new Vector3(0f, -0.74f, 0.05f), 8.12f, 0.052f, cyan, new Vector3(90f, 0f, 0f), 128, 6);
            Kit.Torus(root, "Market Pod // Hull Halo B", new Vector3(0f, -0.94f, 0.05f), 6.15f, 0.046f, pink, new Vector3(90f, 0f, 0f), 108, 6);
            Kit.Torus(root, "Market Pod // Lower Halo", new Vector3(0f, -1.22f, 0.05f), 4.6f, 0.035f, violet, new Vector3(90f, 0f, 0f), 96, 6);
            for (int i = 0; i < 14; i++)
            {
                float a = (i * 360f / 14f + 9f) * Mathf.Deg2Rad;
                float x = Mathf.Cos(a) * 7.45f;
                float z = Mathf.Sin(a) * 8.55f + 0.05f;
                var fin = Kit.Node("Market Stabilizer " + i, root, new Vector3(x, -0.79f, z), new Vector3(0f, -Mathf.Atan2(z - 0.05f, x) * Mathf.Rad2Deg, 0f));
                Kit.Box(fin, "Stabilizer Blade", new Vector3(1.25f, 0f, 0f), new Vector3(2.3f, 0.085f, 0.17f), hullTrim, new Vector3(0f, 0f, i % 2 == 0 ? 4f : -4f));
                Kit.Box(fin, "Navigation Beacon", new Vector3(2.39f, 0.006f, 0f), new Vector3(0.13f, 0.043f, 0.075f), i % 2 == 0 ? cyan : pink, null, false);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var pod = Kit.Node("Market RCS Pod", root, new Vector3(side * 8.34f, 0.52f, 3.2f), new Vector3(0f, side * -42f, 0f));
                Kit.Cylinder(pod, "RCS Hull", Vector3.zero, new Vector3(0.75f, 1.12f, 1.20f), hullTrim, new Vector3(90f, 0f, 0f));
                Kit.Torus(pod, "RCS Intake", new Vector3(0f, 0f, -1.06f), 0.33f, 0.036f, hullTrim, null, 32, 6);
                Kit.GlowQuad(pod, "RCS Wash", new Vector3(0f, 0f, -1.10f), new Vector2(1.22f, 1.22f), side < 0 ? UITheme.Cyan : UITheme.Pink, 0.32f);
                Kit.Box(pod, "RCS Boom", new Vector3(-side * 0.55f, -0.12f, 0.1f), new Vector3(1.05f, 0.11f, 0.18f), frame);
            }
        }

        private void BuildPlanter(Transform root, Vector3 pos, Material accentA, Material accentB, Material dark, Material trim)
        {
            var p = Kit.Node("Hydroponic Planter", root, pos);
            Kit.Box(p, "Base", new Vector3(0f, 0.11f, 0f), new Vector3(0.74f, 0.22f, 0.66f), dark);
            Kit.Box(p, "Rim", new Vector3(0f, 0.265f, 0f), new Vector3(0.70f, 0.07f, 0.62f), trim);
            Kit.Box(p, "Soil Bed", new Vector3(0f, 0.302f, 0f), new Vector3(0.60f, 0.02f, 0.52f), Kit.Solid("market_soil", new Color(0.055f, 0.05f, 0.045f), 0.1f, 0.2f));
            Kit.Box(p, "Planter LED", new Vector3(0f, 0.22f, -0.335f), new Vector3(0.49f, 0.022f, 0.018f), accentA, null, false);
            for (int i = 0; i < 7; i++)
            {
                float angle = i * 137.5f * Mathf.Deg2Rad;
                float r = 0.08f + (i % 3) * 0.075f;
                var stem = Kit.Node("Alien Shoot " + i, p, new Vector3(Mathf.Cos(angle) * r, 0.34f, Mathf.Sin(angle) * r));
                float h = 0.30f + (i % 4) * 0.095f;
                Kit.Cylinder(stem, "Stem", new Vector3(0f, h * 0.5f, 0f), new Vector3(0.026f, h * 0.5f, 0.026f), Kit.Solid("market_stem", new Color(0.06f, 0.17f, 0.16f), 0.1f, 0.40f));
                for (int j = 0; j < 3; j++)
                {
                    var leaf = Kit.Node("Leaf", stem, new Vector3(0f, h * (0.55f + j * 0.16f), 0f), new Vector3((j - 1) * 38f, j * 95f + i * 32f, -24f));
                    Kit.Sphere(leaf, "Blade", new Vector3(0f, 0.055f, 0.065f), new Vector3(0.095f, 0.032f, 0.21f), j == 1 ? accentB : accentA, false);
                }
                Kit.Sphere(stem, "Bud", new Vector3(0f, h + 0.02f, 0f), Vector3.one * 0.07f, i % 2 == 0 ? accentA : accentB);
            }
        }

        private void BuildCrates(Transform root, Vector3 pos, float yaw, Material trim, Material dark, Material neon)
        {
            var crates = Kit.Node("Supply Crates", root, pos, new Vector3(0f, yaw, 0f));
            Material crateMat = Kit.Solid("market_crate", new Color(0.075f, 0.10f, 0.145f), 0.62f, 0.50f);
            Kit.Box(crates, "Lower Crate", new Vector3(0f, 0.33f, 0f), new Vector3(0.92f, 0.66f, 0.78f), crateMat);
            Kit.Box(crates, "Lower Crate Lid", new Vector3(0f, 0.675f, 0f), new Vector3(0.97f, 0.07f, 0.82f), trim);
            Kit.Box(crates, "Lower Crate Band", new Vector3(0f, 0.34f, 0.395f), new Vector3(0.94f, 0.10f, 0.025f), dark);
            Kit.Box(crates, "Lower Crate Neon", new Vector3(0.27f, 0.34f, 0.414f), new Vector3(0.16f, 0.038f, 0.015f), neon, null, false);
            Kit.WorldText(crates, "Crate Label", "SF // 07", new Vector3(-0.11f, 0.34f, 0.414f), 0.077f, new Color(0.62f, 0.76f, 0.88f), TextAnchor.MiddleCenter, true, true, false);
            var top = Kit.Node("Upper Crate", crates, new Vector3(0.05f, 0.815f, 0.06f), new Vector3(0f, 13f, 0f));
            Kit.Box(top, "Upper Crate Box", new Vector3(0f, 0.22f, 0f), new Vector3(0.67f, 0.44f, 0.56f), crateMat);
            Kit.Box(top, "Upper Crate Lid", new Vector3(0f, 0.45f, 0f), new Vector3(0.71f, 0.055f, 0.60f), trim);
            for (int i = 0; i < 3; i++)
                Kit.Box(top, "Upper Crate Slats", new Vector3(-0.20f + i * 0.2f, 0.22f, 0.287f), new Vector3(0.045f, 0.35f, 0.025f), dark, null, false);
            Kit.Box(top, "Crate Seal", new Vector3(0.23f, 0.22f, 0.293f), new Vector3(0.10f, 0.12f, 0.015f), neon, null, false);
        }

        private void BuildHoverBot(Transform root, Vector3 pos, Material glowA, Material glowB, Material trim, float phase)
        {
            var bot = Kit.Node("Delivery Drone", root, pos);
            Kit.Sphere(bot, "Body", Vector3.zero, new Vector3(0.36f, 0.17f, 0.29f), Kit.Solid("market_bot_body", new Color(0.15f, 0.20f, 0.28f), 0.78f, 0.64f));
            Kit.Box(bot, "Cargo Case", new Vector3(0f, -0.118f, 0.01f), new Vector3(0.25f, 0.17f, 0.22f), Kit.Solid("market_bot_cargo", new Color(0.08f, 0.11f, 0.15f), 0.45f, 0.52f));
            Kit.Box(bot, "Cargo Light", new Vector3(0f, -0.11f, 0.124f), new Vector3(0.17f, 0.025f, 0.013f), glowA, null, false);
            Kit.Torus(bot, "Halo", Vector3.zero, 0.185f, 0.013f, glowB, new Vector3(90f, 0f, 0f), 28, 5);
            HardwareModels.Coin(bot, "Sensor Lens", new Vector3(0f, 0f, -0.142f), 0.115f, 0.025f, Kit.Solid("market_bot_lens", new Color(0.025f, 0.04f, 0.055f), 0.55f, 0.82f));
            HardwareModels.Coin(bot, "Eye Light", new Vector3(0f, 0f, -0.160f), 0.035f, 0.012f, glowA);
            for (int side = -1; side <= 1; side += 2)
            {
                Kit.Box(bot, "Rotor Arm", new Vector3(side * 0.23f, 0.055f, 0f), new Vector3(0.21f, 0.034f, 0.055f), trim);
                Kit.Torus(bot, "Lift Ring", new Vector3(side * 0.31f, 0.06f, 0f), 0.10f, 0.018f, trim, null, 26, 6);
                Kit.GlowQuad(bot, "Lift Wash", new Vector3(side * 0.31f, -0.01f, 0f), new Vector2(0.32f, 0.20f), Color.Lerp(glowA.color, Color.white, 0.4f), 0.28f, new Vector3(90f, 0f, 0f));
            }
            var bob = bot.gameObject.AddComponent<Bob>();
            bob.amplitude = new Vector3(0.20f, 0.11f, 0.12f);
            bob.speed = 0.42f;
            bob.phase = phase;
            bob.rotateAmplitude = new Vector3(2f, 9f, 2f);
        }
    }
}
