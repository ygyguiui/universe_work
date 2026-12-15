using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using BuildItVR.Core;
using BuildItVR.UI;

namespace BuildItVR.EditorTools
{
    /// <summary>
    /// 一键搭建"最小交互闭环"（主板 → CPU → 散热器 → 内存 → 显卡）。
    /// 幂等：重复执行会先清理上次生成的对象再重建，不会碰美术场景里已有的东西。
    /// 菜单：BuildItVR/搭建最小交互闭环（5 步）
    /// </summary>
    public static class VrBuildTools
    {
        private const string PartsDir = "Assets/Data/Parts";
        private const string StepsDir = "Assets/Data/Steps";
        private const string SetupPrefabPath = "Assets/XR_Samples/Starter Assets/Prefabs/XR Interaction Setup.prefab";
        private const string SimPrefabPath = "Assets/XR_Samples/XR Device Simulator/XR Device Simulator.prefab";
        private const string CaseName = "white_pc_case_new";

        private class PartCfg
        {
            public string partId;
            public string displayName;
            public string spec;
            public string knowledge;
            public string shortHint;
            public string socketTag;
            public string prefabPath;
            public float targetMaxDim;
            public float angleTolerance = 30f;
            // 零件原生坐标轴到世界坐标轴的映射（列向量 = 原生 X/Y/Z 轴指向）
            public Vector3 cx, cy, cz;
            // 期望的"视觉中心"位置：桌面摆放位置 / 机箱内插槽位置
            public Vector3 deskCenter;
            public Vector3 socketCenter;
            public float socketRadius = 0.11f;
        }

        private class StepCfg
        {
            public string fileName;
            public int stepIndex;
            public string title;
            public string hint;
            public string errorTip;
            public string[] required;
            public string[] prereq;
        }

        [MenuItem("BuildItVR/搭建最小交互闭环（5 步）")]
        public static void BuildMinimalLoop()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                Debug.LogError("[VrBuildTools] 没有打开场景，先打开 Assets/Scenes/SampleScene.unity");
                return;
            }

            EnsureFolder(PartsDir);
            EnsureFolder(StepsDir);

            // ---------- 0. 清理上次生成的对象 ----------
            CleanupOldObjects();
            DisableOldCamera();

            // 房间隔断墙横穿工作台/机箱（x≈5.8, z 2.3..8.26），不停用的话会挡在玩家和桌子之间
            var blockerWall = GameObject.Find("_OriginalScene")?.transform.Find("_Walls/Wall_Simple_03_Long (1)");
            if (blockerWall != null) blockerWall.gameObject.SetActive(false);

            var caseGo = GameObject.Find(CaseName);
            if (caseGo == null) { Debug.LogError("[VrBuildTools] 找不到机箱 " + CaseName); return; }

            // 机箱自带的 Motherboard 先藏起来，等玩家把主板装进去再显示（避免两块主板重叠）
            var builtInMobo = caseGo.transform.Find("Motherboard");
            if (builtInMobo != null) builtInMobo.gameObject.SetActive(false);

