#if UNITY_EDITOR
using System.Reflection;
using UnityEngine;

namespace Starforge
{
    /// <summary>Editor-only QA helper. It is inert unless a test harness writes a new integer to <see cref="command"/> in Play Mode.</summary>
    [AddComponentMenu("")]
    public class StarforgeQaProbe : MonoBehaviour
    {
        public CyberForgeApp app;
        public int command = 0;
        public int arg = 0;
        public string shotName = "capture.png";
        public float teleportX = 3.02f;
        public float teleportY = 0.035f;
        public float teleportZ = 1.30f;
        public float viewYaw = 0f;
        public float viewPitch = 24f;
        public string lastOutcome = "idle";
        private int lastCommand = 0;

        private void Update()
        {
            if (command == lastCommand) return;
            lastCommand = command;
            switch (command)
            {
                case 1:
                    Travel("market");
                    break;
                case 2:
                    Travel("studio");
                    break;
                case 3:
                    OpenShop((PartCategory)arg);
                    break;
                case 4:
                    if (app != null) app.CloseModal();
                    lastOutcome = "shop closed";
                    break;
                case 5:
                    lastOutcome = "retired: assembly is now done directly in first person, no modal";
                    break;
                case 6:
                    lastOutcome = "retired: no assembly modal";
                    break;
                case 7:
                    lastOutcome = "drag-only assembly: no UI bypass available";
                    break;
                case 8:
                    if (app != null) app.TryPowerFromAssembly();
                    lastOutcome = "power requested";
                    break;
                case 9:
                    lastOutcome = "retired: there is no result sheet after boot";
                    break;
                case 10:
                    if (app != null) app.RestartDemo();
                    lastOutcome = "restart requested";
                    break;
                case 11:
                    lastOutcome = "room=" + app.CurrentRoom + " selected=" + GameState.SelectedCount + " installed=" + GameState.InstalledCount + " powered=" + GameState.Powered + " input=" + app.PlayerInputEnabled + " carrying=" + app.IsCarryingPart;
                    Debug.Log("[StarforgeQa] " + lastOutcome);
                    break;
                case 13:
                    string dir = "D:/元宇宙大作业/screenshots";
                    System.IO.Directory.CreateDirectory(dir);
                    string file = System.IO.Path.Combine(dir, string.IsNullOrEmpty(shotName) ? "capture.png" : shotName);
                    ScreenCapture.CaptureScreenshot(file, 1);
                    lastOutcome = "screenshot requested: " + file;
                    break;
                case 12:
                    // QA shortcut for repeatable screenshot runs: i7-14700KF, RTX 4090, 32GB DDR5, 2TB NVMe, Z790 PRO, 240 AIO, 1000W.
                    int[] picks = { 1, 2, 1, 1, 2, 1, 2 };
                    for (int i = 0; i < Catalog.Categories.Length; i++) GameState.Select(Catalog.Categories[i], picks[i]);
                    var sync = typeof(CyberForgeApp).GetMethod("SyncState", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (sync != null) sync.Invoke(app, new object[] { false });
                    lastOutcome = "QA recommended selection applied";
                    break;
                case 14:
                    if (app != null) app.QaPlacePlayer(teleportX, teleportY, teleportZ, viewYaw, viewPitch);
                    lastOutcome = "QA view placed at " + teleportX + "," + teleportZ + " yaw=" + viewYaw + " pitch=" + viewPitch;
                    break;
                case 15:
                    if (app != null) app.HandlePrimaryInput();
                    lastOutcome = "QA primary input dispatched";
                    break;
                case 16:
                    if (app != null) app.ConnectPowerCableAt(true);
                    lastOutcome = "QA 24-pin ATX cable connected";
                    break;
                case 17:
                    if (app != null) app.ConnectPowerCableAt(false);
                    lastOutcome = "QA 8-pin EPS cable connected";
                    break;
                case 18:
                    {
                        // Screenshot-only shortcut; the automated journey still exercises real first-person pick/aim/seat input.
                        PartCategory[] qaOrder = { PartCategory.Motherboard, PartCategory.CPU, PartCategory.Cooler, PartCategory.RAM, PartCategory.RAM, PartCategory.Storage, PartCategory.GPU, PartCategory.PSU };
                        foreach (var cat in qaOrder) GameState.Install(cat);
                        var syncState = typeof(CyberForgeApp).GetMethod("SyncState", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (syncState != null) syncState.Invoke(app, new object[] { false });
                        lastOutcome = "QA hardware installed without power leads (screenshot helper)";
                    }
                    break;
                case 19:
                    if (app != null)
                    {
                        app.ConnectPowerCableAt(true);
                        app.ConnectPowerCableAt(false);
                    }
                    lastOutcome = "QA both power leads latched through gameplay action";
                    break;
            }
        }

        private void Travel(string room)
        {
            if (app == null || app.CurrentRoom == room || app.Transitioning) return;
            var method = typeof(CyberForgeApp).GetMethod("PortalRoutine", BindingFlags.Instance | BindingFlags.NonPublic);
            if (method == null) { lastOutcome = "PortalRoutine missing"; return; }
            app.StartCoroutine((System.Collections.IEnumerator)method.Invoke(app, new object[] { room }));
            lastOutcome = "travel via portal to " + room;
        }

        private void OpenShop(PartCategory category)
        {
            if (app == null || app.Transitioning) return;
            if (app.CurrentRoom != "market") { lastOutcome = "not in market"; return; }
            foreach (var it in app.Interactables)
            {
                if (it.kind == InteractionKind.Shop && it.category == category && it.gameObject.activeInHierarchy)
                {
                    app.HandleInteract(it);
                    lastOutcome = "shop interaction " + category + " -> shopOpen=" + app.GetComponentInChildren<GameUI>().ShopOpen;
                    return;
                }
            }
            lastOutcome = "shop not found";
        }
    }
}
#endif
