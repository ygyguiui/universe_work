using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Starforge
{
    /// <summary>PRD §4.4 / FR-11 / FR-12: POST failure list and the end-of-build settlement sheet.</summary>
    public partial class GameUI
    {
        private RectTransform resultBackdrop;
        private CanvasGroup resultGroup;
        private Text resultGradeText;
        private Text resultScoreText;
        private Text resultTimeValue;
        private Text resultErrorValue;
        private Text resultHintValue;
        private Text resultBestValue;
        private Text resultCommentLabel;
        private Text resultCommentText;
        private Text resultDetailsText;
        private bool resultVisible;

        private RectTransform postFailRoot;
        private CanvasGroup postFailGroup;
        private Text postFailTitle;
        private Text postFailBody;
        private Text postFailFoot;
        private Coroutine postFailRoutine;
        private int postFailToken;

        public bool ResultOpen { get { return resultVisible; } }
        private bool lastResultCommentFromBackend;
        public bool LastResultCommentFromBackend { get { return lastResultCommentFromBackend; } }
        public string ResultCommentText { get { return resultCommentText != null ? resultCommentText.text : string.Empty; } }

        private void BuildResult()
        {
            var backdrop = UIFactory.Fill("Build Result Backdrop", canvas.transform);
            resultBackdrop = backdrop;
            UIFactory.AddImage(backdrop, new Color(0.004f, 0.008f, 0.018f, 0.90f), false, false, true);
            resultGroup = UIFactory.AddCanvasGroup(backdrop, 0f, true, true);

            var card = UIFactory.Rect(backdrop, "Build Result Card", 0.5f, 0.5f, 0f, 0f, 880f, 620f);
            var bg = UIFactory.AddImage(card, UITheme.A(UITheme.Ink, 0.985f), true);
            UIFactory.AddBorder(bg, UITheme.A(UITheme.Good, 0.72f), 1.6f, true);
            TLImage(card, "Top Accent", 0f, 0f, 880f, 4f, UITheme.Good, true);
            TLText(card, "Eyebrow", 40f, 26f, 520f, 28f, "POST PASSED  //  装机完成", 18, UITheme.Good, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            TLText(card, "Eyebrow Right", 540f, 26f, 300f, 28f, "STARFORGE  ·  BAY 07", 15, UITheme.Dim, TextAnchor.MiddleRight, FontStyle.Normal, true);
            resultGradeText = TLText(card, "Grade", 40f, 62f, 560f, 58f, "S  教科书级装机", 40, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold, false, true, true);
            resultScoreText = TLText(card, "Score", 596f, 24f, 244f, 96f, "100", 86, UITheme.Good, TextAnchor.MiddleRight, FontStyle.Bold, false, true, true);
            TLText(card, "Score Label", 596f, 120f, 244f, 22f, "综合评分  /  100", 14, UITheme.Dim, TextAnchor.MiddleRight, FontStyle.Normal, true);

            resultTimeValue = BuildResultStat(card, "用时", 40f);
            resultErrorValue = BuildResultStat(card, "错误", 240f);
            resultHintValue = BuildResultStat(card, "提示", 440f);
            resultBestValue = BuildResultStat(card, "最佳成绩", 620f, 212f);

            TLImage(card, "Divider A", 40f, 246f, 800f, 1f, UITheme.A(UITheme.Line, 0.7f));
            resultCommentLabel = TLText(card, "Comment Label", 40f, 258f, 720f, 22f, "AI 评语  //  COACH NOTES（本地模板）", 14, UITheme.Cyan, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            resultCommentLabel.supportRichText = false;
            resultCommentText = TLText(card, "Comment", 40f, 282f, 800f, 92f, "", 16, UITheme.Text, TextAnchor.UpperLeft);
            resultCommentText.resizeTextForBestFit = true;
            resultCommentText.resizeTextMinSize = 11;
            resultCommentText.resizeTextMaxSize = 16;
            resultCommentText.verticalOverflow = VerticalWrapMode.Truncate;
            TLText(card, "Detail Label", 40f, 380f, 600f, 22f, "错误明细  //  ERROR LOG", 14, UITheme.Amber, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            resultDetailsText = TLText(card, "Details", 40f, 404f, 800f, 96f, "", 15, UITheme.Dim, TextAnchor.UpperLeft);

            TLButton(card, "Replay", 40f, 518f, 250f, 50f, "再来一次  ·  F2", UITheme.A(UITheme.Good, 0.16f), Color.Lerp(UITheme.Good, Color.white, 0.16f), () => { if (app != null) app.RestartDemo(); }, 20);
            TLButton(card, "Keep Browsing", 306f, 518f, 250f, 50f, "继续查看", UITheme.A(UITheme.Panel3, 0.95f), UITheme.Dim, () => { if (app != null) app.CloseResult(); }, 20);
            TLText(card, "Result Foot", 40f, 586f, 800f, 18f, "评分规则：100 − 错误×5 − 提示×3 − 每超 30s 扣 1 分（下限 0）", 12, UITheme.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true);

            resultBackdrop.gameObject.SetActive(false);
        }

        private Text BuildResultStat(Transform card, string label, float x, float width = 180f)
        {
            TLText(card, "Stat Label " + label, x, 168f, width, 20f, label, 14, UITheme.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            return TLText(card, "Stat Value " + label, x, 190f, width, 34f, "—", 23, UITheme.Text, TextAnchor.MiddleLeft, FontStyle.Bold, true);
        }

        public void ShowResult(string grade, int score, string timeText, int errors, int hints, string bestText, string comment, string[] details)
        {
            if (resultBackdrop == null) return;
            resultVisible = true;
            resultBackdrop.gameObject.SetActive(true);
            resultGroup.alpha = 1f;
            resultGroup.blocksRaycasts = true;
            resultGroup.interactable = true;
            resultGradeText.text = grade;
            resultScoreText.text = score.ToString();
            Color scoreColor = score >= 85 ? UITheme.Good : (score >= 70 ? UITheme.Cyan : UITheme.Amber);
            resultScoreText.color = scoreColor;
            resultTimeValue.text = timeText;
            resultErrorValue.text = errors.ToString();
            resultErrorValue.color = errors > 0 ? UITheme.Danger : UITheme.Text;
            resultHintValue.text = hints.ToString();
            resultHintValue.color = hints > 0 ? UITheme.Amber : UITheme.Text;
            resultBestValue.text = bestText;
            resultCommentText.text = comment;
            lastResultCommentFromBackend = false;
            resultCommentLabel.text = "AI 评语  //  COACH NOTES（本地模板）";
            resultCommentLabel.color = UITheme.Cyan;
            resultDetailsText.text = details != null && details.Length > 0 ? string.Join("\n", details) : "没有记录到任何错误";
        }

        public void HideResult()
        {
            resultVisible = false;
            if (resultGroup != null)
            {
                resultGroup.alpha = 0f;
                resultGroup.blocksRaycasts = false;
                resultGroup.interactable = false;
            }
            if (resultBackdrop != null) resultBackdrop.gameObject.SetActive(false);
        }

        /// <summary>PRD FR-37: the local template is shown immediately, then swapped for the coach comment when it arrives.</summary>
        public void SetResultCommentPending()
        {
            if (resultCommentLabel == null) return;
            resultCommentLabel.text = "AI 评语  //  COACH NOTES  ·  正在请求 AI 评语…";
            resultCommentLabel.color = UITheme.A(UITheme.Cyan, 0.85f);
        }

        /// <summary>Applies the backend settlement comment (comment == null keeps the local template and only updates the label).</summary>
        public void UpdateResultComment(string comment, string[] tips, string sourceLabel)
        {
            if (resultCommentText == null || resultCommentLabel == null) return;
            if (!string.IsNullOrEmpty(comment))
            {
                string text = comment.Trim();
                if (tips != null && tips.Length > 0)
                {
                    var clean = new List<string>();
                    for (int i = 0; i < tips.Length && clean.Count < 3; i++)
                        if (!string.IsNullOrEmpty(tips[i])) clean.Add(tips[i].Trim());
                    if (clean.Count > 0) text += "\n建议：" + string.Join("；", clean.ToArray());
                }
                resultCommentText.text = text;
                lastResultCommentFromBackend = true;
            }
            resultCommentLabel.text = "AI 评语  //  COACH NOTES  ·  " + (string.IsNullOrEmpty(sourceLabel) ? "已更新" : sourceLabel);
            resultCommentLabel.color = string.IsNullOrEmpty(comment) ? UITheme.Amber : UITheme.Cyan;
        }

        private void BuildPostFail()
        {
            postFailRoot = BC(canvas.transform, "POST Failure Card", 236f, 780f, 190f);
            postFailGroup = UIFactory.AddCanvasGroup(postFailRoot, 0f, false, false);
            var bg = UIFactory.AddImage(postFailRoot, UITheme.A(UITheme.Ink, 0.965f), true);
            UIFactory.AddBorder(bg, UITheme.A(UITheme.Danger, 0.88f), 1.6f, true);
            TLImage(postFailRoot, "Accent", 0f, 12f, 4f, 40f, UITheme.Danger, true);
            postFailTitle = TLText(postFailRoot, "Title", 24f, 10f, 720f, 28f, "POST 失败  ·  自检未通过", 20, UITheme.Danger, TextAnchor.MiddleLeft, FontStyle.Bold);
            postFailBody = TLText(postFailRoot, "Body", 24f, 42f, 732f, 106f, "", 16, UITheme.Text, TextAnchor.UpperLeft);
            postFailFoot = TLText(postFailRoot, "Foot", 24f, 152f, 732f, 22f, "按电源键可重新自检  ·  修好后再开机", 14, UITheme.Dim, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            postFailRoot.gameObject.SetActive(false);
        }

        /// <summary>PRD FR-11: localized failure list, shown while the matching bays flash red in the world.</summary>
        public void ShowPostFail(string title, List<BuildErrorEntry> problems, float duration)
        {
            if (postFailRoot == null) return;
            postFailTitle.text = title;
            var lines = new List<string>();
            int max = Mathf.Min(problems.Count, 4);
            for (int i = 0; i < max; i++) lines.Add("·  " + problems[i].message);
            if (problems.Count > max) lines.Add("·  … 还有 " + (problems.Count - max) + " 项问题");
            postFailBody.text = string.Join("\n", lines.ToArray());
            postFailFoot.text = "共 " + problems.Count + " 项未通过  ·  修好后按电源键重新自检";
            if (postFailRoutine != null) StopCoroutine(postFailRoutine);
            postFailToken++;
            postFailRoot.gameObject.SetActive(true);
            postFailRoutine = StartCoroutine(PostFailRoutine(postFailToken, duration));
        }

        private IEnumerator PostFailRoutine(int token, float duration)
        {
            float fade = 0.18f;
            float t = 0f;
            while (t < fade)
            {
                if (token != postFailToken) yield break;
                t += Time.unscaledDeltaTime;
                postFailGroup.alpha = Mathf.Clamp01(t / fade);
                yield return null;
            }
            postFailGroup.alpha = 1f;
            float hold = Mathf.Max(0.2f, duration - fade * 2f);
            t = 0f;
            while (t < hold)
            {
                if (token != postFailToken) yield break;
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            t = 0f;
            while (t < fade)
            {
                if (token != postFailToken) yield break;
                t += Time.unscaledDeltaTime;
                postFailGroup.alpha = 1f - Mathf.Clamp01(t / fade);
                yield return null;
            }
            postFailGroup.alpha = 0f;
            postFailRoot.gameObject.SetActive(false);
            postFailRoutine = null;
        }
    }
}
