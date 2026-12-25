// AssistantPanelBuilder.cs —— 一键把 AI 助教面板摆进场景（编辑器工具）
// 逻辑层（Scripts/Assistant、Scripts/Net）早就备好，但工程里没有 Canvas / prefab，
// 所以面板根本不存在。本工具负责「搭界面 + 挂脚本 + 连引用 + 中文字体」，一步到位。
//
// 两个入口：
//   BuildItVR → 创建 AI 助教面板（桌面/录屏）        Screen Space，答辩录屏、桌面调试用
//   BuildItVR → 创建 AI 助教面板（VR 世界空间·实验）  挂在主相机前 1.2m，头显里能看见
//
// 本次优化：
//   1. 答案区改为 ScrollRect + RectMask2D + ContentSizeFitter，长回答可滚动不被截断；
//   2. 顶部加色条、输入框加占位提示、状态行与答案按来源着色（配合 AssistantPanel）；
//   3. 面板尺寸/间距重排，标题 26pt、答案 21pt，1920x1080 与头显里都不糊；
//   4. 新增 VR 世界空间变体（实验），同一套脚本无需改动。
//
// 位置：Assets/_Project/Scripts/Editor/AssistantPanelBuilder.cs
#if UNITY_EDITOR
using System;
using System.IO;
using System.Net;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using BuildItVR.Assistant;
using BuildItVR.Net;

namespace BuildItVR.EditorTools
{
    public static class AssistantPanelBuilder
    {
        const string PrefabPath = "Assets/_Project/Art/Assistant_UI.prefab";
        const string WorldPrefabPath = "Assets/_Project/Art/Assistant_UI_VR.prefab";
        internal const string ConfigPath = "Assets/_Project/Settings/ServerConfig.asset";
        internal const string FontPath = "Assets/_Project/Art/Fonts/SimHei.ttf";
        const string RootName = "AI_Assistant";
        const string WorldRootName = "AI_Assistant_VR";

        const float PanelWidth = 560f;
        const float PanelHeight = 540f;
        const float InnerWidth = PanelWidth - 48f;

        [MenuItem("BuildItVR/创建 AI 助教面板（桌面/录屏）", false, 20)]
        public static void BuildPanel()
        {
            Build(false);
        }

        [MenuItem("BuildItVR/创建 AI 助教面板（VR 世界空间·实验）", false, 21)]
        public static void BuildPanelWorldSpace()
        {
            Build(true);
        }

        static void Build(bool worldSpace)
        {
            string rootName = worldSpace ? WorldRootName : RootName;
            string prefabPath = worldSpace ? WorldPrefabPath : PrefabPath;

            var existing = GameObject.Find(rootName);
            if (existing != null)
            {
                if (!EditorUtility.DisplayDialog("已经有了",
                        "场景里已有 " + rootName + "，要重新生成吗？", "重新生成", "取消"))
                {
                    return;
                }
                UnityEngine.Object.DestroyImmediate(existing);
            }

            Font font = EnsureCjkFont();
            if (font == null)
            {
                EditorUtility.DisplayDialog("缺中文字体",
                    "没找到可用的中文字体（SimHei / Deng / SimKai）。\n" +
                    "请手动把 C:\\Windows\\Fonts\\simhei.ttf 拖进 Assets/_Project/Art/Fonts/ 后重试。",
                    "知道了");
                return;
            }

            EnsureEventSystem();
            ServerConfig config = EnsureServerConfig();

            // ---------- 根：Canvas ----------
            var root = new GameObject(rootName, typeof(Canvas), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            var rootRt = root.GetComponent<RectTransform>();

            if (worldSpace)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                rootRt.sizeDelta = new Vector2(PanelWidth, PanelHeight);

                Camera cam = Camera.main != null ? Camera.main : UnityEngine.Object.FindObjectOfType<Camera>();
                if (cam == null)
                {
                    EditorUtility.DisplayDialog("没有相机",
                        "场景里找不到 Camera。\n世界空间面板要挂在相机前，请先在场景里放一台主相机（或直接按 Play 生成默认相机）。",
                        "知道了");
                    UnityEngine.Object.DestroyImmediate(root);
                    return;
                }

                rootRt.SetParent(cam.transform, false);
                rootRt.localPosition = new Vector3(0f, -0.06f, 1.2f);
                rootRt.localRotation = Quaternion.identity;
                rootRt.localScale = Vector3.one * 0.0016f;
                canvas.worldCamera = cam;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;

                var scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }
            canvas.sortingOrder = 100;

            // ---------- 面板底板 ----------
            var panelGo = NewChild("Panel", root.transform);
            var panelImg = panelGo.AddComponent<Image>();
            panelImg.color = new Color(0.06f, 0.08f, 0.12f, 0.95f);
            var panelRt = panelGo.GetComponent<RectTransform>();

            if (worldSpace)
            {
                Stretch(panelRt, 0f, 0f, 0f, 0f);
            }
            else
            {
                panelRt.anchorMin = new Vector2(1f, 0f);
                panelRt.anchorMax = new Vector2(1f, 0f);
                panelRt.pivot = new Vector2(1f, 0f);
                panelRt.anchoredPosition = new Vector2(-36f, 36f);
                panelRt.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            }

            // 顶部色条
            var accentGo = NewChild("Accent", panelGo.transform);
            var accentImg = accentGo.AddComponent<Image>();
            accentImg.color = new Color(0.20f, 0.48f, 0.85f, 1f);
            accentImg.raycastTarget = false;
            var accentRt = accentGo.GetComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0f, 1f);
            accentRt.anchorMax = new Vector2(1f, 1f);
            accentRt.pivot = new Vector2(0.5f, 1f);
            accentRt.anchoredPosition = Vector2.zero;
            accentRt.sizeDelta = new Vector2(0f, 4f);

