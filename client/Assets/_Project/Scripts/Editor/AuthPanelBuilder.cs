// AuthPanelBuilder.cs —— 一键把「账号登录面板」摆进场景（编辑器工具）
// 与 AssistantPanelBuilder 同一套风格和布局工具：面板 420x340，
// 未登录显示 用户名/密码/昵称 + 登录/注册，登录后切成 当前账号 + 退出登录。
//
// 两个入口：
//   BuildItVR → 创建账号登录面板（桌面/录屏）        Screen Space，左上角
//   BuildItVR → 创建账号登录面板（VR 世界空间·实验）  挂在主相机左前方，头显里能看见
//
// 用法：先起后端（run.bat / start-lan.bat），再点菜单生成；按 Play 后直接登录/注册，
// 之后的提问会自动带上 token，记录记到该账号名下。
//
// 位置：Assets/_Project/Scripts/Editor/AuthPanelBuilder.cs
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using BuildItVR.Assistant;
using BuildItVR.Net;

namespace BuildItVR.EditorTools
{
    public static class AuthPanelBuilder
    {
        const string PrefabPath = "Assets/_Project/Art/Assistant_Login.prefab";
        const string WorldPrefabPath = "Assets/_Project/Art/Assistant_Login_VR.prefab";
        const string RootName = "AI_Login";
        const string WorldRootName = "AI_Login_VR";

        const float PanelWidth = 420f;
        const float PanelHeight = 340f;
        const float InnerWidth = PanelWidth - 40f;

        [MenuItem("BuildItVR/创建账号登录面板（桌面/录屏）", false, 24)]
        public static void BuildPanel()
        {
            Build(false);
        }

        [MenuItem("BuildItVR/创建账号登录面板（VR 世界空间·实验）", false, 25)]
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

            Font font = AssistantPanelBuilder.EnsureCjkFont();
            if (font == null)
            {
                EditorUtility.DisplayDialog("缺中文字体",
                    "没找到可用的中文字体（SimHei / Deng / SimKai）。\n" +
                    "请手动把 C:\\Windows\\Fonts\\simhei.ttf 拖进 Assets/_Project/Art/Fonts/ 后重试。",
                    "知道了");
                return;
            }

            AssistantPanelBuilder.EnsureEventSystem();
            ServerConfig config = AssistantPanelBuilder.EnsureServerConfig();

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

                // 放在主相机左前方，和右下的 AI 助教面板错开；不满意可在场景里直接拖。
                rootRt.SetParent(cam.transform, false);
                rootRt.localPosition = new Vector3(-0.75f, 0.10f, 1.2f);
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
            canvas.sortingOrder = 101;

            // ---------- 面板底板 ----------
            var panelGo = AssistantPanelBuilder.NewChild("Panel", root.transform);
            var panelImg = panelGo.AddComponent<Image>();
            panelImg.color = new Color(0.06f, 0.08f, 0.12f, 0.95f);
            var panelRt = panelGo.GetComponent<RectTransform>();

            if (worldSpace)
            {
                AssistantPanelBuilder.Stretch(panelRt, 0f, 0f, 0f, 0f);
            }
            else
            {
                panelRt.anchorMin = new Vector2(0f, 1f);
                panelRt.anchorMax = new Vector2(0f, 1f);
                panelRt.pivot = new Vector2(0f, 1f);
                panelRt.anchoredPosition = new Vector2(36f, -36f);
                panelRt.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            }

            // 顶部色条
            var accentGo = AssistantPanelBuilder.NewChild("Accent", panelGo.transform);
            var accentImg = accentGo.AddComponent<Image>();
            accentImg.color = new Color(0.20f, 0.48f, 0.85f, 1f);
            accentImg.raycastTarget = false;
            var accentRt = accentGo.GetComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0f, 1f);
            accentRt.anchorMax = new Vector2(1f, 1f);
            accentRt.pivot = new Vector2(0.5f, 1f);
            accentRt.anchoredPosition = Vector2.zero;
            accentRt.sizeDelta = new Vector2(0f, 4f);

            var title = AssistantPanelBuilder.MakeText(panelGo.transform, "Title", "账号登录", 22,
                new Color(0.95f, 0.96f, 0.98f), font);
            AssistantPanelBuilder.Place(title.rectTransform, new Vector2(20f, 294f), new Vector2(InnerWidth, 32f));

