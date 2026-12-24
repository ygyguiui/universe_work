#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Starforge;
using UnityEditor;
using UnityEngine;

namespace Starforge.EditorTools
{
    /// <summary>
    /// Layout QA harness. While Play Mode is active, run "STARFORGE/QA/Layout Shot" to populate the rig from
    /// Library/StarforgeQa/shot.json, dump world/frame-space bounds to Library/StarforgeQa/bounds.txt and render
    /// preview PNGs to Captures/ using throw-away cameras. It never changes gameplay state on disk.
    /// </summary>
    public static class StarforgeLayoutQa
    {
        private const string ConfigPath = "Library/StarforgeQa/shot.json";
        private const string StatusPath = "Library/StarforgeQa/status.txt";
        private const string BoundsPath = "Library/StarforgeQa/bounds.txt";

        [Serializable]
        public class ViewSpec
        {
            public string file = "qa_layout.png";
            public float[] position = { 0f, 0.02f, 1.25f };
            public float[] target = { 0f, -0.04f, 0.08f };
            public float fov = 46f;
            public int width = 1100;
            public int height = 800;
            public bool hideGlass = true;
            /// <summary>Render from the live player camera pose (shows first-person hands and the real HUD framing).</summary>
            public bool playerView = false;
            public bool hideHardware = false;
            public bool markIntruders = false;
            public bool hideCooler = false;
            public bool caseLocal = false;
            public bool worldSpace = false;
            /// <summary>Optional hands-on sub-action state to set up before this view (mb_pending, cpu_pre, cpu_pending, ram_open, ...).</summary>
            public string stage = "";
        }

        [Serializable]
        public class ShotRequest
        {
            public bool reset = true;
            public bool installAll = true;
            public bool cables = true;
            public bool detachPanel = true;
            public bool power = false;
            public bool dumpBounds = true;
            /// <summary>Walk the complete hands-on sub-action flow through QaPerformSubAction / QaSeatPending and log the outcome.</summary>
            public bool verifyActions = false;
            public int[] picks = { 1, 2, 1, 1, 2, 1, 2 };
            public ViewSpec[] views;
        }

        private static ShotRequest req;
        private static int viewIndex;
        private static int preparedView = -1;
        private static float nextTime;
        private static bool running;

        [MenuItem("STARFORGE/QA/Layout Shot")]
        public static void RunLayoutShot()
        {
            if (!EditorApplication.isPlaying)
            {
                WriteStatus("error: not in Play Mode");
                return;
            }
            req = ReadRequest();
            if (req.views == null || req.views.Length == 0)
                req.views = new[] { new ViewSpec() };

            string error = Prepare();
            if (error != null)
            {
                WriteStatus("error: " + error);
                return;
            }

            viewIndex = 0;
            preparedView = -1;
            nextTime = Time.realtimeSinceStartup + 0.5f;
            running = true;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            WriteStatus("running");
        }