            var title = MakeText(panelGo.transform, "Title", "AI 助教 · 小装", 26,
                new Color(0.95f, 0.96f, 0.98f), font);
            Place(title.rectTransform, new Vector2(24f, 470f), new Vector2(InnerWidth, 34f));

            var status = MakeText(panelGo.transform, "Status", "", 17,
                new Color(0.72f, 0.76f, 0.84f), font);
            Place(status.rectTransform, new Vector2(24f, 438f), new Vector2(InnerWidth, 22f));

            // ---------- 答案区（可滚动）----------
            var answerArea = NewChild("AnswerArea", panelGo.transform);
            var areaImg = answerArea.AddComponent<Image>();
            areaImg.color = new Color(0.02f, 0.03f, 0.05f, 0.85f);
            Place(answerArea.GetComponent<RectTransform>(), new Vector2(24f, 152f), new Vector2(InnerWidth, 272f));

            var scroll = answerArea.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 24f;
            scroll.inertia = false;

            var viewport = NewChild("Viewport", answerArea.transform);
            var viewportRt = viewport.GetComponent<RectTransform>();
            Stretch(viewportRt, 10f, 10f, 10f, 10f);
            viewport.AddComponent<RectMask2D>();
            scroll.viewport = viewportRt;

            var content = NewChild("Content", viewport.transform);
            var contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);

            var layout = content.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = contentRt;

            var answer = MakeText(content.transform, "AnswerText",
                "问一句装机问题，例如：内存该插哪两个槽？", 21,
                new Color(0.92f, 0.94f, 0.97f), font);
            answer.verticalOverflow = VerticalWrapMode.Overflow;

            // ---------- 输入框 ----------
            var inputGo = NewChild("Input", panelGo.transform);
            var inputBg = inputGo.AddComponent<Image>();
            inputBg.color = new Color(0.97f, 0.97f, 0.98f, 0.98f);
            Place(inputGo.GetComponent<RectTransform>(), new Vector2(24f, 88f), new Vector2(InnerWidth, 52f));

            var inputText = MakeText(inputGo.transform, "Text", "", 20,
                new Color(0.10f, 0.11f, 0.14f), font);
            Stretch(inputText.rectTransform, 14f, 8f, 14f, 8f);
            inputText.alignment = TextAnchor.MiddleLeft;

            var placeholder = MakeText(inputGo.transform, "Placeholder",
                "问点什么…（例：内存该插哪两个槽？）", 20,
                new Color(0.55f, 0.57f, 0.62f), font);
            Stretch(placeholder.rectTransform, 14f, 8f, 14f, 8f);
            placeholder.alignment = TextAnchor.MiddleLeft;

            var input = inputGo.AddComponent<InputField>();
            input.targetGraphic = inputBg;
            input.textComponent = inputText;
            input.placeholder = placeholder;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 200;
            input.text = string.Empty;

            // ---------- 发送按钮 ----------
            var btnGo = NewChild("AskButton", panelGo.transform);
            var btnImg = btnGo.AddComponent<Image>();
            btnImg.color = new Color(0.20f, 0.48f, 0.85f, 1f);
            Place(btnGo.GetComponent<RectTransform>(), new Vector2(24f, 22f), new Vector2(InnerWidth, 54f));

            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = btnImg;
            var colors = btn.colors;
            colors.disabledColor = new Color(0.20f, 0.48f, 0.85f, 0.45f);
            btn.colors = colors;

