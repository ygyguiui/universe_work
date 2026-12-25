// AIChatClient.cs
// 负责一件事：把 Unity 侧的问题发到本地 FastAPI，并在超时/断网时优雅降级。
// 设计约束（与 PRD 一致）：
//   1. 同时只允许一个请求在飞，避免用户连点把 Ollama 打崩；
//   2. 相同问题 1.5 秒内重复触发直接忽略；
//   3. 网络错误最多重试一次，仍失败则返回本地兜底话术，UI 永远有话说。

using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace BuildItVR.Net
{
    public enum AiSource
    {
        Ai,
        Cache,
        Fallback,
        Mock,
        Local
    }

    public class AiAnswer
    {
        public string text;
        public AiSource source;
        public int latencyMs;

        public AiAnswer(string text, AiSource source, int latencyMs = 0)
        {
            this.text = text;
            this.source = source;
            this.latencyMs = latencyMs;
        }
    }

    public class AIChatClient : MonoBehaviour
    {
        [SerializeField] private ServerConfig config;

        [Header("相同问题的去重窗口（秒）")]
        [SerializeField] private float dedupeWindowSec = 1.5f;

        public bool IsBusy { get; private set; }
        public bool ServerOnline { get; private set; }

        /// <summary>任何一次提问最终都会回调，source 标明是 AI、缓存还是本地兜底。</summary>
        public event Action<AiAnswer> AnswerReceived;

        /// <summary>后端上下线时触发一次，UI 可据此显示「在线 / 离线兜底」。</summary>
        public event Action<bool> ServerOnlineChanged;

        private string _lastKey;
        private float _lastKeyTime = -99f;
        private Coroutine _healthLoop;

        // 离线兜底话术：唯一数据源是 server/app/knowledge/steps.json，
        // 由 server/tools/export_fallback.py 导出到这里，客户端不再手抄一份
        // （以前手抄版和后端实测 0/8 一致，直接违反 TC-34）。
        [Serializable]
        private class FallbackLine
        {
            public int stepIndex;
            public string text;
        }

        [Serializable]
        private class FallbackTable
        {
            public string version;
            public string generatedFrom;
            public string sourceSha256;
            public FallbackLine[] lines;
        }

        private const string FallbackResourcePath = "Fallback/fallback_zh";
        private static Dictionary<int, string> _localLines;

        private static Dictionary<int, string> LocalLines
        {
            get
            {
                if (_localLines != null) return _localLines;

                _localLines = new Dictionary<int, string>();
                var asset = Resources.Load<TextAsset>(FallbackResourcePath);
                if (asset == null)
                {
                    Debug.LogWarning("[AIChatClient] 缺少 Resources/" + FallbackResourcePath + ".json，" +
                                     "在 server 目录执行 python tools/export_fallback.py 重新导出。");
                    return _localLines;
                }

                var table = SafeParse<FallbackTable>(asset.text);
                if (table == null || table.lines == null) return _localLines;

                foreach (var line in table.lines)
                {
                    if (line != null && !string.IsNullOrEmpty(line.text))
                    {
                        _localLines[line.stepIndex] = line.text;
                    }
                }
                return _localLines;
            }
        }

        private void Awake()
        {
            if (config == null)
            {
                // 调试场景里不想创建 .asset 也没关系：用默认配置兜底，
                // 默认指向本机 127.0.0.1:8000，正是 run.bat 起的那个服务。
                config = ScriptableObject.CreateInstance<ServerConfig>();
                Debug.LogWarning("[AIChatClient] 未挂 ServerConfig，使用默认配置 127.0.0.1:8000。");
            }
        }

        private void Start()
        {
            if (config != null)
            {
                _healthLoop = StartCoroutine(HealthLoop());
            }
        }

        private void OnDestroy()
        {
            if (_healthLoop != null)
            {
                StopCoroutine(_healthLoop);
            }
        }

        public void Ask(
            string sessionId,
            int stepIndex,
            string question,
            string lastError = null,
            IList<string> installedParts = null,
            Action<AiAnswer> onDone = null)
        {
            if (string.IsNullOrWhiteSpace(question))
            {
                return;
            }

            string key = stepIndex + "|" + question.Trim();
            if (key == _lastKey && Time.unscaledTime - _lastKeyTime < dedupeWindowSec)
            {
                return; // 明显是重复点击或语音识别抖了两次
            }

            if (IsBusy)
            {
                return; // 单飞：让 UI 保持“正在思考”，不要排队堆积
            }

            // 只有真正发出的请求才记入去重窗口，否则“忙时被丢掉的点击”
            // 会把这 1.5 秒白白占住，用户接着重试会被误判成重复。
            _lastKey = key;
            _lastKeyTime = Time.unscaledTime;

            StartCoroutine(AskRoutine(sessionId, stepIndex, question, lastError, installedParts, onDone));
        }

        private IEnumerator AskRoutine(
            string sessionId,
            int stepIndex,
            string question,
            string lastError,
            IList<string> installedParts,
            Action<AiAnswer> onDone)
        {
            IsBusy = true;
            AiAnswer result = null;

            if (config == null)
            {
                result = LocalAnswer(stepIndex, "服务未配置");
            }
            else
            {
                var payload = new AskRequest
                {
                    sessionId = sessionId,
                    stepIndex = stepIndex,
                    question = question.Trim(),
                    context = new AskContext
                    {
                        installedParts = installedParts != null
                            ? new List<string>(installedParts)
                            : new List<string>(),
                        lastError = string.IsNullOrEmpty(lastError) ? null : lastError
                    }
                };

                string body = JsonUtility.ToJson(payload);
                for (int attempt = 0; attempt <= config.retryCount; attempt++)
                {
                    using (var request = BuildPost(config.AskUrl, body))
                    {
                        yield return request.SendWebRequest();
                        if (request.result == UnityWebRequest.Result.Success)
                        {
                            result = ParseAnswer(request.downloadHandler.text);
                            break;
                        }

                        if (request.responseCode == 401)
                        {
                            // REQUIRE_AUTH=true 且未登录（或令牌被吊销）时后端返回 401。
                            Debug.LogWarning("[AIChatClient] 后端要求登录（401）：请先在登录面板登录账号。");
                            result = new AiAnswer("需要先登录账号才能提问，请在登录面板登录后再试。", AiSource.Local, 0);
                            break;
                        }

                        bool retryable = request.result == UnityWebRequest.Result.ConnectionError ||
                                         request.responseCode == 0;
                        if (!retryable || attempt == config.retryCount)
                        {
                            Debug.LogWarning($"[AIChatClient] ask 失败：{request.error} (code {request.responseCode})");
                            break;
                        }

                        yield return new WaitForSecondsRealtime(0.3f);
                    }
                }

                if (result == null && config.useLocalFallback)
                {
                    result = LocalAnswer(stepIndex, "网络或服务不可用");
                }
            }

            IsBusy = false;
            if (result != null)
            {
                AnswerReceived?.Invoke(result);
                onDone?.Invoke(result);
            }
        }

        /// <summary>被老师 / 评测脚本调用的错误解释接口。</summary>
        public void Explain(
            string sessionId,
            int stepIndex,
            string errorType,
            string partId,
            Action<ExplainResponse> onDone)
        {
            if (config == null || IsBusy)
            {
                onDone?.Invoke(null);
                return;
            }

            StartCoroutine(ExplainRoutine(sessionId, stepIndex, errorType, partId, onDone));
        }

        private IEnumerator ExplainRoutine(
            string sessionId,
            int stepIndex,
            string errorType,
            string partId,
            Action<ExplainResponse> onDone)
        {
            IsBusy = true;
            var payload = new ExplainRequest
            {
                sessionId = sessionId,
                stepIndex = stepIndex,
                errorType = errorType,
                partId = partId
            };

            ExplainResponse parsed = null;
            using (var request = BuildPost(config.ExplainUrl, JsonUtility.ToJson(payload)))
            {
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    parsed = SafeParse<ExplainResponse>(request.downloadHandler.text);
                }
                else
                {
                    Debug.LogWarning($"[AIChatClient] explain 失败：{request.error}");
                }
            }

            IsBusy = false;
            onDone?.Invoke(parsed);
        }

        private IEnumerator HealthLoop()
        {
            while (true)
            {
                using (var request = UnityWebRequest.Get(config.HealthUrl))
                {
                    request.timeout = 3;
                    yield return request.SendWebRequest();
                    bool ok = request.result == UnityWebRequest.Result.Success;
                    if (ok != ServerOnline)
                    {
                        ServerOnline = ok;
                        Debug.Log($"[AIChatClient] 后端状态：{(ok ? "在线" : "离线，进入兜底模式")}");
                        ServerOnlineChanged?.Invoke(ok);
                    }
                }

                if (config.healthCheckIntervalSec <= 0f)
                {
                    yield break;
                }
                yield return new WaitForSecondsRealtime(config.healthCheckIntervalSec);
            }
        }

        private UnityWebRequest BuildPost(string url, string json)
        {
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            byte[] raw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(raw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            // 登录后自动带令牌：后端据此把问答记录记到该账号名下；
            // 未登录时照旧发匿名请求（REQUIRE_AUTH=false 的默认行为）。
            if (AuthSession.IsLoggedIn)
            {
                request.SetRequestHeader("Authorization", "Bearer " + AuthSession.Token);
            }
            request.timeout = Mathf.CeilToInt(config.timeoutSec);
            return request;
        }

        private static AiAnswer ParseAnswer(string json)
        {
            var response = SafeParse<AskResponse>(json);
            if (response == null || string.IsNullOrEmpty(response.answer))
            {
                return null;
            }

            AiSource source;
            switch (response.source)
            {
                case "cache": source = AiSource.Cache; break;
                case "fallback": source = AiSource.Fallback; break;
                case "mock": source = AiSource.Mock; break;
                default: source = AiSource.Ai; break;
            }
            return new AiAnswer(response.answer, source, response.latencyMs);
        }

        private static T SafeParse<T>(string json) where T : class
        {
            try
            {
                return JsonUtility.FromJson<T>(json);
            }
            catch (Exception exc)
            {
                Debug.LogWarning($"[AIChatClient] JSON 解析失败：{exc.Message}");
                return null;
            }
        }

        private static AiAnswer LocalAnswer(int stepIndex, string reason)
        {
            string text = LocalLines.TryGetValue(stepIndex, out string line)
                ? line
                : "先跟着高亮位置做，装不进去就退出来，看清方向再试。";
            Debug.Log($"[AIChatClient] 使用本地兜底（{reason}）：{text}");
            return new AiAnswer(text, AiSource.Local, 0);
        }
    }
}
