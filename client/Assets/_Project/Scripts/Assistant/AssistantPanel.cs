// AssistantPanel.cs
// 面板控制器：输入 -> AIChatClient -> 打字机回显。
// 本次优化（相对 12-01 版）：
//   1. 答案逐字显示，空格/回车可跳过（VR 里也能手动 SkipTyping()）；
//   2. 按来源着色：真模型=冷白，兜底/离线=琥珀色，一眼看出是不是真 AI 答的；
//   3. 后端上下线用事件驱动，状态行实时反映「在线 / 离线兜底」；
//   4. 答案区可滚动，打字时自动跟到底部，长回答不会被截断；
//   5. 思考中状态带动画省略号，避免界面看起来卡死。

using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace BuildItVR.Assistant
{
    public class AssistantPanel : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField] private Net.AIChatClient client;
        [SerializeField] private InputField questionInput;
        [SerializeField] private Button askButton;
        [SerializeField] private Text answerText;
        [SerializeField] private Text statusText;
        [SerializeField] private ScrollRect answerScroll;

        [Header("会话")]
        [SerializeField] private string sessionId = "s_001";
        [SerializeField] private int currentStep = 1;

        [Header("文案")]
        [SerializeField] private string thinkingText = "正在思考";
        [SerializeField] private string emptyText = "先写一句问题，例如：内存该插哪两个槽？";
        [SerializeField] private string offlineText = "后端离线 · 走本地兜底";

        [Header("打字机")]
        [SerializeField] private bool typewriterEnabled = true;
        [SerializeField] private float charsPerSecond = 30f;

        static readonly Color ColorNormal = new Color(0.92f, 0.94f, 0.97f, 1f);
        static readonly Color ColorWarn = new Color(0.98f, 0.80f, 0.42f, 1f);
        static readonly Color ColorIdle = new Color(0.72f, 0.76f, 0.84f, 1f);

        bool _waiting;
        bool _skip;
        bool _needScroll;
        float _dotTimer;
        int _dots;
        Coroutine _typing;

        void OnEnable()
        {
            if (askButton != null) askButton.onClick.AddListener(OnAskClicked);
            if (questionInput != null) questionInput.onEndEdit.AddListener(OnInputEndEdit);
            if (client != null)
            {
                client.AnswerReceived += OnAnswer;
                client.ServerOnlineChanged += OnServerState;
            }
            if (statusText != null) statusText.color = ColorIdle;
            SetStatus(string.Empty);
        }

        void OnDisable()
        {
            if (askButton != null) askButton.onClick.RemoveListener(OnAskClicked);
            if (questionInput != null) questionInput.onEndEdit.RemoveListener(OnInputEndEdit);
            if (client != null)
            {
                client.AnswerReceived -= OnAnswer;
                client.ServerOnlineChanged -= OnServerState;
            }
            StopTyping();
        }

        /// <summary>步骤切换时由流程管理器调用，顺便清掉过期答案。</summary>
        public void SetStep(int stepIndex)
        {
            currentStep = Mathf.Clamp(stepIndex, 1, 8);
            StopTyping();
            if (answerText != null) answerText.text = string.Empty;
            SetStatus($"第 {currentStep} 步");
        }

        public void SetSession(string id)
        {
            if (!string.IsNullOrWhiteSpace(id)) sessionId = id.Trim();
        }

        /// <summary>打字过程中想直接看到全文时调用（VR 手柄扳机也能接这里）。</summary>
        public void SkipTyping()
        {
            _skip = true;
        }

        void OnInputEndEdit(string value)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                OnAskClicked();
            }
        }

        public void OnAskClicked()
        {
            string question = questionInput != null ? questionInput.text : string.Empty;
            if (string.IsNullOrWhiteSpace(question))
            {
                SetStatus(emptyText);
                return;
            }

            if (_waiting) return; // 单飞：客户端也会挡，这里只挡重复点击

            if (client == null)
            {
                ShowAnswer("客户端未连接：检查 AIChatClient 是否挂在场景里。", ColorWarn, true);
                return;
            }

            StopTyping();
            if (answerText != null) answerText.text = string.Empty;
            _waiting = true;
            _dots = 0;
            _dotTimer = 0f;
            SetInteractable(false);
            SetStatus(thinkingText);

            client.Ask(sessionId, currentStep, question);
        }

        void OnAnswer(Net.AiAnswer answer)
        {
            _waiting = false;
            SetInteractable(true);

            bool degraded = answer.source == Net.AiSource.Fallback ||
                            answer.source == Net.AiSource.Local ||
                            answer.source == Net.AiSource.Mock;

            if (statusText != null) statusText.color = degraded ? ColorWarn : ColorIdle;
            SetStatus($"{SourceLabel(answer.source)} · {answer.latencyMs} ms");

            ShowAnswer(answer.text, degraded ? ColorWarn : ColorNormal, !typewriterEnabled);

            if (questionInput != null)
            {
                questionInput.text = string.Empty;
                questionInput.ActivateInputField();
            }
        }

        void OnServerState(bool online)
        {
            if (_waiting) return;
            if (statusText != null) statusText.color = online ? ColorIdle : ColorWarn;
            SetStatus(online ? string.Empty : offlineText);
        }

        void ShowAnswer(string text, Color color, bool instant)
        {
            string body = text ?? string.Empty;
            if (answerText != null) answerText.color = color;

            if (instant || string.IsNullOrEmpty(body))
            {
                if (answerText != null) answerText.text = body;
                _needScroll = true;
                return;
            }

            StopTyping();
            _typing = StartCoroutine(TypeRoutine(body));
        }

        IEnumerator TypeRoutine(string body)
        {
            _skip = false;
            var sb = new StringBuilder(body.Length);
            if (answerText != null) answerText.text = string.Empty;

            float acc = 0f;
            int i = 0;
            while (i < body.Length)
            {
                if (_skip) break;

                acc += Time.unscaledDeltaTime * Mathf.Max(1f, charsPerSecond);
                int step = Mathf.FloorToInt(acc);
                if (step > 0)
                {
                    acc -= step;
                    int n = Mathf.Min(step, body.Length - i);
                    sb.Append(body, i, n);
                    i += n;
                    if (answerText != null) answerText.text = sb.ToString();
                    _needScroll = true;

                    char last = body[i - 1];
                    if (last == '。' || last == '！' || last == '？' || last == '；' || last == '\n')
                    {
                        yield return new WaitForSecondsRealtime(0.16f);
                    }
                }
                yield return null;
            }

            if (answerText != null) answerText.text = body;
            _needScroll = true;
            _typing = null;
        }

        void StopTyping()
        {
            if (_typing != null)
            {
                StopCoroutine(_typing);
                _typing = null;
            }
        }

        void Update()
        {
            if (_waiting)
            {
                _dotTimer += Time.unscaledDeltaTime;
                if (_dotTimer >= 0.35f)
                {
                    _dotTimer = 0f;
                    _dots = (_dots + 1) % 4;
                    SetStatus(thinkingText + new string('.', _dots));
                }
            }

            if (_typing != null && !_skip)
            {
                bool typingInInput = questionInput != null && questionInput.isFocused;
                if (!typingInInput && (Input.GetKeyDown(KeyCode.Space) ||
                                       Input.GetKeyDown(KeyCode.Return) ||
                                       Input.GetKeyDown(KeyCode.KeypadEnter)))
                {
                    _skip = true;
                }
            }

            if (_needScroll)
            {
                _needScroll = false;
                Canvas.ForceUpdateCanvases();
                if (answerScroll != null) answerScroll.verticalNormalizedPosition = 0f;
            }
        }

        void SetInteractable(bool value)
        {
            if (askButton != null) askButton.interactable = value;
            if (questionInput != null) questionInput.interactable = value;
        }

        static string SourceLabel(Net.AiSource source)
        {
            switch (source)
            {
                case Net.AiSource.Ai: return "本地模型";
                case Net.AiSource.Cache: return "缓存命中";
                case Net.AiSource.Fallback: return "兜底话术";
                case Net.AiSource.Mock: return "Mock";
                case Net.AiSource.Local: return "离线兜底";
                default: return "未知来源";
            }
        }

        void SetStatus(string text)
        {
            if (statusText != null) statusText.text = text;
        }
    }
}
