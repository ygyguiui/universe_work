using UnityEngine;
using UnityEngine.UI;

namespace Starforge
{
    /// <summary>Lightweight first-person assembly prompt. It only gives feedback — picking up and placing is driven by the reticle controller.</summary>
    public partial class GameUI
    {
        private RectTransform assemblyPromptRoot;
        private CanvasGroup assemblyPromptGroup;
        private Outline assemblyPromptOutline;
        private Image assemblyPromptAccent;
        private Image assemblyPromptKeyCap;
        private Text assemblyPromptKeyText;
        private Text assemblyPromptTitle;
        private Text assemblyPromptAction;
        private Text assemblyInputHint;
        private float assemblyPromptAlpha;
        private float assemblyPromptTarget;

        private void BuildAssemblyHud()
        {
            assemblyPromptRoot = BC(canvas.transform, "FIRST PERSON ASSEMBLY PROMPT", 88f, 780f, 68f);
            assemblyPromptGroup = UIFactory.AddCanvasGroup(assemblyPromptRoot, 0f, false, false);
            UIFactory.AddImage(assemblyPromptRoot, UITheme.A(UITheme.Ink, 0.945f), true);
            assemblyPromptOutline = assemblyPromptRoot.gameObject.AddComponent<Outline>();
            assemblyPromptOutline.effectColor = UITheme.A(UITheme.Cyan, 0.62f);
            assemblyPromptOutline.effectDistance = new Vector2(1.6f, -1.6f);
            assemblyPromptAccent = TLImage(assemblyPromptRoot, "Carry Accent", 0f, 10f, 4f, 48f, UITheme.Cyan, true);
            assemblyPromptKeyCap = TLImage(assemblyPromptRoot, "Keycap", 20f, 13f, 42f, 42f, UITheme.Cyan, true);
            assemblyPromptKeyText = TLText(assemblyPromptKeyCap.transform, "Key", 0f, -1f, 42f, 42f, "E", 23, UITheme.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            assemblyPromptTitle = TLText(assemblyPromptRoot, "Assembly Prompt Title", 78f, 6f, 550f, 30f, "拿起配件", 23, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            assemblyPromptAction = TLText(assemblyPromptRoot, "Assembly Prompt Action", 78f, 35f, 550f, 25f, "点击左键或按 E 拿起", 18, UITheme.Cyan, TextAnchor.MiddleLeft);
            // Long guidance lines shrink slightly instead of wrapping out of the bar.
            assemblyPromptAction.horizontalOverflow = HorizontalWrapMode.Overflow;
            assemblyPromptAction.resizeTextForBestFit = true;
            assemblyPromptAction.resizeTextMinSize = 12;
            assemblyPromptAction.resizeTextMaxSize = 18;
            assemblyInputHint = TLText(assemblyPromptRoot, "Assembly Input Hint", 640f, 19f, 124f, 26f, "左键 / E 互动", 15, UITheme.Dim, TextAnchor.MiddleRight, FontStyle.Normal, true);
            BuildPartInfoCard();
        }

        /// <summary>Shown only for the first-person free-hand assembly flow (bench aim, carried part, aligned chassis bay).</summary>
        public void SetCarryPrompt(bool visible, string title, string hint, Color accent)
        {
            if (assemblyPromptGroup == null) return;
            assemblyPromptTarget = visible ? 1f : 0f;
            if (!visible) return;
            Color light = Color.Lerp(accent, Color.white, 0.26f);
            assemblyPromptTitle.text = VrCopy(title);
            assemblyPromptAction.text = VrCopy(hint);
            assemblyPromptAction.color = light;
            assemblyPromptOutline.effectColor = UITheme.A(accent, 0.82f);
            assemblyPromptAccent.color = accent;
            assemblyPromptKeyCap.color = Color.Lerp(accent, Color.white, 0.10f);
        }

        private void UpdateAssemblyHudAnimation()
        {
            assemblyPromptAlpha = Mathf.MoveTowards(assemblyPromptAlpha, assemblyPromptTarget, Time.unscaledDeltaTime * 9f);
            if (assemblyPromptGroup != null) assemblyPromptGroup.alpha = assemblyPromptAlpha;
        }

        // ---- PRD FR-17: part info card (name / specs / one-line role) while a part is hovered or carried ----

        private RectTransform partCardRoot;
        private CanvasGroup partCardGroup;
        private Image partCardAccent;
        private Text partCardName;
        private Text partCardTier;
        private Text partCardSpec;
        private Text partCardRole;
        private PartCategory? partCardCategory;
        private string partCardSpecId;
        private float partCardAlpha;

        private void BuildPartInfoCard()
        {
            partCardRoot = UIFactory.Rect(canvas.transform, "PART INFO CARD", 1f, 1f, -36f, -364f, 372f, 132f, 1f, 1f);
            partCardGroup = UIFactory.AddCanvasGroup(partCardRoot, 0f, false, false);
            var bg = UIFactory.AddImage(partCardRoot, UITheme.A(UITheme.Ink, 0.93f), true);
            UIFactory.AddBorder(bg, UITheme.A(UITheme.Cyan, 0.55f), 1.5f, true);
            partCardAccent = TLImage(partCardRoot, "Part Accent", 0f, 12f, 4f, 108f, UITheme.Cyan, true);
            TLText(partCardRoot, "Part Eyebrow", 22f, 10f, 220f, 22f, "PART DOSSIER  //  零件信息", 13, UITheme.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            partCardTier = TLText(partCardRoot, "Part Tier", 190f, 10f, 160f, 22f, "", 12, UITheme.Amber, TextAnchor.MiddleRight, FontStyle.Normal, true);
            partCardName = TLText(partCardRoot, "Part Name", 22f, 32f, 334f, 30f, "", 21, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            partCardSpec = TLText(partCardRoot, "Part Spec", 22f, 64f, 334f, 24f, "", 14, UITheme.Dim, TextAnchor.MiddleLeft);
            partCardRole = TLText(partCardRoot, "Part Role", 22f, 90f, 334f, 36f, "", 15, UITheme.Text, TextAnchor.UpperLeft);
            partCardRoot.gameObject.SetActive(false);
        }

        private void UpdatePartInfoCard()
        {
            if (partCardRoot == null || app == null) return;
            PartCategory? wanted = null;
            if (app.PlayerInputEnabled && app.CurrentRoom == "studio" && !GameState.Powered && app.Drag != null)
            {
                if (app.Drag.IsHoldingPart && app.Drag.HeldCategory.HasValue) wanted = app.Drag.HeldCategory;
                else if (!app.Drag.IsCarryingPanel) wanted = app.Drag.HoveredBenchCategory;
            }
            PartSpec wantedSpec = wanted.HasValue ? GameState.GetSelected(wanted.Value) : null;
            string wantedSpecId = wantedSpec != null ? wantedSpec.id : null;
            if (wanted.HasValue && (!partCardCategory.HasValue || partCardCategory.Value != wanted.Value || partCardSpecId != wantedSpecId))
            {
                partCardCategory = wanted;
                partCardSpecId = wantedSpecId;
                PartSpec spec = wantedSpec;
                if (spec != null)
                {
                    Color accent = Catalog.CategoryColor(wanted.Value);
                    partCardAccent.color = accent;
                    partCardName.text = spec.name;
                    partCardTier.text = spec.tierLabel;
                    partCardTier.color = Color.Lerp(accent, Color.white, 0.25f);
                    string specLine = "";
                    if (spec.specLabels != null && spec.specValues != null && spec.specLabels.Length > 0 && spec.specValues.Length > 0)
                        specLine = spec.specLabels[0] + "  " + spec.specValues[0];
                    if (spec.specLabels != null && spec.specValues != null && spec.specLabels.Length > 1 && spec.specValues.Length > 1)
                        specLine += "   ·   " + spec.specLabels[1] + "  " + spec.specValues[1];
                    partCardSpec.text = specLine;
                    partCardRole.text = spec.tagline;
                }
            }
            if (!wanted.HasValue)
            {
                partCardCategory = null;
                partCardSpecId = null;
            }
            partCardAlpha = Mathf.MoveTowards(partCardAlpha, wanted.HasValue ? 1f : 0f, Time.unscaledDeltaTime * 7.5f);
            if (partCardGroup != null) partCardGroup.alpha = partCardAlpha;
            bool show = partCardAlpha > 0.005f;
            if (partCardRoot.gameObject.activeSelf != show) partCardRoot.gameObject.SetActive(show);
        }
    }
}
