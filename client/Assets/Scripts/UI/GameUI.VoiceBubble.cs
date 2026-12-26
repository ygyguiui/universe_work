using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Starforge
{
    /// <summary>
    /// Compact, display-only speech transcript that floats beside Miibot while the player talks to the AI coach.
    /// It never enters the modal chat mode: no input box, no buttons, no backdrop — the player keeps building,
    /// the robot swings in beside the bubble, shows what was said and what the coach answered, then both drift away.
    /// </summary>
    public partial class GameUI
    {
        private const float VoiceBubbleW = 660f;
        private const float VoiceBubblePadX = 16f;
        private const float VoiceBubblePadY = 14f;
        private const float VoiceBubbleRightMargin = 28f;
        private const float VoiceBubbleBottomMargin = 22f;
        private const float VoiceBubbleAutoHide = 16f;

        private Canvas voiceBubbleCanvas;
        private RectTransform voiceBubblePanel;
        private RectTransform voiceBubbleContent;
        private bool voiceBubbleOpen;
        private string voiceBubbleUser = string.Empty;
        private string voiceBubbleAiFull = string.Empty;
        private string voiceBubbleStatus = string.Empty;
        private bool voiceBubbleAiLocal;
        private bool voiceBubbleError;
        private int voiceBubbleReveal = -1;
        private Coroutine voiceBubbleTypeRoutine;
        private Coroutine voiceBubbleHideRoutine;

        public bool VoiceBubbleVisible { get { return voiceBubbleOpen; } }
        public Canvas VoiceBubbleCanvas { get { return voiceBubbleCanvas; } }
        public string VoiceBubbleUserSaid { get { return voiceBubbleUser; } }
        public string VoiceBubbleAssistantSaid { get { return voiceBubbleAiFull; } }
        public string VoiceBubbleStatusText { get { return voiceBubbleStatus; } }

        // ── Construction ──────────────────────────────────────────────────────

        private void BuildVoiceBubble()
        {
            // Display-only canvas: intentionally no GraphicRaycaster so the controller laser / mouse ignore it.
            var go = new GameObject("STARFORGE UI // Voice Bubble Canvas", typeof(Canvas), typeof(CanvasScaler));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            voiceBubbleCanvas = go.GetComponent<Canvas>();
            voiceBubbleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            voiceBubbleCanvas.sortingOrder = 109;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(UITheme.RefW, UITheme.RefH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var root = UIFactory.Fill("Voice Bubble Root", go.transform);
            voiceBubblePanel = UIFactory.Rect(root, "Voice Bubble Panel", 1f, 0f, -VoiceBubbleRightMargin, VoiceBubbleBottomMargin,
                VoiceBubbleW, 120f, 1f, 0f);
            AddVoiceFrame(voiceBubblePanel, new Color(0.026f, 0.045f, 0.078f, 0.66f), UITheme.A(UITheme.Cyan, 0.42f), 1.5f);

            voiceBubbleContent = TL(voiceBubblePanel, "Voice Bubble Content", VoiceBubblePadX, VoiceBubblePadY,
                VoiceBubbleW - VoiceBubblePadX * 2f, 10f);
            voiceBubblePanel.gameObject.SetActive(false);
            voiceBubbleCanvas.gameObject.SetActive(false);
        }

        // ── Open / close / content ────────────────────────────────────────────

        /// <summary>Starts (or restarts) a fresh speech exchange next to Miibot. Call before the mic starts listening.</summary>
        public void OpenVoiceBubble(string status = null)
        {
            if (voiceBubbleCanvas == null) return;
            StopVoiceBubbleType();
            StopVoiceBubbleHide();
            bool wasOpen = voiceBubbleOpen;
            if (!wasOpen)
            {
                voiceBubbleUser = string.Empty;
                voiceBubbleAiFull = string.Empty;
                voiceBubbleAiLocal = false;
                voiceBubbleError = false;
            }
            else
            {
                // A new spoken question always starts a clean exchange.
                ResetVoiceBubbleExchange();
            }
            voiceBubbleOpen = true;
            voiceBubbleStatus = string.IsNullOrEmpty(status) ? "正在听你说话… 再按一次结束（最长 10 秒）" : status;
            if (!voiceBubbleCanvas.gameObject.activeSelf) voiceBubbleCanvas.gameObject.SetActive(true);
            if (!voiceBubblePanel.gameObject.activeSelf) voiceBubblePanel.gameObject.SetActive(true);
            RebuildVoiceBubble();
        }

        private void ResetVoiceBubbleExchange()
        {
            voiceBubbleUser = string.Empty;
            voiceBubbleAiFull = string.Empty;
            voiceBubbleStatus = string.Empty;
            voiceBubbleAiLocal = false;
            voiceBubbleError = false;
            voiceBubbleReveal = -1;
        }

        public void SetVoiceBubbleStatus(string status)
        {
            if (!voiceBubbleOpen) OpenVoiceBubble(status);
            else
            {
                voiceBubbleStatus = status ?? string.Empty;
                if (!string.IsNullOrEmpty(voiceBubbleStatus)) voiceBubbleError = false;
                RebuildVoiceBubble();
            }
        }

        /// <summary>Shows a recoverable voice failure inside the bubble (no modal, auto-hides soon).</summary>
        public void ShowVoiceBubbleError(string message)
        {
            if (voiceBubbleCanvas == null || string.IsNullOrEmpty(message)) return;
            if (!voiceBubbleOpen) OpenVoiceBubble(message);
            StopVoiceBubbleType();
            voiceBubbleError = true;
            voiceBubbleStatus = message;
            voiceBubbleAiFull = string.Empty;
            RebuildVoiceBubble();
            ScheduleVoiceBubbleHide(6f);
        }

        /// <summary>Called from AppendChatMessage for User / Assistant / Local lines while the bubble is open.</summary>
        private void PushVoiceBubbleExchange(ChatRole role, string text, string meta)
        {
            if (!voiceBubbleOpen) return;
            if (role == ChatRole.Insight) return;
            if (role == ChatRole.User)
            {
                StopVoiceBubbleType();
                StopVoiceBubbleHide();
                voiceBubbleUser = text;
                voiceBubbleAiFull = string.Empty;
                voiceBubbleStatus = string.Empty;
                voiceBubbleAiLocal = false;
                voiceBubbleError = false;
                voiceBubbleReveal = -1;
                RebuildVoiceBubble();
                return;
            }
            // Assistant / Local answer.
            StopVoiceBubbleType();
            voiceBubbleAiFull = text;
            voiceBubbleAiLocal = role == ChatRole.Local;
            voiceBubbleStatus = string.Empty;
            voiceBubbleError = false;
            if (text.Length > 1 && isActiveAndEnabled)
            {
                voiceBubbleReveal = 0;
                voiceBubbleTypeRoutine = StartCoroutine(VoiceBubbleTypeRoutine(text));
            }
            else
            {
                voiceBubbleReveal = -1;
                RebuildVoiceBubble();
                ScheduleVoiceBubbleHide(VoiceBubbleAutoHide);
            }
        }

        /// <summary>Mirrors the "thinking…" state into the bubble while a spoken question waits for the coach.</summary>
        private void RefreshVoiceBubblePending()
        {
            if (!voiceBubbleOpen) return;
            if (chatPending)
            {
                voiceBubbleStatus = chatPendingLabel;
                voiceBubbleError = false;
                RebuildVoiceBubble();
            }
        }

        public void HideVoiceBubble()
        {
            StopVoiceBubbleType();
            StopVoiceBubbleHide();
            voiceBubbleOpen = false;
            ResetVoiceBubbleExchange();
            voiceBubbleStatus = string.Empty;
            if (voiceBubblePanel != null) voiceBubblePanel.gameObject.SetActive(false);
            if (voiceBubbleCanvas != null) voiceBubbleCanvas.gameObject.SetActive(false);
        }

        // ── Typewriter / auto-hide ────────────────────────────────────────────

        private void StopVoiceBubbleType()
        {
            if (voiceBubbleTypeRoutine != null)
            {
                StopCoroutine(voiceBubbleTypeRoutine);
                voiceBubbleTypeRoutine = null;
            }
        }

        private IEnumerator VoiceBubbleTypeRoutine(string full)
        {
            int len = full.Length;
            while (voiceBubbleOpen && voiceBubbleReveal >= 0 && voiceBubbleReveal < len)
            {
                voiceBubbleReveal = Mathf.Min(len, voiceBubbleReveal + 4);
                RebuildVoiceBubble();
                yield return new WaitForSecondsRealtime(0.028f);
            }
            voiceBubbleReveal = -1;
            voiceBubbleTypeRoutine = null;
            if (voiceBubbleOpen) RebuildVoiceBubble();
            ScheduleVoiceBubbleHide(VoiceBubbleAutoHide);
        }

        private void ScheduleVoiceBubbleHide(float seconds)
        {
            StopVoiceBubbleHide();
            if (!voiceBubbleOpen || !isActiveAndEnabled) return;
            voiceBubbleHideRoutine = StartCoroutine(VoiceBubbleHideRoutine(seconds));
        }

        private void StopVoiceBubbleHide()
        {
            if (voiceBubbleHideRoutine != null)
            {
                StopCoroutine(voiceBubbleHideRoutine);
                voiceBubbleHideRoutine = null;
            }
        }

        private IEnumerator VoiceBubbleHideRoutine(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (voiceBubbleOpen && Time.unscaledTime < until)
            {
                // Stay while the mic is busy or the coach is still thinking.
                if (chatRecording || chatTranscribing || chatPending)
                {
                    until = Time.unscaledTime + 1f;
                    yield return new WaitForSecondsRealtime(0.2f);
                    continue;
                }
                yield return null;
            }
            voiceBubbleHideRoutine = null;
            if (voiceBubbleOpen && !chatPending && !chatRecording && !chatTranscribing) HideVoiceBubble();
        }

        // ── Layout ────────────────────────────────────────────────────────────

        private void RebuildVoiceBubble()
        {
            if (voiceBubblePanel == null || voiceBubbleContent == null) return;
            for (int i = voiceBubbleContent.childCount - 1; i >= 0; i--)
            {
                GameObject child = voiceBubbleContent.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            float y = 0f;
            if (!string.IsNullOrEmpty(voiceBubbleUser))
                y = BuildVoiceExchangeRow(ChatRole.User, voiceBubbleUser, y);
            if (!string.IsNullOrEmpty(voiceBubbleAiFull))
            {
                string shown = voiceBubbleAiFull;
                if (voiceBubbleReveal >= 0)
                    shown = voiceBubbleAiFull.Substring(0, Mathf.Clamp(voiceBubbleReveal, 0, voiceBubbleAiFull.Length));
                y = BuildVoiceExchangeRow(voiceBubbleAiLocal ? ChatRole.Local : ChatRole.Assistant, shown, y);
            }
            if (!string.IsNullOrEmpty(voiceBubbleStatus))
                y = BuildVoiceStatusRow(voiceBubbleStatus, y);
            if (y <= 0.01f)
                y = 28f;

            float contentW = VoiceBubbleW - VoiceBubblePadX * 2f;
            float contentH = Mathf.Max(10f, y - 10f);
            voiceBubbleContent.sizeDelta = new Vector2(contentW, contentH);
            float panelH = Mathf.Ceil(contentH + VoiceBubblePadY * 2f);

            if (vrPresentation)
            {
                // World-space VR: centred in the VrRig voice bubble canvas, which is parked near Miibot.
                voiceBubblePanel.anchorMin = voiceBubblePanel.anchorMax = new Vector2(0.5f, 0.5f);
                voiceBubblePanel.pivot = new Vector2(0.5f, 0.5f);
                voiceBubblePanel.anchoredPosition = Vector2.zero;
                voiceBubblePanel.sizeDelta = new Vector2(VoiceBubbleW, panelH);
                RectTransform crt = voiceBubbleCanvas.GetComponent<RectTransform>();
                crt.sizeDelta = new Vector2(VoiceBubbleW, panelH);
            }
            else
            {
                // Desktop: docked lower-right, Miibot peeks over its top edge; centre bench remains unobstructed.
                voiceBubblePanel.anchorMin = voiceBubblePanel.anchorMax = new Vector2(1f, 0f);
                voiceBubblePanel.pivot = new Vector2(1f, 0f);
                voiceBubblePanel.anchoredPosition = new Vector2(-VoiceBubbleRightMargin, VoiceBubbleBottomMargin);
                voiceBubblePanel.sizeDelta = new Vector2(VoiceBubbleW, panelH);
            }
        }

        private float BuildVoiceExchangeRow(ChatRole role, string text, float top)
        {
            bool user = role == ChatRole.User;
            float rowW = VoiceBubbleW - VoiceBubblePadX * 2f;
            float maxBubbleW = user ? 500f : 600f;
            const float padX = 16f;
            const float padY = 10f;
            const float labelH = 16f;

            var row = TL(voiceBubbleContent, "Voice Row", 0f, top, rowW, 10f);
            var measure = TLText(row, "Measure", padX, padY, maxBubbleW - padX * 2f, 24f, text, 17, UITheme.Text, TextAnchor.UpperLeft, FontStyle.Normal, false, false, false, false);
            measure.horizontalOverflow = HorizontalWrapMode.Wrap;
            measure.verticalOverflow = VerticalWrapMode.Overflow;
            float natural = measure.preferredWidth;
            float bubbleW = Mathf.Clamp(natural + padX * 2f + 6f, 96f, maxBubbleW);
            float innerW = bubbleW - padX * 2f;
            measure.rectTransform.sizeDelta = new Vector2(innerW, 24f);
            float textH = Mathf.Max(24f, measure.preferredHeight);
            float bubbleH = padY + textH + padY;
            float bubbleY = labelH + 3f;
            float bubbleX = user ? rowW - 2f - bubbleW : 2f;

            Color labelColor = user ? UITheme.Cyan : UITheme.Dim;
            Text label = TLText(row, "Role", user ? rowW - 120f : 4f, 0f, 116f, labelH, user ? "你" : "小助手", 12,
                labelColor, user ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, FontStyle.Normal, true, false, false, false);
            label.supportRichText = false;

            Color fill;
            Color border;
            if (user)
            {
                fill = UITheme.A(UITheme.Cyan, 0.22f);
                border = UITheme.A(UITheme.Cyan, 0.55f);
            }
            else if (role == ChatRole.Local)
            {
                fill = UITheme.A(UITheme.Panel2, 0.58f);
                border = UITheme.A(UITheme.Amber, 0.5f);
            }
            else
            {
                fill = UITheme.A(UITheme.Panel2, 0.62f);
                border = UITheme.A(UITheme.Line, 0.82f);
            }

            var bubbleRt = TL(row, "Bubble", bubbleX, bubbleY, bubbleW, bubbleH);
            AddVoiceFrame(bubbleRt, fill, border, 1.3f);

            measure.gameObject.SetActive(false);
            Destroy(measure.gameObject);

            Text body = TLText(bubbleRt, "Text", padX, padY, innerW, textH, text, 17, UITheme.Text, TextAnchor.UpperLeft, FontStyle.Normal, false, false, false, false);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.rectTransform.sizeDelta = new Vector2(innerW, textH);
            body.supportRichText = false;

            float rowH = bubbleY + bubbleH;
            row.sizeDelta = new Vector2(rowW, rowH);
            return top + rowH + 10f;
        }

        private float BuildVoiceStatusRow(string status, float top)
        {
            float rowW = VoiceBubbleW - VoiceBubblePadX * 2f;
            float maxBubbleW = 600f;
            const float padX = 16f;
            const float padY = 9f;
            const float labelH = 16f;
            Color textColor = voiceBubbleError ? UITheme.Amber : UITheme.Cyan;

            var row = TL(voiceBubbleContent, "Voice Status Row", 0f, top, rowW, 10f);
            var measure = TLText(row, "Measure", padX, padY, maxBubbleW - padX * 2f, 24f, status, 16, textColor, TextAnchor.UpperLeft, FontStyle.Normal, false, false, false, false);
            measure.horizontalOverflow = HorizontalWrapMode.Wrap;
            measure.verticalOverflow = VerticalWrapMode.Overflow;
            float natural = measure.preferredWidth;
            float bubbleW = Mathf.Clamp(natural + padX * 2f + 6f, 110f, maxBubbleW);
            float innerW = bubbleW - padX * 2f;
            measure.rectTransform.sizeDelta = new Vector2(innerW, 24f);
            float textH = Mathf.Max(24f, measure.preferredHeight);
            float bubbleH = padY + textH + padY;
            float bubbleY = labelH + 3f;

            Text label = TLText(row, "Role", 4f, 0f, 116f, labelH, "小助手", 12, UITheme.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, true, false, false, false);
            label.supportRichText = false;

            var bubbleRt = TL(row, "Bubble", 2f, bubbleY, bubbleW, bubbleH);
            AddVoiceFrame(bubbleRt, UITheme.A(UITheme.Panel2, 0.58f), UITheme.A(voiceBubbleError ? UITheme.Amber : UITheme.Cyan, 0.45f), 1.3f);

            measure.gameObject.SetActive(false);
            Destroy(measure.gameObject);

            Text body = TLText(bubbleRt, "Text", padX, padY, innerW, textH, status, 16, textColor, TextAnchor.UpperLeft, FontStyle.Normal, false, false, false, false);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.rectTransform.sizeDelta = new Vector2(innerW, textH);
            body.supportRichText = false;

            float rowH = bubbleY + bubbleH;
            row.sizeDelta = new Vector2(rowW, rowH);
            return top + rowH + 10f;
        }

        /// <summary>
        /// Rounded translucent plate framed by four hairline edge strips. Avoids UI Outline (which clones the whole
        /// quad at ±offset and washes the fill) and avoids putting a bright border plate underneath the translucent
        /// fill (linear-space blending lets that underlay bleed through and tint the whole bubble).
        /// </summary>
        private static void AddVoiceFrame(RectTransform rt, Color fill, Color border, float thickness)
        {
            var bg = UIFactory.AddImage(rt, fill, true);
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;
            const float cornerInset = 10f;
            AddVoiceEdge(rt, "Edge Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(cornerInset, -thickness), new Vector2(-cornerInset, 0f), border);
            AddVoiceEdge(rt, "Edge Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(cornerInset, 0f), new Vector2(-cornerInset, thickness), border);
            AddVoiceEdge(rt, "Edge Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(0f, cornerInset), new Vector2(thickness, -cornerInset), border);
            AddVoiceEdge(rt, "Edge Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-thickness, cornerInset), new Vector2(0f, -cornerInset), border);
        }

        private static void AddVoiceEdge(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var rt = UIFactory.CreateRect(name, parent);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var img = UIFactory.AddImage(rt, color);
            img.raycastTarget = false;
        }
    }
}