            // ---------- 1. VR Rig + 模拟器 ----------
            var setupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SetupPrefabPath);
            if (setupPrefab == null) { Debug.LogError("[VrBuildTools] 找不到 " + SetupPrefabPath); return; }
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(setupPrefab);
            rig.name = "XR Interaction Setup";
            // 站到工作台长边（-Z 侧）面向 +Z：机箱正面朝玩家，零件在右手边桌面一字排开
            rig.transform.position = new Vector3(6.15f, 0f, 3.25f);
            rig.transform.rotation = Quaternion.identity;

            // 编辑器里没头显时，把眼睛高度垫到 ~1.45m
            var xrOrigin = rig.transform.Find("XR Origin (XR Rig)");
            if (xrOrigin != null)
            {
                var offset = xrOrigin.Find("Camera Offset");
                if (offset != null)
                {
                    var lp = offset.localPosition;
                    offset.localPosition = new Vector3(lp.x, 1.45f, lp.z);
                }
            }
            foreach (var cam in rig.GetComponentsInChildren<Camera>(true))
                cam.gameObject.tag = "MainCamera";

            var simPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimPrefabPath);
            if (simPrefab != null)
            {
                var sim = (GameObject)PrefabUtility.InstantiatePrefab(simPrefab);
                sim.name = "XR Device Simulator";
            }
            else Debug.LogWarning("[VrBuildTools] 找不到 XR Device Simulator 预制体，编辑器里将无法用键鼠模拟手柄");

            // ---------- 2. 步骤状态机 ----------
            var flowGo = new GameObject("VR_Flow");
            var flow = flowGo.AddComponent<AssemblyFlowController>();

            var partCfgs = BuildPartConfigs();
            var stepCfgs = BuildStepConfigs();

            // ---------- 3. 数据资产 ----------
            var partDefs = new Dictionary<string, PartDefinition>();
            foreach (var pc in partCfgs)
                partDefs[pc.partId] = GetOrCreatePart(pc);

            var stepDefs = new List<StepDefinition>();
            foreach (var sc in stepCfgs)
                stepDefs.Add(GetOrCreateStep(sc));

            // 写入 flow.steps
            var flowSo = new SerializedObject(flow);
            var stepsProp = flowSo.FindProperty("steps");
            stepsProp.arraySize = stepDefs.Count;
            for (int i = 0; i < stepDefs.Count; i++)
                stepsProp.GetArrayElementAtIndex(i).objectReferenceValue = stepDefs[i];
            flowSo.ApplyModifiedPropertiesWithoutUndo();

            // ---------- 4. 桌面零件 ----------
            var partsRoot = new GameObject("VR_Parts_Workbench").transform;
            foreach (var pc in partCfgs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(pc.prefabPath);
                if (prefab == null) { Debug.LogError("[VrBuildTools] 找不到零件 prefab: " + pc.prefabPath); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.name = "Part_" + pc.partId;
                go.transform.SetParent(partsRoot, false);

                // 关掉零件里可能带的相机/音频监听（参考工程的商店预览残留）
                foreach (var c in go.GetComponentsInChildren<Camera>(true)) c.enabled = false;
                foreach (var al in go.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(al);

                Quaternion rot = Basis(pc.cx, pc.cy, pc.cz);
                var place = MeasureAndPlace(go, rot, pc.targetMaxDim, pc.deskCenter);
                AddGrabbable(go, partDefs[pc.partId], place);
            }

            // 桌面碰撞板，防止零件在 Play 时穿过桌子掉下去
            var deskCol = new GameObject("VR_DeskCollider");
            deskCol.transform.position = new Vector3(6.29f, 0.82f, 4.77f);
            var bc = deskCol.AddComponent<BoxCollider>();
            bc.size = new Vector3(2.08f, 0.04f, 0.92f);

            // ---------- 5. 插槽 ----------
            var socketsRoot = new GameObject("VR_Sockets").transform;
            socketsRoot.SetParent(caseGo.transform, false);
            socketsRoot.localPosition = Vector3.zero;
            socketsRoot.localRotation = Quaternion.identity;

            foreach (var pc in partCfgs)
            {
                var def = partDefs[pc.partId];
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(pc.prefabPath);
                if (prefab == null) continue;

                // 量一次尺寸与几何中心偏移（临时实例，量完销毁）
                var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                probe.transform.position = new Vector3(2000f, 0f, 0f);
                probe.transform.rotation = Quaternion.identity;
                probe.transform.localScale = Vector3.one;
                Bounds pb; bool ok = TryGetBounds(probe, out pb);
                Object.DestroyImmediate(probe);

                Quaternion rot = Basis(pc.cx, pc.cy, pc.cz);
                Vector3 centerOffset = ok ? pb.center - new Vector3(2000f, 0f, 0f) : Vector3.zero;
                float maxDim = ok ? Mathf.Max(pb.size.x, Mathf.Max(pb.size.y, pb.size.z)) : 1f;
                float factor = maxDim > 0.0001f ? pc.targetMaxDim / maxDim : 1f;
                Vector3 rootPos = pc.socketCenter - rot * (centerOffset * factor);

                var sockGo = new GameObject("Socket_" + pc.partId);
                sockGo.transform.SetParent(socketsRoot, true);
                sockGo.transform.position = rootPos;
                sockGo.transform.rotation = rot;

                var sphere = sockGo.AddComponent<SphereCollider>();
                sphere.isTrigger = true;
                sphere.center = centerOffset * factor;
                sphere.radius = pc.socketRadius;

                var socket = sockGo.AddComponent<PartSocket>();
                socket.socketTag = pc.socketTag;
                socket.checkOrientation = true;
                var sockSo = new SerializedObject(socket);
                var flowProp = sockSo.FindProperty("flow");
                if (flowProp != null) flowProp.objectReferenceValue = flow;
                sockSo.ApplyModifiedPropertiesWithoutUndo();

                var attach = new GameObject("Attach").transform;
                attach.SetParent(sockGo.transform, false);
                attach.localPosition = Vector3.zero;
                attach.localRotation = Quaternion.identity;
                socket.attachTransform = attach;
            }

            // ---------- 6. HUD ----------
            BuildHud(flow);

            // ---------- 7. 保存 ----------
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[VrBuildTools] 最小交互闭环搭建完成");
        }

        // ================= 配置 =================

        private static List<PartCfg> BuildPartConfigs()
        {
            var list = new List<PartCfg>();

            // 玩家站在工作台长边（-Z 侧）面向 +Z，画面左侧 +Z 是房间南墙。
            // 所有零件都摆成"正面（大面）朝玩家"：薄轴统一映射到世界 Z。
            // 机箱 white_pc_case_new 占桌面 x[5.71..6.14]，桌面左侧窄条 x[5.25..5.71] 放主板，
            // 右侧 x[6.14..7.33] 放 CPU / 散热器 / 内存 / 显卡。

            // 主板：原生 (X 宽, Y 高, Z 薄) → 薄轴→Z，竖立朝玩家
            list.Add(new PartCfg
            {
                partId = "motherboard",
                displayName = "主板",
                spec = "ATX 主板，整机的骨架",
                knowledge = "主板是整机的骨架，CPU、内存、显卡都通过插槽与它连接，先把它固定到机箱里。",
                shortHint = "先把主板装进机箱",
                socketTag = "socket_mobo",
                prefabPath = "Assets/resources/Prefabs/Components/Motherboard/Default_Motherboard.prefab",
                targetMaxDim = 0.44f,
                cx = new Vector3(1, 0, 0), cy = new Vector3(0, 1, 0), cz = new Vector3(0, 0, 1),
                deskCenter = new Vector3(5.47f, 1.04f, 4.77f),
                socketCenter = new Vector3(5.93f, 1.27f, 4.85f),
                socketRadius = 0.16f
            });

            // CPU：原生 (薄 X, 高 Y, 宽 Z) → 薄轴→Z，正面朝玩家
            list.Add(new PartCfg
            {
                partId = "cpu",
                displayName = "CPU 处理器",
                spec = "桌面级中央处理器",
                knowledge = "CPU 插槽和 CPU 上有防呆三角，方向反了放不进去，强行压会弯针脚。",
                shortHint = "拿起 CPU，对准主板上的 CPU 插槽",
                socketTag = "socket_cpu",
                prefabPath = "Assets/resources/Prefabs/Components/CPU/Default_Cpu.prefab",
                targetMaxDim = 0.06f,
                angleTolerance = 25f,
                cx = new Vector3(0, 0, 1), cy = new Vector3(0, 1, 0), cz = new Vector3(-1, 0, 0),
                deskCenter = new Vector3(6.38f, 0.87f, 4.45f),
                socketCenter = new Vector3(5.99f, 1.36f, 4.78f),
                socketRadius = 0.08f
            });

            // 散热器：原生 (X 宽, Y 薄, Z 深) → 薄轴→Z，风扇面朝玩家
            list.Add(new PartCfg
            {
                partId = "cooler",
                displayName = "CPU 散热器",
                spec = "风冷散热器",
                knowledge = "散热器必须压在已经装好的 CPU 上，中间还要涂硅脂，否则热量带不走。",
                shortHint = "把散热器扣在 CPU 上方",
                socketTag = "socket_cooler",
                prefabPath = "Assets/resources/Prefabs/Components/Fans/cpuFan.prefab",
                targetMaxDim = 0.24f,
                cx = new Vector3(1, 0, 0), cy = new Vector3(0, 0, 1), cz = new Vector3(0, -1, 0),
                deskCenter = new Vector3(6.90f, 0.96f, 4.50f),
                socketCenter = new Vector3(5.99f, 1.36f, 4.72f),
                socketRadius = 0.11f
            });

            // 内存：原生 (长 X, 高 Y, 薄 Z) → 长轴竖直、薄轴→Z，正面朝玩家
            list.Add(new PartCfg
            {
                partId = "ram",
                displayName = "内存条",
                spec = "DDR 内存",
                knowledge = "内存条金手指有一个防呆缺口，要和插槽凸起对齐，方向反了插不进去。",
                shortHint = "把内存条垂直插进内存插槽",
                socketTag = "socket_ram",
                prefabPath = "Assets/resources/Prefabs/Components/RAM/Default_Ram.prefab",
                targetMaxDim = 0.15f,
                angleTolerance = 25f,
                cx = new Vector3(0, 1, 0), cy = new Vector3(-1, 0, 0), cz = new Vector3(0, 0, 1),
                deskCenter = new Vector3(6.38f, 0.915f, 4.95f),
                socketCenter = new Vector3(6.07f, 1.30f, 4.79f),
                socketRadius = 0.08f
            });

            // 显卡：原生 (薄 X, 长 Y, 高 Z) → 薄轴→Z、长轴水平沿 X，正面朝玩家
            list.Add(new PartCfg
            {
                partId = "gpu",
                displayName = "独立显卡",
                spec = "PCIe 独立显卡",
                knowledge = "显卡插在主板最长的 PCIe x16 插槽上，插到底会听到卡扣咔哒声。",
                shortHint = "拿起显卡，对准 PCIe 插槽水平推入",
                socketTag = "socket_gpu",
                prefabPath = "Assets/resources/Prefabs/Components/GPU/Default_2060.prefab",
                targetMaxDim = 0.30f,
                cx = new Vector3(0, 0, 1), cy = new Vector3(1, 0, 0), cz = new Vector3(0, 1, 0),
                deskCenter = new Vector3(6.84f, 0.915f, 4.98f),
                socketCenter = new Vector3(5.95f, 1.16f, 4.78f),
                socketRadius = 0.11f
            });

            return list;
        }

        private static List<StepCfg> BuildStepConfigs()
        {
            return new List<StepCfg>
            {
                new StepCfg { fileName = "Step_01_Motherboard", stepIndex = 0, title = "主板入箱",
                    hint = "拿起桌上的主板，对准机箱内的主板位放下",
                    errorTip = "先装主板：其他零件都装在主板上。", required = new[] { "motherboard" }, prereq = new string[0] },
                new StepCfg { fileName = "Step_02_CPU", stepIndex = 1, title = "装 CPU",
                    hint = "拿起 CPU，对准主板上的 CPU 插槽放入",
                    errorTip = "顺序不对：先装主板，再装 CPU。", required = new[] { "cpu" }, prereq = new[] { "motherboard" } },
                new StepCfg { fileName = "Step_03_Cooler", stepIndex = 2, title = "装散热器",
                    hint = "拿起散热器，扣在已装好的 CPU 上方",
                    errorTip = "顺序不对：先装 CPU，才能压上散热器。", required = new[] { "cooler" }, prereq = new[] { "motherboard", "cpu" } },
                new StepCfg { fileName = "Step_04_RAM", stepIndex = 3, title = "装内存",
                    hint = "拿起内存条，垂直插进内存插槽",
                    errorTip = "顺序不对：先装好主板，再插内存。", required = new[] { "ram" }, prereq = new[] { "motherboard" } },
                new StepCfg { fileName = "Step_05_GPU", stepIndex = 4, title = "装显卡",
                    hint = "拿起显卡，对准 PCIe 插槽水平推入",
                    errorTip = "顺序不对：先把前面的零件装完，再装显卡。", required = new[] { "gpu" }, prereq = new[] { "motherboard", "cpu", "cooler", "ram" } },
            };
        }

        // ================= 数据资产 =================

        private static PartDefinition GetOrCreatePart(PartCfg pc)
        {
            string path = PartsDir + "/Part_" + pc.partId + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<PartDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<PartDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }
            def.partId = pc.partId;
            def.displayName = pc.displayName;
            def.spec = pc.spec;
            def.knowledge = pc.knowledge;
            def.socketTag = pc.socketTag;
            def.correctLocalEuler = Vector3.zero;
            def.angleTolerance = pc.angleTolerance;
            def.shortHint = pc.shortHint;
            EditorUtility.SetDirty(def);
            return def;
        }

        private static StepDefinition GetOrCreateStep(StepCfg sc)
        {
            string path = StepsDir + "/" + sc.fileName + ".asset";
            var def = AssetDatabase.LoadAssetAtPath<StepDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<StepDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }
            def.stepIndex = sc.stepIndex;
            def.title = sc.title;
            def.hint = sc.hint;
            def.errorTip = sc.errorTip;
            def.requiredPartIds = sc.required;
            def.prerequisitePartIds = sc.prereq;
            def.quickQuestions = new string[0];
            EditorUtility.SetDirty(def);
            return def;
        }

        // ================= 场景对象 =================

        private struct Placement
        {
            public Vector3 rootPos;
            public Quaternion rot;
            public float factor;
            public Vector3 centerOffset;
        }

        private static Placement MeasureAndPlace(GameObject go, Quaternion rot, float targetMaxDim, Vector3 visualCenter)
        {
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.transform.position = Vector3.zero;

            Bounds b;
            if (!TryGetBounds(go, out b))
            {
                Debug.LogWarning("[VrBuildTools] 零件没有 Renderer: " + go.name);
                go.transform.position = visualCenter;
                return new Placement { rootPos = visualCenter, rot = rot, factor = 1f, centerOffset = Vector3.zero };
            }

            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float factor = maxDim > 0.0001f ? targetMaxDim / maxDim : 1f;
            Vector3 centerOffset = b.center;
            Vector3 rootPos = visualCenter - rot * (centerOffset * factor);

            go.transform.localScale = Vector3.one * factor;
            go.transform.rotation = rot;
            go.transform.position = rootPos;

            return new Placement { rootPos = rootPos, rot = rot, factor = factor, centerOffset = centerOffset };
        }

        private static void AddGrabbable(GameObject go, PartDefinition def, Placement place)
        {
            // 零件 prefab 里有些子物体自带 Rigidbody：子碰撞体会挂到子刚体上，根刚体变成"无碰撞"直接掉穿桌子。
            // 统一清掉子刚体，只保留根节点一个 Rigidbody 给 XRGrabInteractable 用。
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true))
            {
                if (rb != null && rb.gameObject != go)
                    Object.DestroyImmediate(rb);
            }
            var rootRb = go.GetComponent<Rigidbody>();
            if (rootRb == null) rootRb = go.AddComponent<Rigidbody>();
            rootRb.useGravity = true;
            rootRb.isKinematic = false;
            if (go.GetComponentInChildren<Collider>(true) == null)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = place.centerOffset;
                box.size = Vector3.one * 0.1f;
                Debug.LogWarning("[VrBuildTools] " + go.name + " 原本没有 Collider，已补 BoxCollider（可在 Inspector 调大小）");
            }

            var gp = go.GetComponent<GrabbablePart>();
            if (gp == null) gp = go.AddComponent<GrabbablePart>();
            var so = new SerializedObject(gp);
            var defProp = so.FindProperty("definition");
            if (defProp != null) defProp.objectReferenceValue = def;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool TryGetBounds(GameObject go, out Bounds bounds)
        {
            bounds = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            return !first;
        }

        private static Quaternion Basis(Vector3 cx, Vector3 cy, Vector3 cz)
        {
            var m = Matrix4x4.identity;
            m.SetColumn(0, new Vector4(cx.x, cx.y, cx.z, 0f));
            m.SetColumn(1, new Vector4(cy.x, cy.y, cy.z, 0f));
            m.SetColumn(2, new Vector4(cz.x, cz.y, cz.z, 0f));
            return m.rotation;
        }

        private static void BuildHud(AssemblyFlowController flow)
        {
            Font font = null;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (font == null) { try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }

            var hudGo = new GameObject("VR_HUD", typeof(Canvas));
            var canvas = hudGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = hudGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(600f, 220f);
            hudGo.transform.localScale = Vector3.one * 0.0012f;
            // 悬在工作台后上方、面朝玩家（画布在 rotation=identity 时正面朝 -Z，玩家站在 -Z 侧朝 +Z 看）
            hudGo.transform.position = new Vector3(6.15f, 1.95f, 4.92f);
            hudGo.transform.rotation = Quaternion.identity;

            // 背景
            var bgGo = new GameObject("BG", typeof(Image));
            bgGo.transform.SetParent(hudGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            var bg = bgGo.GetComponent<Image>();
            bg.color = new Color(0.05f, 0.08f, 0.12f, 0.85f);

            Text title = CreateText(hudGo.transform, "Title", font, 30, FontStyle.Bold, new Color(1f, 0.86f, 0.4f, 1f),
                new Vector2(0f, 0.66f), new Vector2(1f, 1f));
            Text hint = CreateText(hudGo.transform, "Hint", font, 22, FontStyle.Normal, Color.white,
                new Vector2(0f, 0.28f), new Vector2(1f, 0.68f));
            Text msg = CreateText(hudGo.transform, "Message", font, 22, FontStyle.Normal, new Color(1f, 0.45f, 0.4f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0.3f));

            var hud = hudGo.AddComponent<FlowHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("flow").objectReferenceValue = flow;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("hintText").objectReferenceValue = hint;
            so.FindProperty("messageText").objectReferenceValue = msg;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Text CreateText(Transform parent, string name, Font font, int fontSize, FontStyle style, Color color, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = new Vector2(16f, 6f);
            rt.offsetMax = new Vector2(-16f, -6f);
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = "";
            return t;
        }

        private static void CleanupOldObjects()
        {
            string[] names = { "XR Interaction Setup", "XR Device Simulator", "VR_Flow", "VR_HUD", "VR_Parts_Workbench", "VR_DeskCollider" };
            foreach (var n in names)
            {
                foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (go != null && go.name == n && go.transform.parent == null)
                        Object.DestroyImmediate(go);
                }
            }
            // 机箱下旧的插槽容器
            var caseGo = GameObject.Find(CaseName);
            if (caseGo != null)
            {
                var oldSockets = caseGo.transform.Find("VR_Sockets");
                if (oldSockets != null) Object.DestroyImmediate(oldSockets.gameObject);
            }
        }

        private static void DisableOldCamera()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Main Camera" && root.activeSelf)
                    root.SetActive(false);
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
