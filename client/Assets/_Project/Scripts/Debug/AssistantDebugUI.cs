// AssistantDebugUI.cs
// 最小可跑验证面板：不建 Canvas、不搭 UI 层级，挂上就能 Play。
// 用法：空物体挂 AIChatClient + 本脚本 → Play → 输入问题 → 回车。
// 目的只有一个：证明 Unity → 本地后端 → 回答 这条链路在本机是通的。

using System.Collections.Generic;
using System.Text;
using BuildItVR.Net;
using UnityEngine;

namespace BuildItVR.DebugTools
{
    [RequireComponent(typeof(AIChatClient))]
    public class AssistantDebugUI : MonoBehaviour
    {
        private static readonly int[] Steps = { 1, 2, 3, 4, 5, 6, 7, 8 };

        private static readonly Dictionary<int, string> SampleQuestions = new Dictionary<int, string>
        {
            { 1, "CPU 三角怎么对准插槽？" },
            { 2, "内存插哪两个槽？" },
            { 3, "M.2 是平着插还是斜着插？" },
            { 4, "散热器风扇线插哪个接口？" },
            { 5, "主板入箱前要先装好什么？" },
            { 6, "24pin 和 CPU 8pin 分别插哪？" },
            { 7, "显卡卡扣怎么确认锁住了？" },
            { 8, "开机风扇转但不显示，先查什么？" }
        };

        private AIChatClient _client;
        private string _question = string.Empty;
        private int _step = 2;
        private string _answer = "点 Play 后输入问题，回车发送。后端没起也能用，会走本地兜底。";
        private string _meta = string.Empty;
        private readonly List<string> _history = new List<string>();

        private void Awake()
        {
            _client = GetComponent<AIChatClient>();
        }

        private void OnEnable()
        {
            _client.AnswerReceived += HandleAnswer;
        }

        private void OnDisable()
        {
            _client.AnswerReceived -= HandleAnswer;
        }

        private void HandleAnswer(AiAnswer answer)
        {
            _answer = answer.text;
            _meta = $"{SourceLabel(answer.source)} · {answer.latencyMs} ms";
            _history.Insert(0, $"[第{_step}步] {_answer}");
            if (_history.Count > 6)
            {
                _history.RemoveAt(_history.Count - 1);
            }
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(24, 24, 620, 520), GUI.skin.box);
            GUILayout.Label("<b>BuildIt VR · AI 助教联调面板</b>", RichLabel());
            GUILayout.Label($"后端：{(_client.ServerOnline ? "在线" : "离线/未知")}    地址：127.0.0.1:8000");

            GUILayout.Space(6);
            GUILayout.Label("当前步骤（stepIndex 会随请求发给后端）：");
            GUILayout.BeginHorizontal();
            foreach (int step in Steps)
            {
                bool active = step == _step;
                if (GUILayout.Toggle(active, step.ToString(), GUI.skin.button) != active)
                {
                    _step = step;
                    _question = SampleQuestions.TryGetValue(step, out string sample) ? sample : string.Empty;
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label("问题：");
            GUI.SetNextControlName("QuestionField");
            _question = GUILayout.TextField(_question ?? string.Empty, GUILayout.Height(28));

            bool submitted = GUILayout.Button("发送（或按回车）", GUILayout.Height(30));
            if (Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter) &&
                GUI.GetNameOfFocusedControl() == "QuestionField")
            {
                submitted = true;
                Event.current.Use();
            }

            if (submitted)
            {
                SendQuestion();
            }

            GUILayout.Space(8);
            GUILayout.Label("<b>回答</b>", RichLabel());
            GUILayout.TextArea(_answer ?? string.Empty, GUILayout.Height(70));
            GUILayout.Label(_meta);

            GUILayout.Space(6);
            GUILayout.Label("<b>最近记录</b>", RichLabel());
            foreach (string line in _history)
            {
                GUILayout.Label(line);
            }

            GUILayout.EndArea();
        }

        private void SendQuestion()
        {
            if (string.IsNullOrWhiteSpace(_question))
            {
                _answer = "先写个问题，别让按钮白按。";
                return;
            }
            if (_client.IsBusy)
            {
                _meta = "上一个请求还在飞，等一下。";
                return;
            }

            _answer = "思考中…";
            _meta = string.Empty;
            _client.Ask(
                sessionId: "s_editor_" + System.DateTime.Now.ToString("HHmmss"),
                stepIndex: _step,
                question: _question.Trim(),
                lastError: null,
                installedParts: null,
                onDone: _ => { });
        }

        private static GUIStyle RichLabel()
        {
            var style = new GUIStyle(GUI.skin.label) { richText = true };
            return style;
        }

        private static string SourceLabel(AiSource source)
        {
            switch (source)
            {
                case AiSource.Ai: return "本地模型";
                case AiSource.Cache: return "缓存";
                case AiSource.Fallback: return "服务端兜底";
                case AiSource.Mock: return "Mock";
                default: return "本地兜底（离线）";
            }
        }
    }
}
