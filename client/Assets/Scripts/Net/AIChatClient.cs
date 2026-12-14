using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace BuildItVR.Net
{
    /// <summary>
    /// 后端通信层。全局唯一，UI 层只调这里，不直接碰 UnityWebRequest。
    ///
    /// 三条硬性约束（PRD §8.2）：
    ///  1. 同一时刻最多 1 个在途 LLM 请求 —— 后来的直接降级，避免并发打爆显存
    ///  2. 超时不重试，仅网络类错误重试 1 次 —— 重试只会让玩家多等一个超时
    ///  3. 任何异常都收敛成 AIResult，绝不向 UI 抛异常或弹窗
    /// </summary>
    public class AIChatClient : MonoBehaviour
    {
        public static AIChatClient Instance { get; private set; }

        [Header("配置")]
        [SerializeField] private ServerConfig config;

        [Header("降级话术（后端不可达时使用）")]
        [SerializeField, TextArea(1, 2)] private string[] fallbackAnswers =
        {
            "我这边连不上，先按屏幕上的提示做，装完我们再一起看。",
            "现在没法细说，你先看左上角的提示，那是最关键的一步。"
        };

        [SerializeField, TextArea(1, 2)] private string fallbackExplain = "这步没做对，看看屏幕上的提示再来一次。";
        [SerializeField, TextArea(1, 2)] private string fallbackComment = "装完了。把每一步都过一遍，比快更重要。";

        private string sessionId;
        private bool busy;
        private int fallbackCursor;

        public bool IsBusy => busy;
        public ServerConfig Config => config;

        /// <summary>每次问答结束都会触发（无论成功还是降级），可用作 HUD 角标更新</summary>
        public event Action<AIResult> AskCompleted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (config == null)
            {
                config = ScriptableObject.CreateInstance<ServerConfig>();
                Debug.LogWarning("[AIChatClient] 未指定 ServerConfig，已创建默认实例（仅内存生效）");
            }

            if (string.IsNullOrEmpty(sessionId))
                sessionId = "s_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ───────────────────────── 对外接口 ─────────────────────────

        /// <summary>问答。stepIndex / installedParts 决定 AI 回答的针对性，别传空。</summary>
        public void Ask(string question, int stepIndex, string[] installedParts, string lastError, Action<AIResult> onDone)
        {
            if (string.IsNullOrWhiteSpace(question))
            {
                onDone?.Invoke(AIResult.Fallback(PickFallback(), "empty"));
                return;
            }

            if (busy)
            {
                Debug.Log("[AIChatClient] 上一个请求还在途，本次直接降级");
                onDone?.Invoke(AIResult.Fallback(PickFallback(), "busy"));
                return;
            }

            var request = new AskRequest
            {
                sessionId = sessionId,
                stepIndex = stepIndex,
                question = question.Trim(),
                context = new AskContext
                {
                    installedParts = installedParts ?? new string[0],
                    lastError = lastError
                }
            };

            StartCoroutine(SendRoutine(
                ApiPaths.Ask,
                JsonUtility.ToJson(request),
                config.AskTimeout,
                ParseAsk,
                result =>
                {
                    AskCompleted?.Invoke(result);
                    onDone?.Invoke(result);
                }));
        }

        /// <summary>错误解释增强。调用方应先把本地文案显示出来，这个方法只负责"补一句更好的"。</summary>
        public void Explain(int stepIndex, string errorType, string partId, Action<AIResult> onDone)
        {
            if (busy)
            {
                onDone?.Invoke(AIResult.Fallback(fallbackExplain, "busy"));
                return;
            }

            var request = new ExplainRequest
            {
                sessionId = sessionId,
                stepIndex = stepIndex,
                errorType = errorType,
                partId = partId
            };

            StartCoroutine(SendRoutine(
                ApiPaths.Explain,
                JsonUtility.ToJson(request),
                config.ExplainTimeout,
                ParseExplain,
                onDone));
        }

        /// <summary>结算评语。页面要有加载态，8 秒超时后走兜底。</summary>
        public void Finish(int score, int durationSec, SessionError[] errors, Action<AIResult> onDone)
        {
            if (busy)
            {
                onDone?.Invoke(AIResult.Fallback(fallbackComment, "busy"));
                return;
            }

            var request = new FinishRequest
            {
                sessionId = sessionId,
                score = score,
                durationSec = durationSec,
                errors = errors ?? new SessionError[0]
            };

            StartCoroutine(SendRoutine(
                ApiPaths.Finish,
                JsonUtility.ToJson(request),
                config.FinishTimeout,
                ParseFinish,
                onDone));
        }

        /// <summary>健康检查。设置页 / 启动时用，判断要不要显示"离线模式"。</summary>
        public void CheckHealth(Action<bool> onDone)
        {
            StartCoroutine(HealthRoutine(onDone));
        }

        // ───────────────────────── 发送 ─────────────────────────

        private IEnumerator SendRoutine(string path, string json, float timeout,
                                        Func<string, AIResult> parse, Action<AIResult> onDone)
        {
            busy = true;
            AIResult final = null;

            if (config.UseMock)
            {
                yield return new WaitForSeconds(0.35f);
                final = MockResult(json);
                busy = false;
                onDone?.Invoke(final);
                yield break;
            }

            string url = config.BaseUrl + path;

            for (int attempt = 0; attempt <= config.MaxRetries; attempt++)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();

                using (UnityWebRequest request = BuildPost(url, json, timeout))
                {
                    yield return request.SendWebRequest();
                    sw.Stop();

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        AIResult parsed = null;
                        try
                        {
                            parsed = parse(request.downloadHandler.text);
                        }
                        catch (Exception e)
                        {
                            Debug.LogError($"[AIChatClient] 解析失败 {path}: {e.Message}\n{request.downloadHandler.text}");
                        }

                        if (parsed != null)
                        {
                            parsed.latencyMs = (int)sw.ElapsedMilliseconds;
                            final = parsed;
                            break;
                        }

                        final = AIResult.Fallback(PickFallback(), "parse_error");
                        break;
                    }

                    final = AIResult.Fallback(PickFallback(), request.error);

                    // 超时不重试：再等一个超时只会更糟
                    if (IsTimeout(request.error))
                    {
                        Debug.LogWarning($"[AIChatClient] {path} 超时 {timeout}s，降级");
                        break;
                    }

                    Debug.LogWarning($"[AIChatClient] {path} 失败(第 {attempt + 1} 次): {request.error}");
                }
            }

            busy = false;
            if (final == null) final = AIResult.Fallback(PickFallback(), "unknown");

            if (!final.ok && config != null)
                Debug.Log($"[AIChatClient] 降级生效，后端地址：{config.BaseUrl}");

            onDone?.Invoke(final);
        }

        private IEnumerator HealthRoutine(Action<bool> onDone)
        {
            if (config.UseMock)
            {
                yield return null;
                onDone?.Invoke(true);
                yield break;
            }

            using (UnityWebRequest request = UnityWebRequest.Get(config.BaseUrl + ApiPaths.Health))
            {
                request.timeout = 2;
                yield return request.SendWebRequest();

                bool ok = false;
                if (request.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var health = JsonUtility.FromJson<HealthResponse>(request.downloadHandler.text);
                        ok = health != null && health.status == "ok";
                        if (health != null)
                            Debug.Log($"[AIChatClient] 后端在线，模型 {health.model}，预热 {(health.warmedUp ? "已完成" : "未完成")}");
                    }
                    catch
                    {
                        ok = false;
                    }
                }

                onDone?.Invoke(ok);
            }
        }

        private static UnityWebRequest BuildPost(string url, string json, float timeout)
        {
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = Mathf.Max(1, Mathf.RoundToInt(timeout))
            };
            request.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            request.SetRequestHeader("Accept", "application/json");
            return request;
        }

        private static bool IsTimeout(string error)
        {
            if (string.IsNullOrEmpty(error)) return false;
            string lower = error.ToLowerInvariant();
            return lower.Contains("timeout") || lower.Contains("timed out");
        }

        // ───────────────────────── 解析 ─────────────────────────

        private static AIResult ParseAsk(string json)
        {
            var response = JsonUtility.FromJson<AskResponse>(json);
            if (response == null || string.IsNullOrEmpty(response.answer)) return null;
            return AIResult.Success(response.answer, string.IsNullOrEmpty(response.source) ? "ai" : response.source, 0);
        }

        private static AIResult ParseExplain(string json)
        {
            var response = JsonUtility.FromJson<ExplainResponse>(json);
            if (response == null || string.IsNullOrEmpty(response.explanation)) return null;
            return AIResult.Success(response.explanation, string.IsNullOrEmpty(response.source) ? "ai" : response.source, 0);
        }

        private AIResult ParseFinish(string json)
        {
            var response = JsonUtility.FromJson<FinishResponse>(json);
            if (response == null || string.IsNullOrEmpty(response.comment))
                return AIResult.Fallback(fallbackComment, "empty_comment");
            return AIResult.Success(response.comment, string.IsNullOrEmpty(response.source) ? "ai" : response.source, 0);
        }

        // ───────────────────────── 兜底 ─────────────────────────

        private string PickFallback()
        {
            if (fallbackAnswers == null || fallbackAnswers.Length == 0)
                return "我这边连不上，先按屏幕提示做。";

            string picked = fallbackAnswers[fallbackCursor % fallbackAnswers.Length];
            fallbackCursor++;
            return picked;
        }

        /// <summary>Mock 模式：C 的 Mock Server 就绪前，A 用它先把 UI 流程跑通</summary>
        private AIResult MockResult(string json)
        {
            var request = JsonUtility.FromJson<AskRequest>(json);
            string question = request != null ? request.question : "";

            if (!string.IsNullOrEmpty(question) && question.Contains("内存"))
                return AIResult.Success("一般插第 2 和第 4 个槽，中间隔一个，两根隔开插才能跑双通道。", "ai", 350);

            if (!string.IsNullOrEmpty(question) && question.Contains("为什么"))
                return AIResult.Success("这一步是在把电和信号接通，没插到底会接触不良，开机就点不亮。", "ai", 350);

            return AIResult.Success($"【Mock】收到问题：{question}。这是假数据，真实回答来自本地模型。", "ai", 350);
        }
    }
}
