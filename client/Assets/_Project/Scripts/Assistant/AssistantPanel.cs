// AssistantPanel.cs
// VR 面板上的问答控制器：接输入、调 AIChatClient、把结果和来源写回 UI。
// 只依赖 uGUI，不强制 TextMeshPro，方便直接丢进现有工程。

using System.Collections;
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

        [Header("会话")]
        [SerializeField] private string sessionId = "s_001";
        [SerializeField] private int currentStep = 1;

        [Header("文案")]
        [SerializeField] private string thinkingText = "正在思考…";
        [SerializeField] private string emptyText = "问一句装机相关的问题，比如“内存插哪两个槽”。";

        private bool _waiting;

        private void OnEnable()
        {
            if (askButton != null)
            {
                askButton.onClick.AddListener(OnAskClicked);
            }
            if (questionInput != null)
            {
                questionInput.onEndEdit.AddListener(OnInputEndEdit);
            }
            if (client != null)
            {
                client.AnswerReceived += OnAnswer;
            }
            SetStatus(string.Empty);
        }

        private void OnDisable()
        {
            if (askButton != null)
            {
                askButton.onClick.RemoveListener(OnAskClicked);
            }
            if (questionInput != null)
            {
                questionInput.onEndEdit.RemoveListener(OnInputEndEdit);
            }
            if (client != null)
            {
                client.AnswerReceived -= OnAnswer;
            }
        }

        /// <summary>步骤切换时由流程管理器调用，顺便清空过期答案。</summary>
        public void SetStep(int stepIndex)
        {
            currentStep = Mathf.Clamp(stepIndex, 1, 8);
            if (answerText != null)
            {
                answerText.text = string.Empty;
            }
            SetStatus($"第 {currentStep} 步");
        }

        public void SetSession(string id)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                sessionId = id.Trim();
            }
        }

        private void OnInputEndEdit(string value)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                OnAskClicked();
            }
        }

        public void OnAskClicked()
        {
            if (_waiting)
            {
                return;
            }

            string question = questionInput != null ? questionInput.text : string.Empty;
            if (string.IsNullOrWhiteSpace(question))
            {
                SetStatus(emptyText);
                return;
            }

            if (client == null)
            {
                if (answerText != null)
                {
                    answerText.text = "客户端未连接，先检查 AIChatClient 是否挂上。";
                }
                return;
            }

            _waiting = true;
            if (askButton != null)
            {
                askButton.interactable = false;
            }
            SetStatus(thinkingText);

            client.Ask(
                sessionId,
                currentStep,
                question,
                lastError: null,
                installedParts: null,
                onDone: _ => { });
        }

        private void OnAnswer(Net.AiAnswer answer)
        {
            _waiting = false;
            if (askButton != null)
            {
                askButton.interactable = true;
            }

            if (answerText != null)
            {
                answerText.text = answer.text;
            }

            SetStatus($"{SourceLabel(answer.source)} · {answer.latencyMs} ms");

            if (questionInput != null)
            {
                questionInput.text = string.Empty;
                questionInput.ActivateInputField();
            }
        }

        private static string SourceLabel(Net.AiSource source)
        {
            switch (source)
            {
                case Net.AiSource.Ai: return "本地模型";
                case Net.AiSource.Cache: return "缓存";
                case Net.AiSource.Fallback: return "兜底";
                case Net.AiSource.Mock: return "Mock";
                default: return "离线";
            }
        }

        private void SetStatus(string text)
        {
            if (statusText == null)
            {
                return;
            }

            statusText.text = text;
        }
    }
}
