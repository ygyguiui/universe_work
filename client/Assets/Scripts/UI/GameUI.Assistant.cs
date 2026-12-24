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
        }

        private const float ChatW = 1000f;
        private const float ChatH = 716f;
        private const float ChatViewW = 936f;
        private const float ChatViewH = 456f;
        private const int ChatLogCap = 30;

        private readonly List<ChatEntry> chatLog = new List<ChatEntry>();
        private RectTransform assistantChipRoot;
        private Image assistantChipDot;
        private Text assistantChipText;
        private bool assistantReachable;
        private bool assistantHealthKnown;
        private HealthResponse assistantHealth;

        private RectTransform chatBackdrop;
        private RectTransform chatContent;
        private RectTransform chatViewport;
        private Text chatSubtitle;
        private InputField chatInput;
        private Text chatInputText;
        private Text chatPlaceholder;
        private ButtonHandle chatChipA;
        private ButtonHandle chatChipB;
        private ButtonHandle chatChipC;
        private string chatChipQA = "这一步要怎么做？";
        private string chatChipQB = "为什么按这个顺序装？";
        private string chatChipQC = "这一步最容易装错什么？";
        private int chatChipStep = -1;
        private bool chatChipComplete;
        private bool chatOpen;
        private bool chatPending;
        private string chatPendingLabel = "AI 助教思考中…";
        private float chatScroll;
        private int chatSubmitFrame = -1;

        private RectTransform insightRoot;
        private Image insightBg;
        private Text insightBody;
        private Text insightMeta;
        private Coroutine insightRoutine;
        private int insightToken;

        public bool ChatOpen { get { return chatOpen; } }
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
            chatBackdrop = UIFactory.Fill("AI CHAT MODAL", canvas.transform);
            var dim = UIFactory.AddImage(chatBackdrop, new Color(0.004f, 0.010f, 0.022f, 0.72f), false, false, true);
            dim.raycastTarget = true;

            var panel = UIFactory.Rect(chatBackdrop, "Chat Panel", 0.5f, 0.5f, 0f, 0f, ChatW, ChatH);
            var bg = UIFactory.AddImage(panel, new Color(0.031f, 0.055f, 0.092f, 0.985f), true, false, true);
            bg.type = Image.Type.Sliced;
            UIFactory.AddBorder(bg, UITheme.A(UITheme.Cyan, 0.32f), 1.8f, true);
            TLImage(panel, "Top Accent", 0f, 0f, 420f, 4f, UITheme.Cyan, false);
            TLImage(panel, "Header Accent", 32f, 20f, 5f, 58f, UITheme.Cyan, true);
            TLText(panel, "Eyebrow", 50f, 16f, 500f, 22f, "AI BUILD COACH  //  装机助教", 14, UITheme.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            TLText(panel, "Title", 50f, 36f, 420f, 44f, "问 AI 助教", 30, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, false, true);
            chatSubtitle = TLText(panel, "Subtitle", 380f, 40f, 474f, 30f, "", 15, UITheme.Dim, TextAnchor.MiddleRight, FontStyle.Normal, true);
            chatSubtitle.supportRichText = false;
            var close = TLButton(panel, "Close Chat", 820f, 22f, 148f, 40f, "ESC 关闭", UITheme.A(UITheme.Panel3, 0.95f), UITheme.Dim,
                () => { if (app != null) app.CloseChat(); }, 16);
            close.outline.effectColor = UITheme.A(UITheme.Line, 0.9f);
            TLImage(panel, "Header Rule", 32f, 96f, 936f, 1.5f, UITheme.A(UITheme.Cyan, 0.42f));

            chatViewport = TL(panel, "Chat Viewport", 32f, 108f, ChatViewW, ChatViewH);
            chatViewport.gameObject.AddComponent<RectMask2D>();
            chatContent = TL(chatViewport, "Chat Content", 0f, 0f, ChatViewW, ChatViewH);

            chatChipA = TLButton(panel, "Quick A", 32f, 578f, 284f, 36f, chatChipQA, UITheme.A(UITheme.Panel3, 0.92f), UITheme.Dim,
                () => SendQuickQuestion(chatChipQA), 16);
            chatChipA.outline.effectColor = UITheme.A(UITheme.Line, 0.8f);
            chatChipB = TLButton(panel, "Quick B", 326f, 578f, 310f, 36f, chatChipQB, UITheme.A(UITheme.Panel3, 0.92f), UITheme.Dim,
                () => SendQuickQuestion(chatChipQB), 16);
            chatChipB.outline.effectColor = UITheme.A(UITheme.Line, 0.8f);
            chatChipC = TLButton(panel, "Quick C", 646f, 578f, 322f, 36f, chatChipQC, UITheme.A(UITheme.Panel3, 0.92f), UITheme.Dim,
                () => SendQuickQuestion(chatChipQC), 16);
            chatChipC.outline.effectColor = UITheme.A(UITheme.Line, 0.8f);
            StyleChipLabel(chatChipA);
            StyleChipLabel(chatChipB);
            StyleChipLabel(chatChipC);

            var inputRt = TL(panel, "Chat Input", 32f, 626f, 744f, 56f);
            var inputBg = UIFactory.AddImage(inputRt, UITheme.A(UITheme.Void, 0.92f), true, false, true);
            UIFactory.AddBorder(inputBg, UITheme.A(UITheme.Cyan, 0.34f), 1.4f, true);
            var textRt = UIFactory.Fill("Text", inputRt, 16f, 8f, 16f, 8f);
            chatInputText = UIFactory.AddText(textRt, "", 20, UITheme.Text, TextAnchor.MiddleLeft);
            chatInputText.supportRichText = false;
            chatInputText.horizontalOverflow = HorizontalWrapMode.Wrap;
            chatInputText.verticalOverflow = VerticalWrapMode.Truncate;
            var phRt = UIFactory.Fill("Placeholder", inputRt, 16f, 8f, 16f, 8f);
            chatPlaceholder = UIFactory.AddText(phRt, "输入你的问题，例如：这一步为什么要先抬压杆？", 19, UITheme.Muted, TextAnchor.MiddleLeft);
            chatPlaceholder.supportRichText = false;
            chatPlaceholder.horizontalOverflow = HorizontalWrapMode.Wrap;
            chatInput = inputRt.gameObject.AddComponent<InputField>();
            chatInput.textComponent = chatInputText;
            chatInput.placeholder = chatPlaceholder;
            chatInput.targetGraphic = inputBg;
            chatInput.lineType = InputField.LineType.SingleLine;
            chatInput.characterLimit = 200;
            chatInput.customCaretColor = true;
            chatInput.caretColor = UITheme.Cyan;
            chatInput.selectionColor = UITheme.A(UITheme.Cyan, 0.35f);
            chatInput.transition = Selectable.Transition.None;
            chatInput.onEndEdit.AddListener(OnChatInputEndEdit);

            var send = TLButton(panel, "Send", 788f, 626f, 180f, 56f, "发送  ↵", UITheme.A(UITheme.Cyan, 0.2f), Color.Lerp(UITheme.Cyan, Color.white, 0.18f),
                SubmitChatInput, 21);
            send.outline.effectColor = UITheme.A(UITheme.Cyan, 0.55f);
            TLText(panel, "Footer", 32f, 688f, 900f, 20f, "Enter 发送  ·  Esc 关闭  ·  后端离线时自动给出本地提示  ·  答案会记录到本次装机会话", 13, UITheme.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true);

            chatBackdrop.gameObject.SetActive(false);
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
            }
            else if (BuildFlow.Current.isPost)
            {
                chatChipQA = "开机自检 POST 要检查哪些地方？";
                chatChipQB = "为什么装完还要做 POST 自检？";
                chatChipQC = "POST 点不亮怎么办？";
            }
            else
            {
                string name = ApiStepMap.PartLabel(BuildFlow.Current.category);
                chatChipQA = "这一步（" + name + "）要怎么做？";
                chatChipQB = "为什么" + name + "要按这个顺序装？";
                chatChipQC = "装" + name + "最容易装错的是什么？";
            }
            Color bg = UITheme.A(UITheme.Panel3, 0.92f);
            UIFactory.StyleButton(chatChipA, chatChipQA, bg, UITheme.Dim, true);
            UIFactory.StyleButton(chatChipB, chatChipQB, bg, UITheme.Dim, true);
            UIFactory.StyleButton(chatChipC, chatChipQC, bg, UITheme.Dim, true);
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
            RebuildChat();
            if (chatInput != null)
            {
                chatInput.text = string.Empty;
                chatInput.ActivateInputField();
            }
        }

        public void HideChat()
        {
            chatOpen = false;
            chatPending = false;
            if (chatInput != null) chatInput.DeactivateInputField();
            if (chatBackdrop != null) chatBackdrop.gameObject.SetActive(false);
        }

        public void AppendChatMessage(ChatRole role, string text, string meta)
        {
            if (string.IsNullOrEmpty(text)) return;
            chatLog.Add(new ChatEntry { role = role, text = text, meta = meta });
            while (chatLog.Count > ChatLogCap) chatLog.RemoveAt(0);
            if (chatOpen)
            {
                RebuildChat();
            }
            else if (role == ChatRole.Insight)
            {
                ShowInsightCard(text, meta);
            }
        }

        public void SetChatPending(bool pending, string label)
        {
            chatPending = pending;
            if (!string.IsNullOrEmpty(label)) chatPendingLabel = label;
            if (chatOpen) RebuildChat();
        }

        private void SendQuickQuestion(string question)
        {
            if (!chatOpen) return;
            if (chatInput != null) chatInput.text = string.Empty;
            if (app != null) app.SubmitAssistantQuestion(question);
            if (chatInput != null) chatInput.ActivateInputField();
        }

        private void SubmitChatInput()
        {
            if (!chatOpen || chatInput == null) return;
            if (chatSubmitFrame == Time.frameCount) return;
            string q = (chatInput.text ?? string.Empty).Trim();
            if (q.Length == 0) return;
            chatSubmitFrame = Time.frameCount;
            chatInput.text = string.Empty;
            if (app != null) app.SubmitAssistantQuestion(q);
            chatInput.ActivateInputField();
        }

        private void OnChatInputEndEdit(string _)
        {
            if (!chatOpen) return;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) SubmitChatInput();
        }

        private void UpdateAssistantInput()
        {
            if (!chatOpen || chatInput == null) return;
            if (chatInput.isFocused && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) SubmitChatInput();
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
                    fill = UITheme.A(UITheme.Cyan, 0.15f);
                    border = UITheme.A(UITheme.Cyan, 0.5f);
                    textColor = UITheme.Text;
                    metaColor = UITheme.Dim;
                    break;
                case ChatRole.Local:
                    fill = UITheme.A(UITheme.Panel2, 0.92f);
                    border = UITheme.A(UITheme.Amber, 0.5f);
                    textColor = UITheme.Text;
                    metaColor = UITheme.Amber;
                    break;
                case ChatRole.Insight:
                    fill = UITheme.A(UITheme.Violet, 0.12f);
                    border = UITheme.A(UITheme.Violet, 0.6f);
                    textColor = UITheme.Text;
                    metaColor = Color.Lerp(UITheme.Violet, Color.white, 0.25f);
                    break;
                default:
                    fill = UITheme.A(UITheme.Panel2, 0.97f);
                    border = UITheme.A(UITheme.Line, 0.95f);
                    textColor = UITheme.Text;
                    metaColor = UITheme.Dim;
                    break;
            }

            var row = TL(chatContent, "Message " + role, 0f, top, ChatViewW, 10f);

            // Measure first at max width, then settle on the natural bubble width and re-measure the wrapped text.
            var measure = TLText(row, "Measure", padX, padY, maxBubbleW - padX * 2f, 24f, entry.text, 18, textColor, TextAnchor.UpperLeft);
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
            Text body = TLText(bubbleRt, "Text", padX, padY, innerW, textH, entry.text, 18, textColor, TextAnchor.UpperLeft);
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
