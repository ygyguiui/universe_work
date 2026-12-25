using System.Collections.Generic;
using Starforge;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Starforge.EditorTools
{
    /// <summary>
    /// Marks purely decorative, never-animated room geometry as BatchingStatic so Unity merges it at build time
    /// (hundreds of tiny market/studio props become a few batches). Interactive hardware, displays, rotating/bobbing
    /// props, transparent glows and all text are deliberately excluded so gameplay and visuals stay untouched.
    /// </summary>
    public static class StaticSceneryBatcher
    {
        [MenuItem("STARFORGE/QA/Mark Static Scenery Batching")]
        public static void ApplyToOpenScene()
        {
            var app = Object.FindObjectOfType<CyberForgeApp>(true);
            if (app == null)
            {
                Debug.LogWarning("[StaticSceneryBatcher] No CyberForgeApp in the open scene.");
                return;
            }
            int marked = Apply(app.gameObject);
            EditorSceneManager.MarkSceneDirty(app.gameObject.scene);
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[StaticSceneryBatcher] Marked " + marked + " decorative renderers as BatchingStatic.");
        }

        public static int Apply(GameObject root)
        {
            var studio = root.GetComponentInChildren<StudioWorld>(true);
            var market = root.GetComponentInChildren<MarketWorld>(true);
            var banned = new HashSet<Transform>();
            foreach (var shop in root.GetComponentsInChildren<ShopKiosk>(true))
                if (shop.selectedBadge != null) banned.Add(shop.selectedBadge.transform);
            foreach (var screen in root.GetComponentsInChildren<ScreenDisplay>(true))
                if (screen.screenRenderer != null) banned.Add(screen.screenRenderer.transform);
            foreach (var panel in root.GetComponentsInChildren<MonitorLinkedPanel>(true))
            {
                if (panel.screenRenderer != null) banned.Add(panel.screenRenderer.transform);
                if (panel.overlay != null) banned.Add(panel.overlay.transform);
            }

            int marked = 0;
            if (studio != null) marked += MarkRoom(studio.transform, banned, "STUDIO");
            if (market != null) marked += MarkRoom(market.transform, banned, "MARKET");
            return marked;
        }

        private static int MarkRoom(Transform room, HashSet<Transform> banned, string label)
        {
            int marked = 0, skipped = 0;
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!IsEligible(r, room, banned))
                {
                    skipped++;
                    continue;
                }
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0) continue;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags | StaticEditorFlags.BatchingStatic);
                marked++;
            }
            Debug.Log("[StaticSceneryBatcher] " + label + ": marked " + marked + ", left dynamic/special " + skipped + ".");
            return marked;
        }

        private static bool IsEligible(MeshRenderer r, Transform room, HashSet<Transform> banned)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) return false;
            if (r.GetComponent<TextMesh>() != null) return false;

            var mats = r.sharedMaterials;
            if (mats == null || mats.Length == 0) return false;
            foreach (var mat in mats)
            {
                if (mat == null) return false;
                if (mat.renderQueue >= 3000) return false;
                string shader = mat.shader != null ? mat.shader.name : string.Empty;
                if (shader.StartsWith("GUI/") || shader.StartsWith("UI/") || shader.StartsWith("TextMeshPro") || shader.StartsWith("Sprites/"))
                    return false;
            }

            Transform t = r.transform;
            while (t != null && t != room)
            {
                if (banned.Contains(t)) return false;
                if (t.GetComponent<HardwareDynamic>() != null) return false;
                if (t.GetComponent<Spin>() != null) return false;
                if (t.GetComponent<Bob>() != null) return false;
                if (t.GetComponent<PortalVortex>() != null) return false;
                if (t.GetComponent<CaseController>() != null) return false;
                if (t.GetComponent<PartsBenchController>() != null) return false;
                if (t.GetComponent<ScreenDisplay>() != null) return false;
                if (t.GetComponent<MonitorLinkedPanel>() != null) return false;
                if (t.GetComponent<FloatingCompanion>() != null) return false;
                if (t.GetComponent<FirstPersonHands>() != null) return false;
                if (t.GetComponent<VrRig>() != null) return false;
                if (t.GetComponent<Canvas>() != null) return false;
                if (t.GetComponent<Camera>() != null) return false;
                if (t.GetComponent<Rigidbody>() != null) return false;
                if (t.GetComponent<Animation>() != null) return false;
                if (t.GetComponent<Animator>() != null) return false;
                t = t.parent;
            }
            return true;
        }
    }
}