            // ---------- 未登录：登录 / 注册表单 ----------
            var loginForm = AssistantPanelBuilder.NewChild("LoginForm", panelGo.transform);
            AssistantPanelBuilder.Stretch(loginForm.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            var usernameInput = MakeInput(loginForm.transform, "Username",
                "用户名（3–32 位字母/数字/下划线）", font, new Vector2(20f, 232f), new Vector2(InnerWidth, 44f), false);
            var passwordInput = MakeInput(loginForm.transform, "Password",
                "密码（至少 6 位）", font, new Vector2(20f, 178f), new Vector2(InnerWidth, 44f), true);
            var displayNameInput = MakeInput(loginForm.transform, "DisplayName",
                "昵称（注册时可选，不填用用户名）", font, new Vector2(20f, 124f), new Vector2(InnerWidth, 44f), false);

            var loginButton = MakeButton(loginForm.transform, "LoginButton", "登录",
                new Color(0.20f, 0.48f, 0.85f, 1f), new Vector2(20f, 68f), new Vector2(185f, 44f), font);
            var registerButton = MakeButton(loginForm.transform, "RegisterButton", "注册新账号",
                new Color(0.28f, 0.36f, 0.50f, 1f), new Vector2(215f, 68f), new Vector2(185f, 44f), font);

            // ---------- 已登录：当前账号 + 退出 ----------
            var accountRow = AssistantPanelBuilder.NewChild("AccountRow", panelGo.transform);
            AssistantPanelBuilder.Stretch(accountRow.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            var accountText = AssistantPanelBuilder.MakeText(accountRow.transform, "AccountText", "已登录",
                20, new Color(0.92f, 0.94f, 0.97f), font);
            accountText.lineSpacing = 1.25f;
            AssistantPanelBuilder.Place(accountText.rectTransform, new Vector2(20f, 180f), new Vector2(InnerWidth, 84f));

            var hint = AssistantPanelBuilder.MakeText(accountRow.transform, "Hint",
                "登录后提问、解释和结算记录会记到你的账号名下。", 15,
                new Color(0.72f, 0.76f, 0.84f), font);
            AssistantPanelBuilder.Place(hint.rectTransform, new Vector2(20f, 130f), new Vector2(InnerWidth, 44f));

            var logoutButton = MakeButton(accountRow.transform, "LogoutButton", "退出登录",
                new Color(0.45f, 0.30f, 0.30f, 1f), new Vector2(20f, 68f), new Vector2(InnerWidth, 44f), font);

            // ---------- 状态行（共用）----------
            var status = AssistantPanelBuilder.MakeText(panelGo.transform, "Status", "未登录时仍可提问，但记录算匿名。",
                15, new Color(0.72f, 0.76f, 0.84f), font);
            AssistantPanelBuilder.Place(status.rectTransform, new Vector2(20f, 16f), new Vector2(InnerWidth, 44f));

            // ---------- 挂逻辑脚本 ----------
            var authClient = root.AddComponent<AuthClient>();
            var authSo = new SerializedObject(authClient);
            authSo.FindProperty("config").objectReferenceValue = config;
            authSo.ApplyModifiedPropertiesWithoutUndo();

            var panel = root.AddComponent<AuthPanel>();
            var panelSo = new SerializedObject(panel);
            panelSo.FindProperty("authClient").objectReferenceValue = authClient;
            panelSo.FindProperty("loginForm").objectReferenceValue = loginForm;
            panelSo.FindProperty("accountRow").objectReferenceValue = accountRow;
            panelSo.FindProperty("usernameInput").objectReferenceValue = usernameInput;
            panelSo.FindProperty("passwordInput").objectReferenceValue = passwordInput;
            panelSo.FindProperty("displayNameInput").objectReferenceValue = displayNameInput;
            panelSo.FindProperty("loginButton").objectReferenceValue = loginButton;
            panelSo.FindProperty("registerButton").objectReferenceValue = registerButton;
            panelSo.FindProperty("logoutButton").objectReferenceValue = logoutButton;
            panelSo.FindProperty("accountText").objectReferenceValue = accountText;
            panelSo.FindProperty("statusText").objectReferenceValue = status;
            panelSo.ApplyModifiedPropertiesWithoutUndo();

            // ---------- 存预制体 ----------
            AssistantPanelBuilder.EnsureFolder(Path.GetDirectoryName(prefabPath).Replace('\\', '/'));
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = root;
            EditorGUIUtility.PingObject(root);

            EditorUtility.DisplayDialog("搞定",
                "已生成并保存：\n" + prefabPath +
                "\n\n下一步：\n" +
                "1. 起后端（run.bat 或 start-lan.bat）\n" +
                "2. 按 Play，在面板里点「注册新账号」或输入用户名密码点「登录」\n" +
                "3. 登录后到 AI 助教面板提问，记录就会记到该账号名下\n" +
                "4. 网页后台 /admin 的「用户」「记录」里能看到这个账号" +
                (worldSpace ? "\n\n注意：世界空间面板伸手点不到，需要 XR 射线交互（下一步再接）。" : ""),
                "好");
        }

        // ---------- 小部件 ----------
        static InputField MakeInput(Transform parent, string name, string placeholderText, Font font,
            Vector2 pos, Vector2 size, bool password)
        {
            var go = AssistantPanelBuilder.NewChild(name, parent);
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0.97f, 0.97f, 0.98f, 0.98f);
            AssistantPanelBuilder.Place(go.GetComponent<RectTransform>(), pos, size);

            var text = AssistantPanelBuilder.MakeText(go.transform, "Text", "", 18,
                new Color(0.10f, 0.11f, 0.14f), font);
            AssistantPanelBuilder.Stretch(text.rectTransform, 12f, 6f, 12f, 6f);
            text.alignment = TextAnchor.MiddleLeft;

            var placeholder = AssistantPanelBuilder.MakeText(go.transform, "Placeholder", placeholderText, 17,
                new Color(0.55f, 0.57f, 0.62f), font);
            AssistantPanelBuilder.Stretch(placeholder.rectTransform, 12f, 6f, 12f, 6f);
            placeholder.alignment = TextAnchor.MiddleLeft;

            var input = go.AddComponent<InputField>();
            input.targetGraphic = bg;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 64;
            input.text = string.Empty;
            if (password)
            {
                input.contentType = InputField.ContentType.Password;
                input.asteriskChar = '*';
            }
            return input;
        }

        static Button MakeButton(Transform parent, string name, string label, Color color,
            Vector2 pos, Vector2 size, Font font)
        {
            var go = AssistantPanelBuilder.NewChild(name, parent);
            var img = go.AddComponent<Image>();
            img.color = color;
            AssistantPanelBuilder.Place(go.GetComponent<RectTransform>(), pos, size);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.disabledColor = new Color(color.r, color.g, color.b, 0.45f);
            btn.colors = colors;

            var text = AssistantPanelBuilder.MakeText(go.transform, "Label", label, 19, Color.white, font);
            AssistantPanelBuilder.Stretch(text.rectTransform, 6f, 4f, 6f, 4f);
            text.alignment = TextAnchor.MiddleCenter;
            return btn;
        }
    }
}
#endif
