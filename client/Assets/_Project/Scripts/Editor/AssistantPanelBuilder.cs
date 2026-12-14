// AssistantPanelBuilder.cs —— 一键把 AI 助教面板摆进场景（编辑器工具）
// 为什么需要它：Scripts/Assistant、Scripts/Net 里的逻辑代码早就写好了，
//   但工程里没有任何 Canvas / prefab 实例，所以面板根本不存在。
// 这个工具负责「搭界面 + 挂脚本 + 连引用 + 处理中文字体」，一步到位。
//
// 用法：Unity 菜单 → BuildItVR → 创建 AI 助教面板（正式）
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
        const string ConfigPath = "Assets/_Project/Settings/ServerConfig.asset";
        const string FontPath = "Assets/_Project/Art/Fonts/SimHei.ttf";
        const string RootName = "AI_Assistant";

        [MenuItem("BuildItVR/创建 AI 助教面板（正式）", false, 20)]
        public static void BuildPanel()
        {
            var existing = GameObject.Find(RootName);
            if (existing != null)
            {
                if (!EditorUtility.DisplayDialog("已经有了",
                        "场景里已有 " + RootName + "，要重新生成吗？", "重新生成", "取消"))
                    return;
                UnityEngine.Object.DestroyImmediate(existing);
            }

            Font font = EnsureCjkFont();
            if (font == null)
            {
                EditorUtility.DisplayDialog("缺中文字体",
                    "没有找到可用的中文字体（SimHei / Deng）。\n" +
                    "请手动把 C:\\Windows\\Fonts\\simhei.ttf 拖进 Assets/_Project/Art/Fonts/ 后重试。",
                    "知道了");
                return;
            }

            EnsureEventSystem();
            ServerConfig config = EnsureServerConfig();

            // ---------- 根：Canvas ----------
            var root = new GameObject(RootName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // ---------- 面板底板（右下角）----------
            var panelGo = NewChild("Panel", root.transform);
            var panelImg = panelGo.AddComponent<Image>();
            panelImg.color = new Color(0.07f, 0.09f, 0.13f, 0.94f);
            var panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(1f, 0f);
            panelRt.anchorMax = new Vector2(1f, 0f);
            panelRt.pivot = new Vector2(1f, 0f);
            panelRt.anchoredPosition = new Vector2(-36f, 36f);
            panelRt.sizeDelta = new Vector2(520f, 470f);

            var title = MakeText(panelGo.transform, "Title", "AI 助教 · 小装", 26,
                new Color(0.95f, 0.96f, 0.98f), font);
            Place(title.rectTransform, new Vector2(20f, 412f), new Vector2(480f, 36f));

            var status = MakeText(panelGo.transform, "Status", "连接中…", 18,
                new Color(0.75f, 0.78f, 0.85f), font);
            Place(status.rectTransform, new Vector2(20f, 380f), new Vector2(480f, 24f));

            // ---------- 答案区 ----------
            var answerBg = NewChild("AnswerArea", panelGo.transform);
            var answerImg = answerBg.AddComponent<Image>();
            answerImg.color = new Color(0.03f, 0.04f, 0.06f, 0.85f);
            Place(answerBg.GetComponent<RectTransform>(), new Vector2(20f, 150f), new Vector2(480f, 214f));

            var answer = MakeText(answerBg.transform, "AnswerText", "问一句装机问题，比如：内存插哪两个槽？", 21,
                new Color(0.92f, 0.94f, 0.97f), font);
            Stretch(answer.rectTransform, 14f, 14f, 14f, 14f);

            // ---------- 输入框 ----------
            var inputGo = NewChild("Input", panelGo.transform);
            var inputBg = inputGo.AddComponent<Image>();
            inputBg.color = new Color(0.97f, 0.97f, 0.98f, 0.98f);
            Place(inputGo.GetComponent<RectTransform>(), new Vector2(20f, 84f), new Vector2(480f, 54f));

            var inputText = MakeText(inputGo.transform, "Text", "", 20,
                new Color(0.10f, 0.11f, 0.14f), font);
            Stretch(inputText.rectTransform, 14f, 8f, 14f, 8f);
            inputText.alignment = TextAnchor.MiddleLeft;

            var placeholder = MakeText(inputGo.transform, "Placeholder", "问点什么…（例：内存该插哪两个槽？）", 20,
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
            Place(btnGo.GetComponent<RectTransform>(), new Vector2(20f, 16f), new Vector2(480f, 56f));

            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = btnImg;

            var btnLabel = MakeText(btnGo.transform, "Label", "问一下（或在输入框按回车）", 20, Color.white, font);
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
            panelSo.FindProperty("currentStep").intValue = 1;
            panelSo.ApplyModifiedPropertiesWithoutUndo();

            // ---------- 存预制体 ----------
            EnsureFolder(Path.GetDirectoryName(PrefabPath).Replace('\\', '/'));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = root;
            EditorGUIUtility.PingObject(root);

            EditorUtility.DisplayDialog("搞定",
                "面板已生成并保存为：\n" + PrefabPath +
                "\n\n下一步：\n1. 启动后端（见 docs 里的联调说明）\n" +
                "2. 菜单 BuildItVR → 检查后端连接\n" +
                "3. 按 Play，输入「内存插哪两个槽？」回车", "好");
        }

        // ---------- 检查后端 ----------
        [MenuItem("BuildItVR/检查后端连接", false, 21)]
        public static void CheckBackend()
        {
            string url = "http://127.0.0.1:8000/api/v1/health";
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
        static GameObject NewChild(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        static Text MakeText(Transform parent, string name, string content, int size, Color color, Font font)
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
            return t;
        }

        static void Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(parent)) return;
            parent = parent.Replace('\\', '/');
            EnsureFolder(parent);
            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static ServerConfig EnsureServerConfig()
        {
            var existing = AssetDatabase.LoadAssetAtPath<ServerConfig>(ConfigPath);
            if (existing != null) return existing;

            EnsureFolder(Path.GetDirectoryName(ConfigPath).Replace('\\', '/'));
            var config = ScriptableObject.CreateInstance<ServerConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<ServerConfig>(ConfigPath);
        }

        /// <summary>把系统中文字体复制进工程，作为动态字体资产（否则中文全是方块）。</summary>
        static Font EnsureCjkFont()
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
