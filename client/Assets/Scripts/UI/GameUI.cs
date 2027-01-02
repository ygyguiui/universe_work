using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Starforge
{
    /// <summary>Runtime uGUI owner: canvas, HUD, objective wayfinder, prompt, toasts and transition curtain.</summary>
    public partial class GameUI : MonoBehaviour
    {
        private CyberForgeApp app;
        private Canvas canvas;
        private RectTransform hudRoot;
        private CanvasGroup hudGroup;
        private RectTransform objectiveCardRoot;
        private Image objectiveCardBg;
        private float objectiveCardHeight = 122f;
        private Text objectiveText;
        private Text objectiveHintText;
        private Text objectiveDistanceText;
        private RectTransform objectiveArrow;
        private Image objectiveAccentBar;
        private RectTransform crosshair;
        private Image[] crosshairTicks;
        private Image crosshairDot;
        private RectTransform promptRoot;
        private CanvasGroup promptGroup;
        private Image promptBackground;
        private Outline promptOutline;
        private Image promptKeyCap;
        private Text promptKeyText;
        private Text promptTitle;
        private Text promptAction;
        private Text promptInputHint;
        private CanvasGroup holdGroup;
        private Image holdFill;
        private Text holdLabelText;
        private float holdAlpha;
        private Text cursorHint;
        private Text controlsHintText;
        private Text roomTag;
        private readonly Text[] manifestNames = new Text[7];
        private readonly Text[] manifestStatuses = new Text[7];
        private readonly Image[] manifestDots = new Image[7];
        private Text manifestScore;
        private CanvasGroup transitionGroup;
        private Text transitionTitle;
        private Text transitionSubtitle;
        private Image transitionRule;
        private Vector3? objectiveTarget;
        private Transform hudCamera;
        private bool hudVisible = true;
        private Interactable focusTarget;
        private float crosshairScale = 1f;
        private float promptAlpha;
        private CanvasGroup toastGroup;
        private RectTransform toastRect;
        private Text toastText;
        private Image toastBackground;
        private Outline toastOutline;
        private Coroutine toastCoroutine;
        private int toastToken;

        public bool ShopOpen { get { return shopRoot != null && shopRoot.gameObject.activeSelf; } }
        public bool HudVisible { get { return hudVisible; } }

        // Persistent information panels pinned to the workshop glass in VR (everything else on the HUD is transient
        // feedback such as the interact prompt, hold bar and toasts, which stay near the player).
        private static readonly string[] InfoPanelNames =
        {
            "Brand Backing", "Brand Accent", "Brand Accent 2", "Brand", "Brand Sub",
            "Objective Card", "Build Manifest", "Room Tag", "Controls", "AI Status Chip", "Build Step Card"
        };

        /// <summary>
        /// VR: re-parents the persistent HUD panels to an external world-space canvas so VrRig can pin them, enlarged, to
        /// the workbench glass. Transient prompts (interaction prompt, hold bar, toasts, part card…) stay on the HUD.
        /// </summary>
        public void MoveInfoPanelsTo(Transform newParent)
        {
            if (hudRoot == null || newParent == null) return;
            for (int i = 0; i < InfoPanelNames.Length; i++)
            {
                Transform panel = hudRoot.Find(InfoPanelNames[i]);
                if (panel != null) panel.SetParent(newParent, false);
            }
        }

        public void Initialize(CyberForgeApp application, Camera mainCamera)
        {
            app = application;
            hudCamera = mainCamera != null ? mainCamera.transform : null;
            BuildCanvas();
            BuildHud();
            BuildShop();
            BuildAssemblyHud();
            BuildStepHud();
            BuildToast();
            BuildPostFail();
            BuildResult();
            BuildTransition();
            BuildAssistantUi();
            RefreshAll();
        }

        private void BuildCanvas()
        {
            var go = new GameObject("STARFORGE UI // Runtime Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(UITheme.RefW, UITheme.RefH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("STARFORGE UI // EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
                es.transform.SetParent(transform, false);
            }
        }

        private static RectTransform TL(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = UIFactory.CreateRect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static RectTransform TR(Transform parent, string name, float right, float y, float w, float h)
        {
            var rt = UIFactory.CreateRect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-right, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static RectTransform BL(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = UIFactory.CreateRect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static RectTransform BC(Transform parent, string name, float y, float w, float h)
        {
            var rt = UIFactory.CreateRect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static Text TLText(Transform parent, string name, float x, float y, float w, float h, string text, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, bool mono = false, bool display = false, bool shadow = false, bool rich = true)
        {
            var rt = TL(parent, name, x, y, w, h);
            var t = UIFactory.AddText(rt, text, size, color, align, style, mono, display, shadow);
            t.supportRichText = rich;
            return t;
        }

        private static Image TLImage(Transform parent, string name, float x, float y, float w, float h, Color color, bool rounded = false, bool circle = false)
        {
            var rt = TL(parent, name, x, y, w, h);
            return UIFactory.AddImage(rt, color, rounded, circle);
        }

        private static Image TLBorder(Transform parent, string name, float x, float y, float w, float h, Color fill, Color outline, float thickness = 1.4f)
        {
            var img = TLImage(parent, name, x, y, w, h, fill, true, false);
            UIFactory.AddBorder(img, outline, thickness, true);
            return img;
        }

        private void BuildHud()
        {
            hudRoot = UIFactory.Fill("HUD", canvas.transform);
            hudGroup = UIFactory.AddCanvasGroup(hudRoot, 1f, true, true);

            // Brand lockup, backed by a soft plate so world neon never fights the wordmark.
            TLImage(hudRoot, "Brand Backing", 24f, 14f, 510f, 82f, UITheme.A(UITheme.Void, 0.56f), true);
            TLImage(hudRoot, "Brand Accent", 36f, 26f, 5f, 60f, UITheme.Cyan, true);
            TLImage(hudRoot, "Brand Accent 2", 43f, 40f, 3f, 46f, UITheme.Pink, true);
            TLText(hudRoot, "Brand", 58f, 19f, 540f, 48f, "STARFORGE", 39, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, true, true);
            TLText(hudRoot, "Brand Sub", 60f, 62f, 560f, 26f, "星隙装机工坊    //    BUILD SIMULATOR", 17, UITheme.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, false, false, true);

            // Objective card. Its height is measured per message so long two-line hints never slip under the step card.
            objectiveCardRoot = TL(hudRoot, "Objective Card", 36f, 106f, 548f, 122f);
            objectiveCardBg = TLBorder(objectiveCardRoot, "Background", 0f, 0f, 548f, 122f, UITheme.A(UITheme.Ink, 0.88f), UITheme.A(UITheme.Line, 0.86f));
            objectiveAccentBar = TLImage(objectiveCardRoot, "Accent Bar", 0f, 15f, 4f, 92f, UITheme.Cyan, true);
            TLText(objectiveCardRoot, "Eyebrow", 24f, 12f, 390f, 24f, "CURRENT OBJECTIVE  //  当前目标", 15, UITheme.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            objectiveText = TLText(objectiveCardRoot, "Objective", 24f, 36f, 426f, 43f, "探索霓虹集市", 27, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, false, true);
            objectiveHintText = TLText(objectiveCardRoot, "Hint", 24f, 82f, 430f, 24f, "选择 7 类心仪的硬件", 17, UITheme.Dim, TextAnchor.MiddleLeft);
            objectiveDistanceText = TLText(objectiveCardRoot, "Distance", 448f, 79f, 86f, 24f, "", 16, UITheme.Dim, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            var arrowText = UIFactory.Text("Wayfinder Arrow", objectiveCardRoot, 0f, 1f, 502f, -50f, 46f, 46f, "▲", 29, UITheme.Cyan, TextAnchor.MiddleCenter, FontStyle.Bold, false, false, true);
            objectiveArrow = arrowText.rectTransform;

            // Top-right build manifest.
            var inv = TR(hudRoot, "Build Manifest", 36f, 28f, 372f, 326f);
            TLBorder(inv, "Background", 0f, 0f, 372f, 326f, UITheme.A(UITheme.Ink, 0.88f), UITheme.A(UITheme.Line, 0.86f));
            TLImage(inv, "Top Accent", 28f, 0f, 316f, 3f, UITheme.Cyan, true);
            TLText(inv, "Title", 20f, 14f, 250f, 24f, "BUILD MANIFEST  //  装机清单", 15, UITheme.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            TLText(inv, "Count", 280f, 14f, 72f, 24f, "0 / 7", 15, UITheme.Dim, TextAnchor.MiddleRight, FontStyle.Normal, true).name = "ManifestCount";
            manifestCount = inv.Find("ManifestCount").GetComponent<Text>();
            for (int i = 0; i < Catalog.Categories.Length; i++)
            {
                PartCategory cat = Catalog.Categories[i];
                float y = 46f + i * 28f;
                var dot = TLImage(inv, "Dot " + cat, 22f, y + 10f, 9f, 9f, Catalog.CategoryColor(cat), false, true);
                manifestDots[i] = dot;
                TLText(inv, "Cat " + cat, 42f, y, 58f, 30f, Catalog.CategoryShort(cat), 17, UITheme.Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
                manifestNames[i] = TLText(inv, "Part " + cat, 104f, y, 202f, 30f, "未选购", 17, UITheme.Muted, TextAnchor.MiddleLeft);
                manifestStatuses[i] = TLText(inv, "State " + cat, 302f, y, 52f, 30f, "—", 16, UITheme.Muted, TextAnchor.MiddleRight);
            }
            TLImage(inv, "Divider", 20f, 250f, 332f, 1f, UITheme.A(UITheme.Line, 0.7f));
            TLText(inv, "Score Label", 20f, 264f, 180f, 26f, "整机性能预估  //  SCORE", 14, UITheme.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            manifestScore = TLText(inv, "Score", 216f, 260f, 136f, 32f, "0 / 7000", 22, UITheme.Cyan, TextAnchor.MiddleRight, FontStyle.Bold, true);
            TLText(inv, "Reset Hint", 20f, 296f, 332f, 20f, "F2  重新开始演示        ESC  释放鼠标", 13, UITheme.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true);

            // Top-centre station tag.
            var tagRt = UIFactory.Rect(hudRoot, "Room Tag", 0.5f, 1f, 0f, -30f, 520f, 28f);
            roomTag = UIFactory.AddText(tagRt, "ORBITAL STATION  //  SECTOR 07  ·  STUDIO", 15, UITheme.A(UITheme.Dim, 0.86f), TextAnchor.MiddleCenter, FontStyle.Normal, true, false, true);

            // Crosshair.
            crosshair = UIFactory.Rect(hudRoot, "Crosshair", 0.5f, 0.5f, 0f, 0f, 40f, 40f);
            crosshairDot = UIFactory.AddImage(UIFactory.Rect(crosshair, "Dot", 0.5f, 0.5f, 0f, 0f, 4f, 4f), UITheme.A(UITheme.Text, 0.95f), false, true);
            crosshairTicks = new Image[4];
            crosshairTicks[0] = UIFactory.AddImage(UIFactory.Rect(crosshair, "Tick Up", 0.5f, 0.5f, 0f, 12f, 2f, 7f), UITheme.A(UITheme.Text, 0.72f));
            crosshairTicks[1] = UIFactory.AddImage(UIFactory.Rect(crosshair, "Tick Down", 0.5f, 0.5f, 0f, -12f, 2f, 7f), UITheme.A(UITheme.Text, 0.72f));
            crosshairTicks[2] = UIFactory.AddImage(UIFactory.Rect(crosshair, "Tick Left", 0.5f, 0.5f, -12f, 0f, 7f, 2f), UITheme.A(UITheme.Text, 0.72f));
            crosshairTicks[3] = UIFactory.AddImage(UIFactory.Rect(crosshair, "Tick Right", 0.5f, 0.5f, 12f, 0f, 7f, 2f), UITheme.A(UITheme.Text, 0.72f));

            // Hold-to-operate progress: screws, levers, latches, cable plugs and the power key.
            var holdRoot = UIFactory.Rect(hudRoot, "Hold Interaction", 0.5f, 0.5f, 0f, -96f, 360f, 66f);
            holdGroup = UIFactory.AddCanvasGroup(holdRoot, 0f, false, false);
            UIFactory.AddImage(UIFactory.Rect(holdRoot, "Bg", 0.5f, 0.5f, 0f, 0f, 360f, 66f), UITheme.A(UITheme.Ink, 0.9f), true);
            holdLabelText = UIFactory.AddText(UIFactory.Rect(holdRoot, "Label", 0.5f, 0.5f, 0f, 12f, 330f, 28f), "", 18, UITheme.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false, false, true);
            var holdBar = UIFactory.Rect(holdRoot, "Bar", 0.5f, 0.5f, 0f, -16f, 300f, 8f);
            UIFactory.AddImage(holdBar, UITheme.A(UITheme.Line, 0.95f), true);
            holdFill = UIFactory.AddImage(UIFactory.Rect(holdBar, "Fill", 0f, 0.5f, 0f, 0f, 300f, 8f, 0f, 0.5f), UITheme.Cyan, true);
            holdFill.type = Image.Type.Filled;
            holdFill.fillMethod = Image.FillMethod.Horizontal;
            holdFill.fillOrigin = 0;
            holdFill.fillAmount = 0f;

            // Interaction prompt, bottom center.
            promptRoot = BC(hudRoot, "Interact Prompt", 88f, 720f, 64f);
            promptGroup = UIFactory.AddCanvasGroup(promptRoot, 0f, false, false);
            promptBackground = UIFactory.AddImage(promptRoot, UITheme.A(UITheme.Ink, 0.94f), true);
            promptOutline = promptRoot.gameObject.AddComponent<Outline>();
            promptOutline.effectColor = UITheme.A(UITheme.Cyan, 0.55f);
            promptOutline.effectDistance = new Vector2(1.5f, -1.5f);
            TLImage(promptRoot, "Accent", 0f, 10f, 4f, 44f, UITheme.Cyan, true).name = "PromptAccent";
            promptKeyCap = TLImage(promptRoot, "Keycap", 20f, 12f, 40f, 40f, UITheme.Cyan, true);
            promptKeyText = TLText(promptKeyCap.transform, "Key", 0f, -1f, 40f, 40f, "E", 23, UITheme.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            promptTitle = TLText(promptRoot, "Title", 76f, 6f, 470f, 29f, "配件商店", 23, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            promptAction = TLText(promptRoot, "Action", 76f, 33f, 480f, 25f, "进入商店", 18, UITheme.Cyan, TextAnchor.MiddleLeft);
            promptAction.horizontalOverflow = HorizontalWrapMode.Overflow;
            promptAction.resizeTextForBestFit = true;
            promptAction.resizeTextMinSize = 12;
            promptAction.resizeTextMaxSize = 18;
            promptInputHint = TLText(promptRoot, "Input Hint", 558f, 19f, 142f, 26f, "E / 左键 互动", 15, UITheme.Dim, TextAnchor.MiddleRight, FontStyle.Normal, true);

            // Bottom hints.
            var controls = UIFactory.Rect(hudRoot, "Controls", 0f, 0f, 38f, 24f, 1040f, 30f, 0f, 0f);
            controlsHintText = UIFactory.AddText(controls, "WASD 移动    鼠标环顾    Shift 疾跑    E / 左键 互动    R 旋转    H 原理    C 小助手    V 语音    T AI 面板    F2 重开", 16, UITheme.A(UITheme.Dim, 0.86f), TextAnchor.MiddleLeft, FontStyle.Normal, false, false, true);
            var hintRt = BC(hudRoot, "Cursor Hint", 48f, 520f, 30f);
            cursorHint = UIFactory.AddText(hintRt, "单击画面捕捉鼠标  ·  释放后可自由点击界面", 17, UITheme.A(UITheme.Amber, 0.94f), TextAnchor.MiddleCenter, FontStyle.Normal, false, false, true);
        }

        private Text manifestCount;

        public void ShowHud(bool visible)
        {
            hudVisible = visible;
            if (hudGroup != null)
            {
                hudGroup.alpha = visible ? 1f : 0f;
                hudGroup.interactable = visible;
            }
            if (!visible) ClearFocus();
        }

        public void SetFocus(Interactable it)
        {
            if (focusTarget == it) return;
            focusTarget = it;
            if (it == null)
            {
            }
            else
            {
                Color accent = it.accent;
                Color light = Color.Lerp(accent, Color.white, 0.25f);
                promptOutline.effectColor = UITheme.A(accent, 0.8f);
                promptTitle.text = VrCopy(it.title);
                promptAction.text = VrCopy(it.actionHint);
                promptAction.color = light;
                promptKeyCap.color = Color.Lerp(accent, Color.white, 0.10f);
                var accentImg = promptRoot.Find("PromptAccent");
                if (accentImg != null) accentImg.GetComponent<Image>().color = accent;
            }
        }

        public void ClearFocus()
        {
            SetFocus(null);
        }

        public void SetObjective(string main, string hint, Vector3? target, Color accent)
        {
            objectiveText.text = VrCopy(main);
            objectiveHintText.text = VrCopy(hint);
            objectiveAccentBar.color = accent;
            objectiveTarget = target;
            if (objectiveArrow != null)
            {
                bool hasTarget = target.HasValue;
                objectiveArrow.gameObject.SetActive(hasTarget);
                if (!hasTarget)
                {
                    objectiveDistanceText.text = "";
                }
            }
            objectiveHintText.color = UITheme.Dim;
            ReflowObjectiveCard();
        }

        /// <summary>Grows / shrinks the objective card to its wrapped text and pushes the step card below it.</summary>
        private void ReflowObjectiveCard()
        {
            if (objectiveCardRoot == null || objectiveText == null || objectiveHintText == null) return;
            float titleH = Mathf.Max(43f, objectiveText.preferredHeight);
            float hintH = Mathf.Max(24f, objectiveHintText.preferredHeight);
            float h = 36f + titleH + 4f + hintH + 14f;
            if (Mathf.Abs(h - objectiveCardHeight) < 0.5f) return;
            objectiveCardHeight = h;
            objectiveCardRoot.sizeDelta = new Vector2(548f, h);
            if (objectiveCardBg != null) objectiveCardBg.rectTransform.sizeDelta = new Vector2(548f, h);
            if (objectiveAccentBar != null)
            {
                objectiveAccentBar.rectTransform.sizeDelta = new Vector2(4f, Mathf.Max(40f, h - 30f));
                objectiveAccentBar.rectTransform.anchoredPosition = new Vector2(0f, -15f);
            }
            objectiveHintText.rectTransform.anchoredPosition = new Vector2(24f, -(36f + titleH + 4f));
            objectiveHintText.rectTransform.sizeDelta = new Vector2(430f, hintH);
            if (objectiveDistanceText != null)
                objectiveDistanceText.rectTransform.anchoredPosition = new Vector2(448f, -(36f + titleH + 4f + hintH - 24f));
            if (stepCardRoot != null)
                stepCardRoot.anchoredPosition = new Vector2(36f, -(106f + h + 10f));
        }

        public void SetRoomTag(string text)
        {
            if (roomTag != null) roomTag.text = text;
        }

        private void Update()
        {
            if (hudVisible)
            {
                UpdateFocusVisuals();
                UpdateHoldVisuals();
                UpdateWayfinder();
                UpdateCursorHint();
                UpdatePartInfoCard();
            }
            UpdateToastVisual();
            UpdateModalAnimations();
            UpdateAssemblyHudAnimation();
            UpdateStepHud();
        }

        private void UpdateFocusVisuals()
        {
            float targetAlpha = focusTarget != null ? 1f : 0f;
            promptAlpha = Mathf.MoveTowards(promptAlpha, targetAlpha, Time.unscaledDeltaTime * 8.5f);
            if (promptGroup != null) promptGroup.alpha = promptAlpha;
            float targetScale = focusTarget != null ? 1.16f : 1f;
            crosshairScale = Mathf.Lerp(crosshairScale, targetScale, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
            if (crosshair != null)
            {
                // VR aims with the controller ray, so the desktop centre reticle would only be misleading.
                if (crosshair.gameObject.activeSelf == vrPresentation) crosshair.gameObject.SetActive(!vrPresentation);
                if (vrPresentation) return;
                crosshair.localScale = Vector3.one * crosshairScale;
                crosshairDot.color = focusTarget != null ? Color.white : UITheme.A(UITheme.Text, 0.95f);
                Color tickColor = focusTarget != null ? Color.Lerp(focusTarget.accent, Color.white, 0.35f) : UITheme.A(UITheme.Text, 0.72f);
                for (int i = 0; i < 4; i++) crosshairTicks[i].color = tickColor;
            }
        }

        private void UpdateHoldVisuals()
        {
            bool active = hudVisible && app != null && app.HoldActive;
            holdAlpha = Mathf.MoveTowards(holdAlpha, active ? 1f : 0f, Time.unscaledDeltaTime * 12f);
            if (holdGroup != null) holdGroup.alpha = holdAlpha;
            if (!active || holdFill == null || holdLabelText == null) return;
            holdLabelText.text = VrCopy(app.HoldLabel);
            float p = app.HoldProgress;
            holdFill.fillAmount = p;
            holdFill.color = Color.Lerp(UITheme.Cyan, UITheme.Good, p);
            holdLabelText.color = Color.Lerp(UITheme.Text, UITheme.Good, p);
        }

        private void UpdateWayfinder()
        {
            if (objectiveArrow == null || objectiveDistanceText == null) return;
            if (!objectiveTarget.HasValue || hudCamera == null)
            {
                objectiveDistanceText.text = "";
                return;
            }
            Vector3 to = objectiveTarget.Value - hudCamera.position;
            Vector3 flatTo = new Vector3(to.x, 0f, to.z);
            Vector3 flatForward = new Vector3(hudCamera.forward.x, 0f, hudCamera.forward.z);
            if (flatTo.sqrMagnitude < 0.001f || flatForward.sqrMagnitude < 0.001f)
            {
                objectiveDistanceText.text = "";
                return;
            }
            float signed = Vector3.SignedAngle(flatForward.normalized, flatTo.normalized, Vector3.up);
            objectiveArrow.localEulerAngles = new Vector3(0f, 0f, -signed);
            objectiveDistanceText.text = to.magnitude.ToString("0.0") + " m";
        }

        private void UpdateCursorHint()
        {
            if (cursorHint == null) return;
            bool show = hudVisible && app != null && app.PlayerInputEnabled && !vrPresentation && Cursor.lockState != CursorLockMode.Locked;
            cursorHint.color = UITheme.A(UITheme.Amber, show ? (0.72f + 0.24f * Mathf.Sin(Time.unscaledTime * 3.4f)) : 0f);
        }

        public void RefreshHud()
        {
            // A script recompile while Play mode is active triggers a domain reload: runtime-built UI references are
            // not serialized, so the private arrays come back full of nulls. Skip silently instead of throwing every
            // time the chat closes; re-entering Play mode rebuilds the HUD.
            if (manifestDots == null || manifestNames == null || manifestStatuses == null) return;
            if (manifestCount != null) manifestCount.text = GameState.SelectedCount + " / " + Catalog.Categories.Length;
            for (int i = 0; i < Catalog.Categories.Length && i < manifestDots.Length; i++)
            {
                if (manifestDots[i] == null || manifestNames[i] == null || manifestStatuses[i] == null) continue;
                PartCategory cat = Catalog.Categories[i];
                PartSpec spec = GameState.GetSelected(cat);
                bool selected = spec != null;
                bool installed = GameState.IsInstalled(cat);
                Color accent = Catalog.CategoryColor(cat);
                manifestDots[i].color = selected ? accent : UITheme.A(UITheme.Muted, 0.7f);
                manifestNames[i].text = selected ? spec.shortName : "未选购";
                manifestNames[i].color = installed ? Color.Lerp(accent, Color.white, 0.35f) : (selected ? UITheme.Text : UITheme.Muted);
                if (GameState.Powered) manifestStatuses[i].text = "运行";
                else if (installed) manifestStatuses[i].text = "已安装";
                else if (selected) manifestStatuses[i].text = "待安装";
                else manifestStatuses[i].text = "—";
                manifestStatuses[i].color = installed ? UITheme.Good : (selected ? Color.Lerp(accent, Color.white, 0.2f) : UITheme.Muted);
            }
            float score = GameState.TotalScore();
            if (manifestScore != null)
            {
                manifestScore.text = Mathf.RoundToInt(score) + " / 7000";
                manifestScore.color = Color.Lerp(UITheme.Cyan, UITheme.Good, score / 7000f);
            }
            RefreshShop();
        }

        public void RefreshAll()
        {
            RefreshHud();
        }

        public void ShowToast(string message, Color accent, float duration = 2.4f)
        {
            if (toastCoroutine != null) StopCoroutine(toastCoroutine);
            toastToken++;
            // Keep toasts off the content of full-screen dialogs: below the sheet when possible, otherwise at the top edge.
            bool dialog = shopRoot != null && shopRoot.gameObject.activeSelf;
            if (dialog)
            {
                toastRect.anchorMin = toastRect.anchorMax = new Vector2(0.5f, 0f);
                toastRect.anchoredPosition = new Vector2(0f, 42f);
            }
            else
            {
                toastRect.anchorMin = toastRect.anchorMax = new Vector2(0.5f, 1f);
                toastRect.anchoredPosition = new Vector2(0f, -30f);
            }
            toastCoroutine = StartCoroutine(ToastRoutine(toastToken, VrCopy(message), accent, duration));
        }

        private IEnumerator ToastRoutine(int token, string message, Color accent, float duration)
        {
            toastGroup.gameObject.SetActive(true);
            toastText.text = message;
            toastOutline.effectColor = UITheme.A(accent, 0.8f);
            toastBackground.color = UITheme.A(UITheme.Ink, 0.96f);
            float fade = 0.16f;
            float t = 0f;
            while (t < fade)
            {
                if (token != toastToken) yield break;
                t += Time.unscaledDeltaTime;
                toastGroup.alpha = Mathf.Clamp01(t / fade);
                yield return null;
            }
            toastGroup.alpha = 1f;
            float hold = Mathf.Max(0.1f, duration - fade * 2f);
            t = 0f;
            while (t < hold)
            {
                if (token != toastToken) yield break;
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            t = 0f;
            while (t < fade)
            {
                if (token != toastToken) yield break;
                t += Time.unscaledDeltaTime;
                toastGroup.alpha = 1f - Mathf.Clamp01(t / fade);
                yield return null;
            }
            toastGroup.gameObject.SetActive(false);
            toastCoroutine = null;
        }

        private void UpdateToastVisual()
        {
            // Toast motion is deliberately handled by its coroutine; this hook keeps room for subtle pulse if needed.
        }

        private void BuildToast()
        {
            var rt = UIFactory.Rect(canvas.transform, "Toast", 0.5f, 1f, 0f, -104f, 840f, 56f);
            toastRect = rt;
            toastBackground = UIFactory.AddImage(rt, UITheme.A(UITheme.Ink, 0.96f), true);
            toastOutline = rt.gameObject.AddComponent<Outline>();
            toastOutline.effectColor = UITheme.A(UITheme.Cyan, 0.8f);
            toastOutline.effectDistance = new Vector2(1.5f, -1.5f);
            toastGroup = UIFactory.AddCanvasGroup(rt, 0f, false, false);
            toastText = UIFactory.AddText(UIFactory.Fill("Message", rt, 24f, 4f, 24f, 4f), "", 21, UITheme.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            rt.gameObject.SetActive(false);
        }

        private void BuildTransition()
        {
            var rt = UIFactory.Fill("Transition Curtain", canvas.transform);
            var bg = UIFactory.AddImage(rt, new Color(0.008f, 0.014f, 0.028f, 1f));
            bg.raycastTarget = false;
            transitionGroup = UIFactory.AddCanvasGroup(rt, 1f, false, false);
            var titleRt = UIFactory.Rect(rt, "Transition Title", 0.5f, 0.5f, 0f, 32f, 1400f, 92f);
            transitionTitle = UIFactory.AddText(titleRt, "", 64, UITheme.Text, TextAnchor.MiddleCenter, FontStyle.Bold, false, true);
            transitionRule = UIFactory.Img("Transition Rule", rt, 0.5f, 0.5f, 0f, -26f, 360f, 3f, UITheme.Cyan);
            var subRt = UIFactory.Rect(rt, "Transition Subtitle", 0.5f, 0.5f, 0f, -58f, 1400f, 42f);
            transitionSubtitle = UIFactory.AddText(subRt, "", 22, UITheme.Dim, TextAnchor.MiddleCenter, FontStyle.Normal, true);
        }

        public void SetTransition(float alpha, string title, string subtitle, Color accent)
        {
            if (transitionGroup == null) return;
            transitionGroup.alpha = Mathf.Clamp01(alpha);
            transitionGroup.blocksRaycasts = alpha > 0.8f;
            if (title != null) transitionTitle.text = title;
            if (subtitle != null) transitionSubtitle.text = subtitle;
            transitionTitle.color = Color.Lerp(accent, Color.white, 0.72f);
            transitionRule.color = accent;
            transitionSubtitle.color = Color.Lerp(accent, UITheme.Dim, 0.40f);
        }
    }
}