            var btnLabel = MakeText(btnGo.transform, "Label", "问一下（回车发送 · 空格跳过打字）", 20, Color.white, font);
            Stretch(btnLabel.rectTransform, 8f, 6f, 8f, 6f);
            btnLabel.alignment = TextAnchor.MiddleCenter;

            // ---------- 挂现有逻辑脚本 ----------
            var chat = root.AddComponent<AIChatClient>();
            var panel = root.AddComponent<AssistantPanel>();

            var chatSo = new SerializedObject(chat);
            chatSo.FindProperty("config").objectReferenceValue = config;
            chatSo.ApplyModifiedPropertiesWithoutUndo();

            var panelSo = new SerializedObject(panel);
            panelSo.FindProperty("client").objectReferenceValue = chat;
            panelSo.FindProperty("questionInput").objectReferenceValue = input;
            panelSo.FindProperty("askButton").objectReferenceValue = btn;
            panelSo.FindProperty("answerText").objectReferenceValue = answer;
            panelSo.FindProperty("statusText").objectReferenceValue = status;
            panelSo.FindProperty("answerScroll").objectReferenceValue = scroll;
            panelSo.FindProperty("currentStep").intValue = 1;
            panelSo.ApplyModifiedPropertiesWithoutUndo();

            // ---------- 存预制体 ----------
            EnsureFolder(Path.GetDirectoryName(prefabPath).Replace('\\', '/'));
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = root;
            EditorGUIUtility.PingObject(root);

            EditorUtility.DisplayDialog("搞定",
                "已生成并保存：\n" + prefabPath +
                "\n\n下一步：\n" +
                "1. 起后端（见 docs/AI助教面板-联调说明.md）\n" +
                "2. 菜单 BuildItVR → 检查后端连接\n" +
                "3. 按 Play，输入「内存插哪两个槽？」回车" +
                (worldSpace ? "\n\n注意：世界空间面板伸手点不到，需要 XR 射线交互（下一步再接）。" : ""),
                "好");
        }

        // ---------- 检查后端 ----------
        [MenuItem("BuildItVR/检查后端连接", false, 22)]
        public static void CheckBackend()
        {
            const string url = "http://127.0.0.1:8000/api/v1/health";
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = 3000;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var reader = new StreamReader(resp.GetResponseStream()))
                {
                    EditorUtility.DisplayDialog("后端在线", reader.ReadToEnd(), "好");
                }
            }
            catch (Exception e)
            {
                EditorUtility.DisplayDialog("连不上后端",
                    "错误：" + e.Message +
                    "\n\n先把后端起来：\nD:\\github-work\\universe_work\\server 目录运行 run.bat\n" +
                    "或命令行：uvicorn app.main:app --host 127.0.0.1 --port 8000", "知道了");
            }
        }

        // ---------- 工具函数 ----------
        internal static GameObject NewChild(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        internal static Text MakeText(Transform parent, string name, string content, int size, Color color, Font font)
        {
            var go = NewChild(name, parent);
            var t = go.AddComponent<Text>();
            t.text = content;
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.lineSpacing = 1.15f;
            return t;
        }

        internal static void Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        internal static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        internal static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        internal static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(parent)) return;
            parent = parent.Replace('\\', '/');
            EnsureFolder(parent);
            if (!AssetDatabase.IsValidFolder(path))
            {
                AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
            }
        }

        internal static ServerConfig EnsureServerConfig()
        {
            var existing = AssetDatabase.LoadAssetAtPath<ServerConfig>(ConfigPath);
            if (existing != null) return existing;

            EnsureFolder(Path.GetDirectoryName(ConfigPath).Replace('\\', '/'));
            var config = ScriptableObject.CreateInstance<ServerConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<ServerConfig>(ConfigPath);
        }

        /// <summary>把系统中文字体复制进工程，作为动态字体资产（否则 uGUI 中文全是方块）。</summary>
        internal static Font EnsureCjkFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (existing != null) return existing;

            string[] candidates =
            {
                @"C:\Windows\Fonts\simhei.ttf",
                @"C:\Windows\Fonts\Deng.ttf",
                @"C:\Windows\Fonts\simkai.ttf"
            };

            string src = null;
            foreach (var c in candidates)
            {
                if (File.Exists(c)) { src = c; break; }
            }
            if (src == null) return null;

            EnsureFolder(Path.GetDirectoryName(FontPath).Replace('\\', '/'));
            File.Copy(src, FontPath, true);
            AssetDatabase.ImportAsset(FontPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(FontPath) as TrueTypeFontImporter;
            if (importer != null)
            {
                importer.fontTextureCase = FontTextureCase.Dynamic;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        }
    }
}
#endif