        private static ShotRequest ReadRequest()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath);
                    ShotRequest parsed = JsonUtility.FromJson<ShotRequest>(json);
                    if (parsed != null) return parsed;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[LayoutQA] bad config: " + ex.Message);
            }
            return new ShotRequest();
        }

        private static string Prepare()
        {
            var app = UnityEngine.Object.FindObjectOfType<CyberForgeApp>();
            var rig = UnityEngine.Object.FindObjectOfType<CaseController>();
            if (app == null || rig == null) return "missing CyberForgeApp/CaseController";
            if (rig.SidePanelRoot != null) rig.SidePanelRoot.gameObject.SetActive(true);

            if (req.reset)
            {
                GameState.Reset();
                BuildFlow.ResetAll();
                if (rig.HasSidePanel) rig.ResetSidePanel();
            }

            if (req.picks != null && req.picks.Length >= Catalog.Categories.Length)
            {
                for (int i = 0; i < Catalog.Categories.Length; i++)
                    GameState.Select(Catalog.Categories[i], req.picks[i]);
            }

            InvokePrivate(app, "SyncState", new object[] { false });

            if (req.verifyActions)
            {
                RunActionFlow(app, rig);
                if (!req.installAll) return null;
            }

            if (req.installAll)
            {
                PartCategory[] order =
                {
                    PartCategory.Motherboard, PartCategory.CPU, PartCategory.Cooler, PartCategory.RAM, PartCategory.RAM,
                    PartCategory.Storage, PartCategory.GPU, PartCategory.PSU
                };
                foreach (PartCategory cat in order)
                {
                    if (!app.CompleteAssemblyInstall(cat))
                    {
                        bool direct = GameState.Install(cat);
                        if (!direct) Debug.LogWarning("[LayoutQA] could not install " + cat);
                    }
                }
            }

            if (req.cables)
            {
                if (!GameState.Atx24Connected) app.ConnectPowerCableAt(true);
                if (!GameState.Eps8Connected) app.ConnectPowerCableAt(false);
            }

            if (req.detachPanel && rig.HasSidePanel && !rig.IsSidePanelOff) rig.DetachSidePanel();
            if (req.power) InvokePrivate(app, "TryPowerFromAssembly", new object[0]);

            rig.RefreshFromState(false);
            return null;
        }

        private static void Tick()
        {
            if (!running) { Unhook(); return; }
            if (Time.realtimeSinceStartup < nextTime) return;

            if (viewIndex == 0 && req.dumpBounds)
            {
                CaseController r = rig();
                if (r != null) DumpBounds(r);
            }

            if (viewIndex >= req.views.Length)
            {
                running = false;
                Unhook();
                WriteStatus("done");
                return;
            }

            ViewSpec view = req.views[viewIndex];
            if (!string.IsNullOrEmpty(view.stage) && preparedView != viewIndex)
            {
                try
                {
                    ApplyStage(view.stage, rig(), UnityEngine.Object.FindObjectOfType<CyberForgeApp>());
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[LayoutQA] stage failed: " + ex);
                    WriteStatus("error: stage " + ex.Message);
                    running = false;
                    Unhook();
                    return;
                }
                preparedView = viewIndex;
                nextTime = Time.realtimeSinceStartup + 0.70f;
                return;
            }
            preparedView = -1;
            viewIndex++;
            try
            {
                Capture(rig(), view);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[LayoutQA] capture failed: " + ex);
                WriteStatus("error: " + ex.Message);
                running = false;
                Unhook();
                return;
            }
            nextTime = Time.realtimeSinceStartup + 0.35f;
        }

        private static void RunActionFlow(CyberForgeApp app, CaseController rig)
        {
            var sb = new StringBuilder();
            PartCategory[] order =
            {
                PartCategory.Motherboard, PartCategory.CPU, PartCategory.Cooler, PartCategory.RAM, PartCategory.RAM,
                PartCategory.Storage, PartCategory.GPU, PartCategory.PSU
            };
            int steps = 0;
            foreach (PartCategory cat in order)
            {
                int guard = 0;
                while (guard++ < 12)
                {
                    SubActionDef pre = AssemblyActions.CurrentPre(cat);
                    if (pre == null) break;
                    bool ok = app.QaPerformSubAction(pre.anchor);
                    sb.AppendLine("pre " + cat + " " + pre.anchor + " -> " + ok + " installed=" + GameState.IsInstalled(cat));
                    steps++;
                }
                if (AssemblyActions.HasPostActions(cat))
                {
                    bool seated = app.QaSeatPending(cat);
                    sb.AppendLine("seat " + cat + " -> " + seated + " pending=" + AssemblyActions.IsSeatedPending(cat));
                    steps++;
                    guard = 0;
                    while (guard++ < 12)
                    {
                        SubActionDef post = AssemblyActions.CurrentPost(cat);
                        if (post == null) break;
                        bool ok = app.QaPerformSubAction(post.anchor);
                        sb.AppendLine("post " + cat + " " + post.anchor + " -> " + ok + " installed=" + GameState.IsInstalled(cat));
                        steps++;
                    }
                }
                else
                {
                    bool installed = app.CompleteAssemblyInstall(cat);
                    sb.AppendLine("direct " + cat + " -> " + installed);
                    steps++;
                }
            }
            if (GameState.AllHardwareInstalled)
            {
                app.ConnectPowerCableAt(true);
                app.ConnectPowerCableAt(false);
            }
            sb.AppendLine("steps=" + steps + " installed=" + GameState.InstalledCount + "/" + GameState.RequiredItems
                + " cables=" + GameState.Atx24Connected + "/" + GameState.Eps8Connected
                + " complete=" + BuildFlow.Complete + " errors=" + BuildFlow.ErrorCount
                + " stepIndex=" + BuildFlow.CurrentIndex);
            if (GameState.AllHardwareInstalled && GameState.AllPowerCablesConnected)
            {
                app.TryPowerFromAssembly();
                sb.AppendLine("power -> powered=" + GameState.Powered + " complete=" + BuildFlow.Complete + " score=" + BuildFlow.Score);
            }
            string dir = Path.GetDirectoryName(BoundsPath);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "actions.txt"), sb.ToString());
        }

        private static void InstallDirect(CyberForgeApp app, PartCategory cat)
        {
            GameState.Install(cat);
            AssemblyActions.OnInstalled(cat);
        }

        private static void Sync(CyberForgeApp app)
        {
            InvokePrivate(app, "SyncState", new object[] { false });
            InvokePrivate(app, "UpdateObjective", new object[0]);
        }

        private static void ApplyStage(string stage, CaseController rig, CyberForgeApp app)
        {
            if (rig == null || app == null) return;
            GameState.Reset();
            if (req.picks != null && req.picks.Length >= Catalog.Categories.Length)
                for (int i = 0; i < Catalog.Categories.Length; i++)
                    GameState.Select(Catalog.Categories[i], req.picks[i]);
            rig.ResetSubActionVisuals();
            if (rig.HasSidePanel && !rig.IsSidePanelOff) rig.DetachSidePanel();
            switch (stage)
            {
                case "mb_pending":
                    AssemblyActions.QaForce(PartCategory.Motherboard, 0, 0, 0, true);
                    rig.SetPendingSeat(PartCategory.Motherboard, 0);
                    break;
                case "cpu_pre":
                    InstallDirect(app, PartCategory.Motherboard);
                    break;
                case "cpu_lifted":
                    InstallDirect(app, PartCategory.Motherboard);
                    AssemblyActions.QaForce(PartCategory.CPU, 0, 1, 0, false);
                    break;
                case "cpu_pending":
                    InstallDirect(app, PartCategory.Motherboard);
                    AssemblyActions.QaForce(PartCategory.CPU, 0, 1, 0, true);
                    rig.SetPendingSeat(PartCategory.CPU, 0);
                    break;
                case "cooler_pending":
                    InstallDirect(app, PartCategory.Motherboard);
                    InstallDirect(app, PartCategory.CPU);
                    AssemblyActions.QaForce(PartCategory.Cooler, 0, 0, 0, true);
                    rig.SetPendingSeat(PartCategory.Cooler, 0);
                    break;
                case "ram_pre":
                    InstallDirect(app, PartCategory.Motherboard);
                    InstallDirect(app, PartCategory.CPU);
                    InstallDirect(app, PartCategory.Cooler);
                    break;
                case "ram_open":
                    InstallDirect(app, PartCategory.Motherboard);
                    InstallDirect(app, PartCategory.CPU);
                    InstallDirect(app, PartCategory.Cooler);
                    AssemblyActions.QaForce(PartCategory.RAM, 0, 2, 0, false);
                    break;
                case "ram_pending":
                    InstallDirect(app, PartCategory.Motherboard);
                    InstallDirect(app, PartCategory.CPU);
                    InstallDirect(app, PartCategory.Cooler);
                    AssemblyActions.QaForce(PartCategory.RAM, 0, 2, 0, true);
                    rig.SetPendingSeat(PartCategory.RAM, 0);
                    break;
                case "ram1_done":
                    InstallDirect(app, PartCategory.Motherboard);
                    InstallDirect(app, PartCategory.CPU);
                    InstallDirect(app, PartCategory.Cooler);
                    InstallDirect(app, PartCategory.RAM);
                    break;
                case "ram2_pending":
                    InstallDirect(app, PartCategory.Motherboard);
                    InstallDirect(app, PartCategory.CPU);
                    InstallDirect(app, PartCategory.Cooler);
                    InstallDirect(app, PartCategory.RAM);
                    AssemblyActions.QaForce(PartCategory.RAM, 1, 2, 0, true);
                    rig.SetPendingSeat(PartCategory.RAM, 1);
                    break;
                case "m2_pre":
                    InstallDirect(app, PartCategory.Motherboard);
                    InstallDirect(app, PartCategory.CPU);
                    InstallDirect(app, PartCategory.Cooler);
                    InstallDirect(app, PartCategory.RAM);
                    InstallDirect(app, PartCategory.RAM);
                    break;
                case "m2_pending":
                    InstallDirect(app, PartCategory.Motherboard);
                    InstallDirect(app, PartCategory.CPU);
                    InstallDirect(app, PartCategory.Cooler);
                    InstallDirect(app, PartCategory.RAM);
                    InstallDirect(app, PartCategory.RAM);
                    AssemblyActions.QaForce(PartCategory.Storage, 0, 1, 0, true);
                    rig.SetPendingSeat(PartCategory.Storage, 0);
                    break;
                case "gpu_pre":
                    InstallDirect(app, PartCategory.Motherboard);
                    InstallDirect(app, PartCategory.CPU);
                    InstallDirect(app, PartCategory.Cooler);
                    InstallDirect(app, PartCategory.RAM);
                    InstallDirect(app, PartCategory.RAM);
                    InstallDirect(app, PartCategory.Storage);
                    break;
                case "gpu_pending":
                    InstallDirect(app, PartCategory.Motherboard);
                    InstallDirect(app, PartCategory.CPU);
                    InstallDirect(app, PartCategory.Cooler);
                    InstallDirect(app, PartCategory.RAM);
                    InstallDirect(app, PartCategory.RAM);
                    InstallDirect(app, PartCategory.Storage);
                    AssemblyActions.QaForce(PartCategory.GPU, 0, 1, 0, true);
                    rig.SetPendingSeat(PartCategory.GPU, 0);
                    break;
            }
            Sync(app);
        }

        private static CaseController rig()
        {
            return UnityEngine.Object.FindObjectOfType<CaseController>();
        }

        private static void Unhook()
        {
            EditorApplication.update -= Tick;
        }

        private static void Capture(CaseController rig, ViewSpec view)
        {
            Transform frame = rig.transform.Find("Mounted Hardware Frame");
            if (frame == null) throw new Exception("Mounted Hardware Frame missing");
            if (rig.SidePanelRoot != null) rig.SidePanelRoot.gameObject.SetActive(!view.hideGlass);
            if (view.hideHardware)
            {
                foreach (Transform c in frame)
                    if (c.name.StartsWith("Installed //")) c.gameObject.SetActive(false);
            }
            else if (view.hideCooler)
            {
                // Only the explicit hideCooler option touches part visibility; otherwise stay faithful to the gameplay state.
                foreach (Transform c in frame)
                    if (c.name.StartsWith("Installed //") && c.GetComponentInChildren<Renderer>(false) != null)
                        c.gameObject.SetActive(!c.name.Contains("COOLING"));
            }
            if (view.markIntruders) MarkIntruders(rig, frame);

            Vector3 pos = view.worldSpace ? ToVector(view.position) : (view.caseLocal ? rig.transform.TransformPoint(ToVector(view.position)) : frame.TransformPoint(ToVector(view.position)));
            Vector3 target = view.worldSpace ? ToVector(view.target) : (view.caseLocal ? rig.transform.TransformPoint(ToVector(view.target)) : frame.TransformPoint(ToVector(view.target)));

            var go = new GameObject("QA Preview Camera");
            go.hideFlags = HideFlags.HideAndDontSave;
            Camera cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 1f);
            cam.fieldOfView = Mathf.Clamp(view.fov, 10f, 100f);
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 60f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            if (view.playerView)
            {
                Camera mainCam = Camera.main;
                if (mainCam == null) mainCam = UnityEngine.Object.FindObjectOfType<Camera>();
                if (mainCam != null)
                {
                    pos = mainCam.transform.position;
                    go.transform.SetPositionAndRotation(pos, mainCam.transform.rotation);
                    cam.fieldOfView = mainCam.fieldOfView;
                }
                else go.transform.LookAt(target, Vector3.up);
            }
            else
            {
                go.transform.position = pos;
                go.transform.LookAt(target, Vector3.up);
            }
            cam.depth = 250;

            int w = Mathf.Max(320, view.width);
            int h = Mathf.Max(240, view.height);
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prevActive;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(go);

            string dir = Path.Combine(Application.dataPath, "..", "Captures");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, string.IsNullOrEmpty(view.file) ? "qa_layout.png" : view.file);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[LayoutQA] captured " + path);
        }

        private static Vector3 ToVector(float[] a)
        {
            if (a == null || a.Length < 3) return Vector3.zero;
            return new Vector3(a[0], a[1], a[2]);
        }

        private static bool RendererInHardwareFront(Transform frame, Renderer r, out int count)
        {
            count = 0;
            var mf = r != null ? r.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return false;
            Mesh mesh = mf.sharedMesh;
            Vector3[] verts = mesh.vertices;
            Matrix4x4 m = frame.worldToLocalMatrix * r.transform.localToWorldMatrix;
            for (int v = 0; v < verts.Length; v++)
            {
                Vector3 p = m.MultiplyPoint3x4(verts[v]);
                if (p.x < -0.33f || p.x > 0.33f || p.y < -0.37f || p.y > 0.39f) continue;
                if (p.z < 0.008f || p.z > 0.372f) continue;
                count++;
            }
            return count > 0;
        }

        private static void MarkIntruders(CaseController rig, Transform frame)
        {
            Transform shell = rig.transform.Find("External Case Shell");
            if (shell == null) return;
            Material hot = new Material(Kit.StandardShader);
            hot.name = "QA Intruder Marker";
            hot.SetColor("_Color", new Color(0.9f, 0.05f, 0.55f, 1f));
            hot.EnableKeyword("_EMISSION");
            hot.SetColor("_EmissionColor", new Color(1f, 0.1f, 0.6f) * 1.8f);
            hot.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            foreach (Renderer sr in shell.GetComponentsInChildren<Renderer>(true))
            {
                int n;
                if (sr != null && RendererInHardwareFront(frame, sr, out n))
                    sr.sharedMaterial = hot;
            }
        }

        private static void DumpBounds(CaseController rig)
        {
            Transform frame = rig.transform.Find("Mounted Hardware Frame");
            if (frame == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("frameOriginWorld=" + frame.position.ToString("F4") + " frameScale=" + frame.localScale.x.ToString("F3"));
            sb.AppendLine("frameAxesWorld: X=" + frame.right.ToString("F3") + " Y=" + frame.up.ToString("F3") + " Z=" + frame.forward.ToString("F3"));
            if (rig.SidePanelRoot != null)
            {
                bool hasGlass = false;
                Bounds glassLocal = new Bounds();
                foreach (Renderer gr in rig.SidePanelRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (gr == null) continue;
                    Bounds gb = MeshLocalBounds(frame, gr);
                    if (!hasGlass) { glassLocal = gb; hasGlass = true; }
                    else glassLocal.Encapsulate(gb);
                    if (gb.size.sqrMagnitude > 1e-10f)
                        sb.AppendLine("  side[" + gr.name + "] min=" + gb.min.ToString("F3") + " max=" + gb.max.ToString("F3") + " size=" + gb.size.ToString("F3"));
                }
                if (hasGlass)
                    sb.AppendLine("sidePanel frameMin=" + glassLocal.min.ToString("F3") + " frameMax=" + glassLocal.max.ToString("F3"));
            }
            Transform shell = rig.transform.Find("External Case Shell");
            if (shell != null)
            {
                var shellR = shell.GetComponentsInChildren<Renderer>(true);
                var rows = new List<string>();
                foreach (Renderer sr in shellR)
                {
                    if (sr == null) continue;
                    Bounds sbShell = MeshLocalBounds(frame, sr);
                    if (sbShell.size.sqrMagnitude < 1e-9f) continue;
                    // Only report shell geometry that reaches into the cavity in front of the tray (frame z > -0.12).
                    if (sbShell.max.z > -0.12f)
                        rows.Add(string.Format("  SHELL {0} min={1} max={2} size={3}", PathOf(shell, sr.transform),
                            sbShell.min.ToString("F3"), sbShell.max.ToString("F3"), sbShell.size.ToString("F3")));
                }
                sb.AppendLine("Shell renderers reaching into cavity: " + rows.Count + " / " + shellR.Length);
                foreach (string row in rows) sb.AppendLine(row);

                // Vertex-level scan: which shell material actually has geometry inside the hardware volume in front of
                // the tray? (x/y = board footprint, z from tray face -0.085 up to just past the glass inner face).
                var scan = new Dictionary<string, string>();
                foreach (Renderer sr in shellR)
                {
                    var mf = sr != null ? sr.GetComponent<MeshFilter>() : null;
                    if (mf == null || mf.sharedMesh == null) continue;
                    Mesh mesh = mf.sharedMesh;
                    Vector3[] verts = mesh.vertices;
                    Matrix4x4 m = frame.worldToLocalMatrix * sr.transform.localToWorldMatrix;
                    int count = 0;
                    int frontCount = 0;
                    Bounds hit = new Bounds();
                    Bounds frontHit = new Bounds();
                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 p = m.MultiplyPoint3x4(verts[v]);
                        if (p.x < -0.33f || p.x > 0.33f || p.y < -0.37f || p.y > 0.39f) continue;
                        if (p.z < -0.085f || p.z > 0.372f) continue;
                        // Ignore the outer shell walls/roof/floor which sit at the far edges of the frame.
                        if (p.z < 0.36f && (p.x > 0.305f || p.x < -0.79f)) continue;
                        if (p.y > 0.49f || p.y < -0.63f) continue;
                        if (count == 0) hit = new Bounds(p, Vector3.zero);
                        else hit.Encapsulate(p);
                        count++;
                        if (p.z >= 0.008f)
                        {
                            if (frontCount == 0) frontHit = new Bounds(p, Vector3.zero);
                            else frontHit.Encapsulate(p);
                            frontCount++;
                        }
                    }
                    if (count > 0)
                    {
                        string key = sr.name;
                        string line = string.Format("  SCAN {0} verts={1} min={2} max={3} | inFrontOfBoard={4} frontBox={5}..{6}", key, count, hit.min.ToString("F3"), hit.max.ToString("F3"),
                            frontCount, frontCount > 0 ? frontHit.min.ToString("F3") : "-", frontCount > 0 ? frontHit.max.ToString("F3") : "-");
                        if (scan.ContainsKey(key)) scan[key] += " | " + line;
                        else scan[key] = line;
                    }
                }
                sb.AppendLine("Shell vertices inside hardware volume: " + scan.Count + " material(s)");
                foreach (string line in scan.Values) sb.AppendLine(line);
            }
            foreach (Transform child in frame)
            {
                if (!child.name.StartsWith("Installed //")) continue;
                Bounds lb = LocalBounds(frame, child);
                sb.AppendLine(string.Format("{0} active={1} lp={2} le={3} ls={4} | frameMin={5} frameMax={6} frameSize={7}",
                    child.name, child.gameObject.activeSelf,
                    child.localPosition.ToString("F3"), child.localEulerAngles.ToString("F1"), child.localScale.ToString("F3"),
                    lb.min.ToString("F3"), lb.max.ToString("F3"), lb.size.ToString("F3")));
                foreach (Renderer r in child.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    Bounds rb = MeshLocalBounds(frame, r);
                    sb.AppendLine(string.Format("    [{0}] {1} en={2} min={3} max={4} size={5}",
                        r.GetType().Name, PathOf(child, r.transform), r.enabled,
                        rb.min.ToString("F3"), rb.max.ToString("F3"), rb.size.ToString("F3")));
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(BoundsPath));
            File.WriteAllText(BoundsPath, sb.ToString());
        }

        private static string PathOf(Transform root, Transform t)
        {
            string path = t.name;
            Transform p = t.parent;
            while (p != null && p != root)
            {
                path = p.name + "/" + path;
                p = p.parent;
            }
            return path;
        }

        private static Bounds ToLocalBounds(Transform frame, Bounds wb)
        {
            Vector3 min = wb.min, max = wb.max;
            Bounds outBounds = new Bounds();
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                Vector3 lp = frame.InverseTransformPoint(corner);
                if (i == 0) outBounds = new Bounds(lp, Vector3.zero);
                else outBounds.Encapsulate(lp);
            }
            return outBounds;
        }

        private static Bounds LocalBounds(Transform frame, Transform target)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(false);
            bool has = false;
            Bounds outBounds = new Bounds();
            foreach (Renderer r in renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Bounds rb = MeshLocalBounds(frame, r);
                if (rb.size.sqrMagnitude < 1e-12f) continue;
                if (!has) { outBounds = rb; has = true; }
                else outBounds.Encapsulate(rb);
            }
            return outBounds;
        }

        /// <summary>Tight frame-local AABB: transform the mesh-space box by (frame^-1 * renderer), so the frame's yaw does not inflate it.</summary>
        private static Bounds MeshLocalBounds(Transform frame, Renderer r)
        {
            Bounds src;
            var mf = r.GetComponent<MeshFilter>();
            var smr = r as SkinnedMeshRenderer;
            if (smr != null && smr.sharedMesh != null) src = smr.sharedMesh.bounds;
            else if (mf != null && mf.sharedMesh != null) src = mf.sharedMesh.bounds;
            else src = r.bounds;
            Matrix4x4 m = frame.worldToLocalMatrix * r.transform.localToWorldMatrix;
            Vector3 min = src.min, max = src.max;
            Bounds outBounds = new Bounds();
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                Vector3 p = m.MultiplyPoint3x4(c);
                if (i == 0) outBounds = new Bounds(p, Vector3.zero);
                else outBounds.Encapsulate(p);
            }
            return outBounds;
        }

        private static object InvokePrivate(object target, string method, object[] args)
        {
            if (target == null) return null;
            MethodInfo mi = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (mi == null) { Debug.LogWarning("[LayoutQA] missing method " + method); return null; }
            return mi.Invoke(target, args);
        }

        private static void WriteStatus(string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StatusPath));
            File.WriteAllText(StatusPath, text);
        }
    }
}
#endif
