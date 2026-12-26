using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Starforge
{
    public enum ChatRole
    {
        User = 0,
        Assistant = 1,
        Local = 2,
        Insight = 3
    }

    /// <summary>
    /// PRD FR-30..38 UI side: the HUD status chip, the "问 AI 助教" chat panel (T), and the error-explanation card
    /// that pops when the coach answers while the panel is closed. Network calls live in <see cref="AssistantService"/>.
    /// </summary>
    public partial class GameUI
    {
        private class ChatEntry
        {
            public ChatRole role;
            public string text;
            public string meta;
            /// <summary>-1 = fully visible; otherwise number of characters revealed by the typewriter effect.</summary>
            public int reveal = -1;
        }

        private const float ChatW = 1000f;
        private const float ChatH = 716f;
        private const float ChatViewW = 936f;
        private const float ChatViewH = 448f;
        private const int ChatLogCap = 30;
        // Desktop: dock a slightly smaller translucent panel to the lower-right beside Miibot so the bench stays clear.
        private const float DesktopChatScale = 0.78f;
        private const float ChatRightMargin = 28f;
        private const float ChatBottomMargin = 22f;

        private readonly List<ChatEntry> chatLog = new List<ChatEntry>();
        private RectTransform assistantChipRoot;
        private Image assistantChipDot;
        private Text assistantChipText;
        private bool assistantReachable;
        private bool assistantHealthKnown;
        private HealthResponse assistantHealth;

        private Canvas chatCanvas;
        private RectTransform chatBackdrop;
        private RectTransform chatPanel;
        private RectTransform chatContent;
        private RectTransform chatViewport;
        private Text chatSubtitle;
        private Text chatFooterText;
        private ButtonHandle chatMicButton;
        private ButtonHandle chatVoiceToggle;
        private bool chatVoiceOutput = true;
        private bool chatRecording;
        private bool chatTranscribing;
        private string voiceFlashText;
        private Coroutine voiceFlashRoutine;
        private ButtonHandle chatCloseButton;
        private ButtonHandle chatChipA;
        private ButtonHandle chatChipB;
        private ButtonHandle chatChipC;
        private ButtonHandle chatChipD;
        private string chatChipQA = "这一步要怎么做？";
        private string chatChipQB = "为什么按这个顺序装？";
        private string chatChipQC = "这一步最容易装错什么？";
        private string chatChipQD = "装这一步前要先确认什么？";
        private int chatChipStep = -1;
        private bool chatChipComplete;
        private bool chatOpen;
        private bool chatPending;
        private string chatPendingLabel = "AI 助教思考中…";
        private Coroutine chatPendingSlow;
        private Coroutine chatTypeRoutine;
        private float chatScroll;
        private bool vrPresentation;

        private RectTransform insightRoot;
        private Image insightBg;
        private Text insightBody;
        private Text insightMeta;
        private Coroutine insightRoutine;
        private int insightToken;

        public bool ChatOpen { get { return chatOpen; } }
        public Canvas ChatCanvas { get { return chatCanvas; } }
        public bool VoiceOutputOn { get { return chatVoiceOutput; } }
        public bool VoiceRecording { get { return chatRecording; } }
        public bool VoiceTranscribing { get { return chatTranscribing; } }
        public bool VrPresentation { get { return vrPresentation; } }
        public int ChatMessageCount { get { return chatLog.Count; } }
        public bool ChatBusy { get { return chatPending; } }
        public bool InsightVisible { get { return insightRoot != null && insightRoot.gameObject.activeSelf; } }
        public ChatRole LastChatRole { get { return chatLog.Count > 0 ? chatLog[chatLog.Count - 1].role : ChatRole.User; } }
        public string LastChatText { get { return chatLog.Count > 0 ? chatLog[chatLog.Count - 1].text : string.Empty; } }
        public string LastChatMeta { get { return chatLog.Count > 0 ? (chatLog[chatLog.Count - 1].meta ?? string.Empty) : string.Empty; } }

        // ── Construction ──────────────────────────────────────────────────────

        private void BuildAssistantUi()
        {
            BuildAssistantChip();
            BuildChatPanel();
            BuildVoiceBubble();
            BuildInsightCard();
        }

        private void BuildAssistantChip()
        {
            assistantChipRoot = UIFactory.Rect(hudRoot, "AI Status Chip", 0.5f, 1f, 0f, -63f, 360f, 30f);
            var bg = UIFactory.AddImage(assistantChipRoot, UITheme.A(UITheme.Ink, 0.74f), true);
            UIFactory.AddBorder(bg, UITheme.A(UITheme.Line, 0.75f), 1f, true);
            assistantChipDot = UIFactory.AddImage(UIFactory.Rect(assistantChipRoot, "Dot", 0f, 0.5f, 14f, 0f, 8f, 8f, 0f, 0.5f), UITheme.Muted, false, true);
            assistantChipText = UIFactory.AddText(UIFactory.Rect(assistantChipRoot, "Text", 0f, 0.5f, 28f, 0f, 322f, 24f, 0f, 0.5f),
                "AI 助教 · 连接中…", 14, UITheme.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            assistantChipText.supportRichText = false;
        }

        private void BuildChatPanel()
        {
            // Dedicated root canvas so VR can detach the chat modal and park it on the player's left side as its own
            // 0.5×0.35 m world-space panel without dragging the rest of the HUD along.
            var chatGo = new GameObject("STARFORGE UI // Chat Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            chatGo.layer = 5;
            chatGo.transform.SetParent(transform, false);
            chatCanvas = chatGo.GetComponent<Canvas>();
            chatCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            chatCanvas.sortingOrder = 110;
            var chatScaler = chatGo.GetComponent<CanvasScaler>();
            chatScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            chatScaler.referenceResolution = new Vector2(UITheme.RefW, UITheme.RefH);
            chatScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            chatScaler.matchWidthOrHeight = 0.5f;

            chatBackdrop = UIFactory.Fill("AI CHAT MODAL", chatGo.transform);
            // Non-modal overlay: no full-screen dim and no backdrop raycast target, so clicks in the world and on the HUD pass through.

            chatPanel = UIFactory.Rect(chatBackdrop, "Chat Panel", 0.5f, 0.5f, 0f, 0f, ChatW, ChatH);
            var panel = chatPanel;
            // Dark translucent fill + hairline edge strips: a UI Outline (or a bright plate behind the fill) washes the
            // whole panel in the cyan border colour under linear-space blending, turning the modal teal.
            var bg = UIFactory.AddImage(panel, new Color(0.031f, 0.055f, 0.092f, 0.70f), true, false, true);
            bg.type = Image.Type.Sliced;
            float edge = 1.6f;
            Color edgeColor = UITheme.A(UITheme.Cyan, 0.42f);
            TLImage(panel, "Edge Top", 12f, 0f, ChatW - 24f, edge, edgeColor, false);
            TLImage(panel, "Edge Bottom", 12f, ChatH - edge, ChatW - 24f, edge, edgeColor, false);
            TLImage(panel, "Edge Left", 0f, 12f, edge, ChatH - 24f, edgeColor, false);
            TLImage(panel, "Edge Right", ChatW - edge, 12f, edge, ChatH - 24f, edgeColor, false);
            TLImage(panel, "Top Accent", 0f, 0f, 420f, 4f, UITheme.Cyan, false);
            TLImage(panel, "Header Accent", 32f, 20f, 5f, 58f, UITheme.Cyan, true);
            TLText(panel, "Eyebrow", 50f, 16f, 500f, 22f, "AI BUILD COACH  //  装机助教", 14, UITheme.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            TLText(panel, "Title", 50f, 36f, 420f, 44f, "问 AI 助教", 30, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, false, true);
            chatSubtitle = TLText(panel, "Subtitle", 380f, 40f, 474f, 30f, "", 15, UITheme.Dim, TextAnchor.MiddleRight, FontStyle.Normal, true);
            chatSubtitle.supportRichText = false;
            var close = TLButton(panel, "Close Chat", 820f, 22f, 148f, 40f, "ESC 关闭", UITheme.A(UITheme.Panel3, 0.55f), UITheme.Dim,
                () => { if (app != null) app.CloseChat(); }, 16);
            close.outline.effectColor = UITheme.A(UITheme.Line, 0.9f);
            chatCloseButton = close;
            TLImage(panel, "Header Rule", 32f, 96f, 936f, 1.5f, UITheme.A(UITheme.Cyan, 0.42f));

            chatViewport = TL(panel, "Chat Viewport", 32f, 108f, ChatViewW, ChatViewH);
            chatViewport.gameObject.AddComponent<RectMask2D>();
            chatContent = TL(chatViewport, "Chat Content", 0f, 0f, ChatViewW, ChatViewH);

            // Four step-aware quick questions (PRD FR-31), evenly spaced across the 936 px content column.
            chatChipA = TLButton(panel, "Quick A", 32f, 570f, 228f, 36f, chatChipQA, UITheme.A(UITheme.Panel3, 0.42f), UITheme.Dim,
                () => SendQuickQuestion(chatChipQA), 16);
            chatChipA.outline.effectColor = UITheme.A(UITheme.Line, 0.8f);
            chatChipB = TLButton(panel, "Quick B", 268f, 570f, 228f, 36f, chatChipQB, UITheme.A(UITheme.Panel3, 0.42f), UITheme.Dim,
                () => SendQuickQuestion(chatChipQB), 16);
            chatChipB.outline.effectColor = UITheme.A(UITheme.Line, 0.8f);
            chatChipC = TLButton(panel, "Quick C", 504f, 570f, 228f, 36f, chatChipQC, UITheme.A(UITheme.Panel3, 0.42f), UITheme.Dim,
                () => SendQuickQuestion(chatChipQC), 16);
            chatChipC.outline.effectColor = UITheme.A(UITheme.Line, 0.8f);
            chatChipD = TLButton(panel, "Quick D", 740f, 570f, 228f, 36f, chatChipQD, UITheme.A(UITheme.Panel3, 0.42f), UITheme.Dim,
                () => SendQuickQuestion(chatChipQD), 16);
            chatChipD.outline.effectColor = UITheme.A(UITheme.Line, 0.8f);
            StyleChipLabel(chatChipA);
            StyleChipLabel(chatChipB);
            StyleChipLabel(chatChipC);
            StyleChipLabel(chatChipD);

            // Voice-first input (the AI coach is spoken to, not typed to): one wide mic button fills the input row,
            // clickable on desktop and with the VR laser.
            chatMicButton = TLButton(panel, "Chat Mic", 32f, 614f, 936f, 56f, "语音提问", UITheme.A(UITheme.Cyan, 0.2f), UITheme.Cyan, ToggleVoiceInputFromUi, 21);
            chatMicButton.outline.effectColor = UITheme.A(UITheme.Cyan, 0.55f);
            // Footer row: small 朗读 toggle on the left, live hint/status text to its right.
            chatVoiceToggle = TLButton(panel, "Voice Output Toggle", 32f, 674f, 190f, 30f, "朗读 · 开", UITheme.A(UITheme.Panel3, 0.42f), UITheme.Cyan, ToggleVoiceOutputFromUi, 14);
            chatVoiceToggle.outline.effectColor = UITheme.A(UITheme.Line, 0.8f);
            chatFooterText = TLText(panel, "Footer", 238f, 679f, 730f, 20f, "点【语音提问】说话（快捷键 V）  ·  点【朗读】开关播报  ·  也可点上方快捷问题", 13, UITheme.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            chatFooterText.supportRichText = false;
            chatFooterText.horizontalOverflow = HorizontalWrapMode.Overflow;

            ApplyChatPanelLayout();
            chatBackdrop.gameObject.SetActive(false);
        }

        /// <summary>
        /// Desktop: translucent panel docks lower-right beside the floating Miibot, leaving the centre workbench visible.
        /// VR: the panel stays centred in its own world-space canvas and VrRig places the canvas.
        /// </summary>
        private void ApplyChatPanelLayout()
        {
            if (chatPanel == null) return;
            if (vrPresentation)
            {
                chatPanel.anchorMin = chatPanel.anchorMax = new Vector2(0.5f, 0.5f);
                chatPanel.pivot = new Vector2(0.5f, 0.5f);
                chatPanel.anchoredPosition = Vector2.zero;
                chatPanel.localScale = Vector3.one;
            }
            else
            {
                chatPanel.anchorMin = chatPanel.anchorMax = new Vector2(1f, 0f);
                chatPanel.pivot = new Vector2(1f, 0f);
                chatPanel.anchoredPosition = new Vector2(-ChatRightMargin, ChatBottomMargin);
                chatPanel.localScale = Vector3.one * DesktopChatScale;
            }
        }

        /// <summary>Called by VrRig once the chat canvas has been moved to the left hand side of the world.</summary>
        public void SetVrPresentation(bool vr)
        {
            vrPresentation = vr;
            ApplyChatPanelLayout();
            ApplyVrHudCopy();
            if (voiceBubbleOpen) RebuildVoiceBubble();
            if (chatCloseButton != null && chatCloseButton.label != null) chatCloseButton.label.text = vr ? "关闭" : "ESC 关闭";
            UpdateVoiceFooter();
        }

        /// <summary>
        /// Rewrites desktop mouse / keyboard wording into PICO controller wording. Only active while the HUD is in
        /// VR presentation, so every prompt, toast and objective line automatically speaks the right language.
        /// </summary>
        public string VrCopy(string text)
        {
            if (!vrPresentation || string.IsNullOrEmpty(text)) return text;
            string s = text;
            s = s.Replace("按住左键 / 手柄扳机", "按住扳机");
            s = s.Replace("按住左键 / 扳机", "按住扳机");
            s = s.Replace("点击左键 / 手柄扳机", "按住扳机");
            s = s.Replace("点击左键 / 扳机", "扣扳机");
            s = s.Replace("点击左键 / 按 E", "扣扳机");
            s = s.Replace("点击左键或按 E", "扣扳机");
            s = s.Replace("点击左键 / E", "扣扳机");
            s = s.Replace("点击左键", "扣扳机");
            s = s.Replace("按 R 旋转", "按握把 / A 旋转");
            s = s.Replace("按 R", "按握把 / A");
            s = s.Replace("按 E", "扣扳机");
            s = s.Replace("按 H", "按 X");
            s = s.Replace("按 V", "按 B");
            s = s.Replace("按 T", "按 Y");
            s = s.Replace("屏幕中央准星", "手柄射线");
            s = s.Replace("中央准星", "手柄射线");
            s = s.Replace("准星", "手柄射线");
            s = s.Replace("左键", "扳机");
            s = s.Replace("WASD 移动", "左摇杆 移动");
            return s;
        }

        /// <summary>Swaps the static HUD legend, keycaps and hint strips between desktop and PICO controller wording.</summary>
        private void ApplyVrHudCopy()
        {
            if (controlsHintText != null)
            {
                controlsHintText.text = vrPresentation
                    ? "左摇杆 移动    右摇杆 转向    扳机 拿取/装入    握把 / A 旋转    X 原理    Y AI 面板    B 语音    长按左握把 重开"
                    : "WASD 移动    鼠标环顾    Shift 疾跑    E / 左键 互动    R 旋转    H 原理    C 小助手    V 语音    T AI 面板    F2 重开";
            }
            if (promptInputHint != null) promptInputHint.text = vrPresentation ? "扣扳机 互动" : "E / 左键 互动";
            if (promptKeyText != null) ApplyKeycap(promptKeyText);
            if (assemblyPromptKeyText != null) ApplyKeycap(assemblyPromptKeyText);
            if (assemblyInputHint != null) assemblyInputHint.text = vrPresentation ? "扣扳机 互动" : "左键 / E 互动";
        }

        private void ApplyKeycap(Text keycap)
        {
            keycap.text = vrPresentation ? "RT" : "E";
            keycap.resizeTextForBestFit = vrPresentation;
            keycap.resizeTextMinSize = 10;
            keycap.resizeTextMaxSize = 23;
        }

        // ── Voice input / output controls (AssistantVoice) ────────────────────

        private void ToggleVoiceInputFromUi()
        {
            if (app != null) app.ToggleVoiceInput();
        }

        private void ToggleVoiceOutputFromUi()
        {
            if (app != null) app.ToggleVoiceOutput();
        }

        /// <summary>Mirrors AssistantVoice state onto the mic button and the “朗读” toggle.</summary>
        public void RefreshVoiceUi(bool outputOn, bool recording, bool transcribing)
        {
            chatVoiceOutput = outputOn;
            chatRecording = recording;
            chatTranscribing = transcribing;
            if (chatVoiceToggle != null)
            {
                UIFactory.StyleButton(chatVoiceToggle, outputOn ? "朗读 · 开" : "朗读 · 关",
                    UITheme.A(outputOn ? UITheme.Cyan : UITheme.Panel3, outputOn ? 0.24f : 0.42f),
                    outputOn ? UITheme.Cyan : UITheme.Dim, true);
                if (chatVoiceToggle.outline != null)
                    chatVoiceToggle.outline.effectColor = UITheme.A(outputOn ? UITheme.Cyan : UITheme.Line, outputOn ? 0.5f : 0.8f);
            }
            if (chatMicButton != null && chatMicButton.label != null)
            {
                string label = recording ? "点击停止" : (transcribing ? "识别中…" : "语音提问");
                Color bg = recording ? UITheme.A(UITheme.Amber, 0.32f) : UITheme.A(UITheme.Cyan, 0.2f);
                Color fg = recording ? Color.white : (transcribing ? UITheme.Amber : Color.Lerp(UITheme.Cyan, Color.white, 0.18f));
                UIFactory.StyleButton(chatMicButton, label, bg, fg, true);
                if (chatMicButton.outline != null)
                    chatMicButton.outline.effectColor = UITheme.A(recording ? UITheme.Amber : UITheme.Cyan, recording ? 0.9f : 0.55f);
            }
            UpdateVoiceFooter();
        }

        public void UpdateVoiceFooter()
        {
            if (chatFooterText == null) return;
            if (!string.IsNullOrEmpty(voiceFlashText))
            {
                chatFooterText.color = UITheme.Cyan;
                chatFooterText.text = voiceFlashText;
                return;
            }
            chatFooterText.color = UITheme.Muted;
            if (chatRecording)
                chatFooterText.text = "正在听你说话… 再点【语音提问】结束（最长 10 秒）";
            else if (chatTranscribing)
                chatFooterText.text = "正在识别语音…";
            else if (vrPresentation)
                chatFooterText.text = "右手 B 或点【语音提问】说话  ·  快捷问题在上方";
            else
                chatFooterText.text = "点【语音提问】说话（快捷键 V）  ·  点【朗读】开关播报  ·  也可点上方快捷问题";
        }

        /// <summary>Shows a transient message in the chat footer (seconds &lt;= 0 keeps it until cleared).</summary>
        public void FlashVoiceStatus(string message, float seconds)
        {
            if (voiceFlashRoutine != null)
            {
                StopCoroutine(voiceFlashRoutine);
                voiceFlashRoutine = null;
            }
            voiceFlashText = message;
            UpdateVoiceFooter();
            if (seconds > 0f && isActiveAndEnabled)
                voiceFlashRoutine = StartCoroutine(ClearVoiceFlashRoutine(seconds));
        }

        public void ClearVoiceFlash()
        {
            if (voiceFlashRoutine != null)
            {
                StopCoroutine(voiceFlashRoutine);
                voiceFlashRoutine = null;
            }
            voiceFlashText = null;
            UpdateVoiceFooter();
        }

        private IEnumerator ClearVoiceFlashRoutine(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            voiceFlashRoutine = null;
            voiceFlashText = null;
            UpdateVoiceFooter();
        }

        /// <summary>Quick questions follow the current step and carry the part name, so both the model and the mock backend recognise the topic.</summary>
        private void RefreshQuickChips()
        {
            int index = BuildFlow.CurrentIndex;
            bool complete = BuildFlow.Complete;
            if (chatChipStep == index && chatChipComplete == complete) return;
            chatChipStep = index;
            chatChipComplete = complete;
            if (complete)
            {
                chatChipQA = "装机完成后主板、CPU 供电和散热器还要检查什么？";
                chatChipQB = "为什么装机要按主板、CPU、内存、显卡的顺序？";
                chatChipQC = "装显卡和内存最容易装错什么？";
                chatChipQD = "装机完成后还有哪些容易忽略的细节？";
            }
            else if (BuildFlow.Current.isPost)
            {
                chatChipQA = "开机自检 POST 要检查哪些地方？";
                chatChipQB = "为什么装完还要做 POST 自检？";
                chatChipQC = "POST 点不亮怎么办？";
                chatChipQD = "开机后屏幕没画面先查哪一步？";
            }
            else
            {
                string name = ApiStepMap.PartLabel(BuildFlow.Current.category);
                chatChipQA = "这一步（" + name + "）要怎么做？";
                chatChipQB = "为什么" + name + "要按这个顺序装？";
                chatChipQC = "装" + name + "最容易装错的是什么？";
                chatChipQD = "装" + name + "前需要先确认什么？";
            }
            Color bg = UITheme.A(UITheme.Panel3, 0.42f);
            UIFactory.StyleButton(chatChipA, chatChipQA, bg, UITheme.Dim, true);
            UIFactory.StyleButton(chatChipB, chatChipQB, bg, UITheme.Dim, true);
            UIFactory.StyleButton(chatChipC, chatChipQC, bg, UITheme.Dim, true);
            UIFactory.StyleButton(chatChipD, chatChipQD, bg, UITheme.Dim, true);
        }

        private static void StyleChipLabel(ButtonHandle h)
        {
            if (h == null || h.label == null) return;
            h.label.resizeTextForBestFit = true;
            h.label.resizeTextMinSize = 12;
            h.label.resizeTextMaxSize = 16;
            h.label.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private void BuildInsightCard()
        {
            insightRoot = UIFactory.Rect(canvas.transform, "AI Insight Card", 1f, 0f, -36f, 116f, 500f, 150f, 1f, 0f);
            insightBg = UIFactory.AddImage(insightRoot, UITheme.A(UITheme.Ink, 0.965f), true);
            UIFactory.AddBorder(insightBg, UITheme.A(UITheme.Violet, 0.72f), 1.6f, true);
            TLImage(insightRoot, "Accent", 0f, 14f, 4f, 44f, UITheme.Violet, true);
            TLText(insightRoot, "Eyebrow", 22f, 12f, 460f, 22f, "AI 助教  //  错因解析", 13, UITheme.Violet, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            insightBody = TLText(insightRoot, "Body", 22f, 38f, 456f, 70f, "", 16, UITheme.Text, TextAnchor.UpperLeft);
            insightMeta = TLText(insightRoot, "Meta", 22f, 114f, 456f, 20f, "", 12, UITheme.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            insightRoot.gameObject.SetActive(false);
        }

        // ── HUD status chip / chat header ─────────────────────────────────────

        public void SetAssistantStatus(bool reachable, HealthResponse health, bool known)
        {
            assistantReachable = reachable;
            assistantHealthKnown = known;
            assistantHealth = reachable ? health : null;
            string label;
            Color dot;
            Color text;
            if (!reachable)
            {
                label = known ? "AI 助教 离线 · 本地提示模式" : "AI 助教 · 连接中…";
                dot = UITheme.Amber;
                text = known ? UITheme.Amber : UITheme.Dim;
            }
            else if (health == null)
            {
                label = "AI 助教 在线";
                dot = UITheme.Good;
                text = UITheme.Dim;
            }
            else if (health.mockMode)
            {
                label = "AI 助教 在线 · Mock 后端";
                dot = UITheme.Cyan;
                text = UITheme.Cyan;
            }
            else if (health.status == "ok")
            {
                label = "AI 助教 在线 · " + (string.IsNullOrEmpty(health.model) ? "模型就绪" : health.model);
                dot = UITheme.Good;
                text = UITheme.Good;
            }
            else
            {
                label = "AI 助教 降级 · 模型不可用，回退本地";
                dot = UITheme.Amber;
                text = UITheme.Amber;
            }
            if (assistantChipDot != null) assistantChipDot.color = dot;
            if (assistantChipText != null)
            {
                assistantChipText.text = label;
                assistantChipText.color = text;
            }
            RefreshChatHeader();
        }

        private void RefreshChatHeader()
        {
            if (chatSubtitle == null) return;
            string step;
            if (BuildFlow.Complete) step = "装机完成";
            else step = "第 " + (BuildFlow.CurrentIndex + 1) + "/8 步 · " + BuildFlow.Current.title;
            string conn;
            if (!assistantReachable) conn = assistantHealthKnown ? "离线 · 本地回退" : "连接中…";
            else if (assistantHealth == null) conn = "在线";
            else if (assistantHealth.mockMode) conn = "在线 · Mock";
            else if (assistantHealth != null && assistantHealth.status == "ok") conn = "在线 · " + (string.IsNullOrEmpty(assistantHealth.model) ? "AI" : assistantHealth.model);
            else conn = "降级 · 本地回退";
            chatSubtitle.text = step + "  ·  " + conn;
            RefreshQuickChips();
        }

        // ── Chat open / close ─────────────────────────────────────────────────

        public void ShowChat()
        {
            if (chatBackdrop == null) return;
            chatOpen = true;
            chatBackdrop.gameObject.SetActive(true);
            RefreshQuickChips();
            RefreshChatHeader();
            UpdateVoiceFooter();
            RebuildChat();
        }

        public void HideChat()
        {
            chatOpen = false;
            chatPending = false;
            StopSlowPending();
            FinishChatTyping();
            if (chatBackdrop != null) chatBackdrop.gameObject.SetActive(false);
        }

        public void AppendChatMessage(ChatRole role, string text, string meta)
        {
            if (string.IsNullOrEmpty(text)) return;
            FinishChatTyping();
            var entry = new ChatEntry { role = role, text = text, meta = meta, reveal = -1 };
            chatLog.Add(entry);
            while (chatLog.Count > ChatLogCap) chatLog.RemoveAt(0);
            PushVoiceBubbleExchange(role, text, meta);
            if (chatOpen)
            {
                // AI replies type themselves in like the PRD's bubble effect; Local/Insight/user lines render instantly.
                if (role == ChatRole.Assistant && text.Length > 1 && isActiveAndEnabled)
                {
                    entry.reveal = 0;
                    chatTypeRoutine = StartCoroutine(ChatTypeRoutine(entry));
                }
                RebuildChat();
            }
            else if (role == ChatRole.Insight)
            {
                ShowInsightCard(text, meta);
            }
        }

        private void FinishChatTyping()
        {
            if (chatTypeRoutine != null)
            {
                StopCoroutine(chatTypeRoutine);
                chatTypeRoutine = null;
            }
            for (int i = 0; i < chatLog.Count; i++) chatLog[i].reveal = -1;
        }

        private IEnumerator ChatTypeRoutine(ChatEntry entry)
        {
            int len = entry.text.Length;
            while (chatOpen && entry.reveal >= 0 && entry.reveal < len)
            {
                entry.reveal = Mathf.Min(len, entry.reveal + 4);
                RebuildChat();
                yield return new WaitForSecondsRealtime(0.028f);
            }
            entry.reveal = -1;
            chatTypeRoutine = null;
            if (chatOpen) RebuildChat();
        }

        private static string ChatDisplayText(ChatEntry entry)
        {
            if (entry.reveal < 0) return entry.text;
            int count = Mathf.Clamp(entry.reveal, 0, entry.text.Length);
            return count >= entry.text.Length ? entry.text : entry.text.Substring(0, count);
        }

        public void SetChatPending(bool pending, string label)
        {
            StopSlowPending();
            chatPending = pending;
            if (pending)
            {
                chatPendingLabel = string.IsNullOrEmpty(label) ? "AI 助教思考中…" : label;
                if (isActiveAndEnabled) chatPendingSlow = StartCoroutine(SlowPendingRoutine());
                RefreshVoiceBubblePending();
            }
            else
            {
                chatPendingLabel = "AI 助教思考中…";
                if (voiceBubbleOpen && string.IsNullOrEmpty(voiceBubbleAiFull))
                {
                    voiceBubbleStatus = string.Empty;
                    RebuildVoiceBubble();
                }
            }
            if (chatOpen) RebuildChat();
        }

        private void StopSlowPending()
        {
            if (chatPendingSlow != null)
            {
                StopCoroutine(chatPendingSlow);
                chatPendingSlow = null;
            }
        }

        private IEnumerator SlowPendingRoutine()
        {
            yield return new WaitForSecondsRealtime(3f);
            chatPendingSlow = null;
            if (!chatPending) yield break;
            chatPendingLabel = "AI 助教还在想…（本地模型推理中）";
            RefreshVoiceBubblePending();
            if (chatOpen) RebuildChat();
        }

        private void SendQuickQuestion(string question)
        {
            if (!chatOpen) return;
            if (app != null) app.SubmitAssistantQuestion(question);
        }

        private void UpdateModalAnimationsAssistant()
        {
            if (!chatOpen || chatViewport == null) return;
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f && chatContent != null)
            {
                float max = Mathf.Max(0f, chatContent.sizeDelta.y - ChatViewH);
                chatScroll = Mathf.Clamp(chatScroll - wheel * 56f, 0f, max);
                chatContent.anchoredPosition = new Vector2(0f, chatScroll);
            }
        }

        // ── Message rendering ─────────────────────────────────────────────────

        private void RebuildChat()
        {
            if (chatContent == null) return;
            // Deactivate before Destroy so old bubbles disappear this frame instead of overlapping the rebuilt list.
            for (int i = chatContent.childCount - 1; i >= 0; i--)
            {
                GameObject child = chatContent.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            float y = 0f;
            for (int i = 0; i < chatLog.Count; i++)
                y = BuildChatRow(chatLog[i], y);
            if (chatPending)
                y = BuildChatRow(new ChatEntry { role = ChatRole.Assistant, text = chatPendingLabel, meta = "等待后端回复…" }, y);

            float height = Mathf.Max(y, ChatViewH);
            chatContent.sizeDelta = new Vector2(ChatViewW, height);
            chatScroll = Mathf.Max(0f, height - ChatViewH);
            chatContent.anchoredPosition = new Vector2(0f, chatScroll);
        }

        private float BuildChatRow(ChatEntry entry, float top)
        {
            ChatRole role = entry.role;
            bool user = role == ChatRole.User;
            float maxBubbleW = user ? 620f : 780f;
            const float padX = 18f;
            const float padY = 12f;
            float metaH = string.IsNullOrEmpty(entry.meta) ? 0f : 18f;

            Color fill;
            Color border;
            Color textColor;
            Color metaColor;
            switch (role)
            {
                case ChatRole.User:
                    fill = UITheme.A(UITheme.Cyan, 0.2f);
                    border = UITheme.A(UITheme.Cyan, 0.5f);
                    textColor = UITheme.Text;
                    metaColor = UITheme.Dim;
                    break;
                case ChatRole.Local:
                    fill = UITheme.A(UITheme.Panel2, 0.58f);
                    border = UITheme.A(UITheme.Amber, 0.5f);
                    textColor = UITheme.Text;
                    metaColor = UITheme.Amber;
                    break;
                case ChatRole.Insight:
                    fill = UITheme.A(UITheme.Violet, 0.16f);
                    border = UITheme.A(UITheme.Violet, 0.6f);
                    textColor = UITheme.Text;
                    metaColor = Color.Lerp(UITheme.Violet, Color.white, 0.25f);
                    break;
                default:
                    fill = UITheme.A(UITheme.Panel2, 0.62f);
                    border = UITheme.A(UITheme.Line, 0.8f);
                    textColor = UITheme.Text;
                    metaColor = UITheme.Dim;
                    break;
            }

            var row = TL(chatContent, "Message " + role, 0f, top, ChatViewW, 10f);
            string shownText = ChatDisplayText(entry);

            // Measure first at max width, then settle on the natural bubble width and re-measure the wrapped text.
            var measure = TLText(row, "Measure", padX, padY, maxBubbleW - padX * 2f, 24f, shownText, 18, textColor, TextAnchor.UpperLeft);
            measure.horizontalOverflow = HorizontalWrapMode.Wrap;
            measure.verticalOverflow = VerticalWrapMode.Overflow;
            float natural = measure.preferredWidth;
            float bubbleW = Mathf.Clamp(natural + padX * 2f + 6f, 150f, maxBubbleW);
            float innerW = bubbleW - padX * 2f;
            measure.rectTransform.sizeDelta = new Vector2(innerW, 24f);
            float textH = Mathf.Max(24f, measure.preferredHeight);
            float bubbleH = padY + textH + (metaH > 0f ? 6f + metaH : 0f) + padY - 2f;

            float bubbleX = user ? ChatViewW - 4f - bubbleW : 4f;
            var bubbleRt = TL(row, "Bubble", bubbleX, 0f, bubbleW, bubbleH);
            var bubbleBg = UIFactory.AddImage(bubbleRt, fill, true);
            UIFactory.AddBorder(bubbleBg, border, 1.3f, true);

            measure.gameObject.SetActive(false);
            Destroy(measure.gameObject);
            Text body = TLText(bubbleRt, "Text", padX, padY, innerW, textH, shownText, 18, textColor, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.rectTransform.sizeDelta = new Vector2(innerW, textH);
            if (metaH > 0f)
            {
                Text meta = TLText(bubbleRt, "Meta", padX, padY + textH + 6f, innerW, metaH, entry.meta, 12, metaColor, user ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, FontStyle.Normal, true);
                meta.supportRichText = false;
                meta.rectTransform.sizeDelta = new Vector2(innerW, metaH);
            }

            float rowH = bubbleH + 10f;
            row.sizeDelta = new Vector2(ChatViewW, rowH);
            return top + rowH;
        }

        // ── Error-insight card (shown when chat is closed) ────────────────────

        public void ShowInsightCard(string text, string meta)
        {
            if (insightRoot == null) return;
            if (chatOpen) return;
            insightBody.text = text;
            float bodyW = 456f;
            insightBody.rectTransform.sizeDelta = new Vector2(bodyW, 40f);
            float bodyH = Mathf.Max(24f, insightBody.preferredHeight);
            insightBody.rectTransform.sizeDelta = new Vector2(bodyW, bodyH);
            insightMeta.text = meta ?? string.Empty;
            insightMeta.rectTransform.anchoredPosition = new Vector2(22f, -(38f + bodyH + 8f));
            float h = 38f + bodyH + 8f + 20f + 14f;
            insightRoot.sizeDelta = new Vector2(500f, h);
            insightBg.rectTransform.sizeDelta = new Vector2(500f, h);
            insightRoot.gameObject.SetActive(true);
            if (insightRoutine != null) StopCoroutine(insightRoutine);
            insightToken++;
            insightRoutine = StartCoroutine(InsightRoutine(insightToken, 10f));
        }

        public void HideInsightCard()
        {
            insightToken++;
            if (insightRoutine != null)
            {
                StopCoroutine(insightRoutine);
                insightRoutine = null;
            }
            if (insightRoot != null) insightRoot.gameObject.SetActive(false);
        }

        /// <summary>F2 restart: the previous run's conversation belongs to the previous session id.</summary>
        public void ResetAssistantForNewSession()
        {
            StopSlowPending();
            FinishChatTyping();
            chatLog.Clear();
            chatPending = false;
            HideInsightCard();
            if (chatOpen) RebuildChat();
        }

        private IEnumerator InsightRoutine(int token, float duration)
        {
            yield return new WaitForSecondsRealtime(duration);
            if (token != insightToken) yield break;
            if (insightRoot != null) insightRoot.gameObject.SetActive(false);
            insightRoutine = null;
        }
    }
}
