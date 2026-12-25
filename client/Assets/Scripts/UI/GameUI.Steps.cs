using UnityEngine;
using UnityEngine.UI;

namespace Starforge
{
    /// <summary>PRD FR-07 / FR-16 / FR-18: the eight-step progress card in the HUD's left column.</summary>
    public partial class GameUI
    {
        private RectTransform stepCardRoot;
        private Text stepCounterText;
        private Text stepTitleText;
        private Text stepActionText;
        private Text stepWhyText;
        private Text stepTimerText;
        private Text stepErrorText;
        private Text stepHintText;
        private Image stepAccentBar;
        private Button stepWhyButton;
        private readonly Image[] stepDots = new Image[BuildFlow.StepCount];
        private int lastTimerSecond = -1;

        private void BuildStepHud()
        {
            stepCardRoot = TL(hudRoot, "Build Step Card", 36f, 238f, 548f, 240f);
            TLBorder(stepCardRoot, "Background", 0f, 0f, 548f, 240f, UITheme.A(UITheme.Ink, 0.90f), UITheme.A(UITheme.Line, 0.80f));
            stepAccentBar = TLImage(stepCardRoot, "Accent Bar", 0f, 14f, 4f, 96f, UITheme.Cyan, true);
            TLText(stepCardRoot, "Eyebrow", 24f, 10f, 320f, 24f, "BUILD SEQUENCE  //  装机步骤", 15, UITheme.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            stepCounterText = TLText(stepCardRoot, "Step Counter", 336f, 10f, 188f, 24f, "STEP 01 / 08", 15, UITheme.Dim, TextAnchor.MiddleRight, FontStyle.Normal, true);
            stepTitleText = TLText(stepCardRoot, "Step Title", 24f, 34f, 500f, 36f, "主板入箱", 27, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, false, true);
            stepActionText = TLText(stepCardRoot, "Step Action", 24f, 72f, 500f, 46f, "", 17, UITheme.Dim, TextAnchor.UpperLeft);
            stepWhyText = TLText(stepCardRoot, "Step Why", 24f, 122f, 500f, 60f, "", 15, UITheme.Muted, TextAnchor.UpperLeft);
            // PRD FR-18: the "为什么这么做" row is also clickable (works whenever the cursor is released).
            var whyRt = TL(stepCardRoot, "Why Button", 20f, 118f, 508f, 64f);
            var whyImg = UIFactory.AddImage(whyRt, new Color(1f, 1f, 1f, 0.004f), true, false, true);
            stepWhyButton = whyRt.gameObject.AddComponent<Button>();
            stepWhyButton.targetGraphic = whyImg;
            stepWhyButton.transition = Selectable.Transition.None;
            stepWhyButton.onClick.AddListener(() => { if (app != null) app.RequestHint(); });
            TLImage(stepCardRoot, "Divider", 20f, 188f, 508f, 1f, UITheme.A(UITheme.Line, 0.70f));
            stepTimerText = TLText(stepCardRoot, "Timer", 24f, 194f, 150f, 24f, "00:00", 16, UITheme.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            stepErrorText = TLText(stepCardRoot, "Errors", 190f, 194f, 150f, 24f, "错误 0", 16, UITheme.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            stepHintText = TLText(stepCardRoot, "Hints", 350f, 194f, 174f, 24f, "提示 0", 16, UITheme.Dim, TextAnchor.MiddleRight, FontStyle.Normal, true);
            for (int i = 0; i < BuildFlow.StepCount; i++)
                stepDots[i] = TLImage(stepCardRoot, "Step Dot " + i, 24f + i * 62f, 219f, 54f, 6f, UITheme.A(UITheme.Line, 0.85f), true);
            RefreshStepHud();
        }

        /// <summary>Re-reads the whole eight-step flow. Cheap enough to call on every state change and once a second.</summary>
        public void RefreshStepHud()
        {
            if (stepCardRoot == null) return;
            int index = BuildFlow.CurrentIndex;
            BuildStepDef step = BuildFlow.Current;
            bool finished = BuildFlow.Complete;
            string subTag = finished || step.isPost ? null : AssemblyActions.ProgressTag(step.category);
            stepCounterText.text = finished
                ? "STEP 08 / 08  ·  COMPLETE"
                : "STEP " + (index + 1).ToString("00") + " / " + BuildFlow.StepCount.ToString("00") + (string.IsNullOrEmpty(subTag) ? "" : "  ·  " + subTag);
            stepTitleText.text = finished ? "装机完成 · SYSTEM ONLINE" : step.title;
            stepActionText.text = finished
                ? "POST 自检通过，Orbital OS 已进入桌面  ·  可以继续自由查看，或按 F2 开始新的一局"
                : step.action;
            bool revealed = BuildFlow.HintRevealed;
            stepWhyText.text = finished
                ? "最佳成绩会保存在本地  ·  F2 随时重开一局"
                : (revealed ? "为什么：" + step.why : "<color=#7F8CA6>H 或点击此处  查看这一步的原理  ·  为什么要这么做</color>");
            stepWhyText.color = revealed ? UITheme.A(UITheme.Cyan, 0.92f) : UITheme.Muted;
            if (stepWhyButton != null) stepWhyButton.interactable = !finished && !revealed;
            Color accent = finished ? UITheme.Good : Catalog.CategoryColor(step.category);
            stepAccentBar.color = accent;
            stepErrorText.text = "错误 " + BuildFlow.ErrorCount;
            stepErrorText.color = BuildFlow.ErrorCount > 0 ? UITheme.Danger : UITheme.Dim;
            stepHintText.text = "提示 " + BuildFlow.HintCount;
            stepHintText.color = BuildFlow.HintCount > 0 ? UITheme.Amber : UITheme.Dim;
            stepTimerText.text = BuildFlow.FormatTime(BuildFlow.Elapsed);
            stepTimerText.color = BuildFlow.Elapsed > BuildFlow.TargetSeconds ? UITheme.Amber : UITheme.Cyan;
            for (int i = 0; i < stepDots.Length; i++)
            {
                if (stepDots[i] == null) continue;
                bool done = finished || i < index;
                bool now = !finished && i == index;
                stepDots[i].color = done ? UITheme.Good : (now ? accent : UITheme.A(UITheme.Line, 0.85f));
            }
            lastTimerSecond = Mathf.FloorToInt(BuildFlow.Elapsed);
            RefreshChatHeader();
        }

        private void UpdateStepHud()
        {
            if (stepTimerText == null) return;
            int sec = Mathf.FloorToInt(BuildFlow.Elapsed);
            if (sec == lastTimerSecond) return;
            RefreshStepHud();
        }
    }
}
