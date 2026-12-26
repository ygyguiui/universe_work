using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Starforge
{
    public class AskOutcome
    {
        public string text;
        public string source;
        public bool fallback;
        public int latencyMs;
        public string model;
        public string error;
        public bool fromNetwork;
    }

    public class ExplainOutcome
    {
        public string text;
        public string source;
        public bool fallback;
        public string error;
        public bool fromNetwork;
    }

    public class FinishOutcome
    {
        public string comment;
        public string[] tips;
        public string source;
        public bool fallback;
        public string error;
        public bool fromNetwork;
    }

    /// <summary>
    /// PRD FR-30..38 glue between gameplay and the backend assistant. It owns the session id, the last error line,
    /// the health probe and every request DTO; every call degrades to a local copy when the backend is unreachable so
    /// gameplay never blocks on the network.
    /// </summary>
    public class AssistantService : MonoBehaviour
    {
        public const float HealthIntervalSeconds = 20f;

        private CyberForgeApp app;
        private GameUI ui;
        private AIChatClient client;
        private AssistantVoice voice;
        private string sessionId;
        private string lastError;
        private int generation;
        private bool online;
        private bool healthKnown;
        private HealthResponse lastHealth;
        private Coroutine healthRoutine;
        // Single-flight ask queue: rapid chip taps never fire concurrent requests at the backend.
        private readonly Queue<string> askQueue = new Queue<string>();
        private bool askInFlight;
        private string activeQuestion;

        public string SessionId { get { return sessionId; } }
        public bool Online { get { return online; } }
        public bool HealthKnown { get { return healthKnown; } }
        public HealthResponse LastHealth { get { return lastHealth; } }
        public string LastError { get { return lastError; } }
        public AssistantVoice Voice { get { return voice; } }

        public static AssistantService Create(Transform parent, CyberForgeApp application, GameUI gameUI)
        {
            var go = new GameObject("AI Assistant // Service");
            go.transform.SetParent(parent, false);
            var service = go.AddComponent<AssistantService>();
            service.Initialize(application, gameUI);
            return service;
        }

        public void Initialize(CyberForgeApp application, GameUI gameUI)
        {
            app = application;
            ui = gameUI;
            client = GetComponent<AIChatClient>();
            if (client == null) client = AIChatClient.Create(transform);
            voice = GetComponent<AssistantVoice>();
            if (voice == null) voice = gameObject.AddComponent<AssistantVoice>();
            voice.Initialize(application, gameUI);
            BeginSession();
            if (healthRoutine != null) StopCoroutine(healthRoutine);
            healthRoutine = StartCoroutine(HealthLoop());
        }

        /// <summary>Starts a brand-new build session (called on Awake and every F2 restart).</summary>
        public void BeginSession()
        {
            generation++;
            sessionId = ServerConfig.NewSessionId();
            lastError = null;
            askQueue.Clear();
            askInFlight = false;
            activeQuestion = null;
            if (voice != null) voice.CancelAll();
            if (ui != null)
            {
                ui.SetChatPending(false, null);
                ui.HideVoiceBubble();
            }
        }

        private bool IsCurrent(int gen)
        {
            return this != null && gen == generation && ui != null;
        }

        private void SetOnline(bool value)
        {
            online = value;
            healthKnown = true;
            if (ui != null) ui.SetAssistantStatus(value, value ? lastHealth : null, true);
        }

        // ── Health / FR-38 ────────────────────────────────────────────────────

        private IEnumerator HealthLoop()
        {
            while (true)
            {
                yield return ProbeHealth();
                yield return new WaitForSecondsRealtime(HealthIntervalSeconds);
            }
        }

        private IEnumerator ProbeHealth()
        {
            if (client == null) yield break;
            bool done = false;
            AIChatClient.ApiResult<HealthResponse> result = null;
            client.Health(r => { result = r; done = true; });
            float guard = Time.realtimeSinceStartup + ServerConfig.HealthTimeoutSeconds + 2f;
            while (!done && Time.realtimeSinceStartup < guard) yield return null;
            if (this == null || ui == null) yield break;
            if (result != null && result.success && result.data != null)
            {
                lastHealth = result.data;
                // Any parsed /health response means the backend is reachable; the HUD chip distinguishes ok / degraded / mock.
                SetOnline(true);
            }
            else
            {
                lastHealth = null;
                SetOnline(false);
            }
        }

        /// <summary>Lets the UI ask for an immediate re-probe (e.g. the player just saw a failure).</summary>
        public void RecheckHealth()
        {
            if (!isActiveAndEnabled) return;
            StartCoroutine(ProbeHealth());
        }

        // ── Ask / FR-33 ───────────────────────────────────────────────────────

        public void Ask(string rawQuestion)
        {
            string question = (rawQuestion ?? string.Empty).Trim();
            if (question.Length == 0) return;
            if (question.Length > 400) question = question.Substring(0, 400);
            // Rapid double-tap on a quick-question chip only queues the question once.
            if (askInFlight && question == activeQuestion) return;
            if (askQueue.Contains(question)) return;
            if (voice != null) voice.StopSpeaking();
            askQueue.Enqueue(question);
            if (!askInFlight) PumpAskQueue();
        }

        private void PumpAskQueue()
        {
            if (askInFlight) return;
            if (askQueue.Count == 0)
            {
                if (ui != null) ui.SetChatPending(false, null);
                return;
            }
            if (!IsCurrent(generation))
            {
                askQueue.Clear();
                if (ui != null) ui.SetChatPending(false, null);
                return;
            }
            string question = askQueue.Dequeue();
            activeQuestion = question;
            askInFlight = true;
            int gen = generation;
            string errorSnapshot = lastError;
            int step = ApiStepMap.CurrentBackendStep;

            if (ui != null)
            {
                ui.AppendChatMessage(ChatRole.User, question, null);
                ui.SetChatPending(true, "AI 助教思考中…");
            }

            var request = new AskRequest
            {
                sessionId = sessionId,
                stepIndex = step,
                question = question,
                context = new AskContext
                {
                    installedParts = ApiStepMap.InstalledPartIds(),
                    lastError = errorSnapshot
                }
            };

            if (client == null)
            {
                DeliverAsk(gen, new ApiResultFor<AskResponse> { error = "client missing" }, errorSnapshot, step);
                return;
            }
            client.Ask(request, r => DeliverAsk(gen, Wrap(r), errorSnapshot, step));
        }

        private void DeliverAsk(int gen, ApiResultFor<AskResponse> r, string errorSnapshot, int step)
        {
            if (!IsCurrent(gen)) return;
            if (r.success && r.data != null && !string.IsNullOrEmpty(r.data.answer))
            {
                AskResponse data = r.data;
                if (data.fallback || data.source == "fallback") RecheckHealth();
                ui.AppendChatMessage(ChatRole.Assistant, data.answer, DescribeSource(data.source, data.fallback, data.latencyMs, data.model));
                if (voice != null) voice.Speak(data.answer);
            }
            else
            {
                // PRD FR-38: server unreachable → local copy, never a dead end.
                SetOnline(false);
                string local = LocalAskCopy(errorSnapshot, step);
                ui.AppendChatMessage(ChatRole.Local,
                    local,
                    "本地回退 · 后端未连接（" + (r.error ?? "未知错误") + "）");
                if (voice != null) voice.Speak(local);
            }
            askInFlight = false;
            activeQuestion = null;
            PumpAskQueue();
        }

        /// <summary>PRD §4.3 ③: the H key already revealed the local principle; this adds an asynchronous ≤60-char AI explanation as an insight card.</summary>
        public void ExplainPrinciple()
        {
            if (BuildFlow.Complete || BuildFlow.Current == null) return;
            int displayStep = BuildFlow.CurrentIndex + 1;
            int gen = generation;
            int step = ApiStepMap.CurrentBackendStep;
            string question = "为什么这一步要这么做？（" + BuildFlow.Current.title + "）请用一两句话讲清原理。";
            if (question.Length > 400) question = "为什么这一步要这么做？请用一两句话讲清原理。";
            var request = new AskRequest
            {
                sessionId = sessionId,
                stepIndex = step,
                question = question,
                context = new AskContext
                {
                    installedParts = ApiStepMap.InstalledPartIds(),
                    lastError = lastError
                }
            };
            if (client == null) return;
            client.Ask(request, r => DeliverPrinciple(gen, Wrap(r), displayStep, step));
        }

        private void DeliverPrinciple(int gen, ApiResultFor<AskResponse> r, int displayStep, int backendStep)
        {
            if (!IsCurrent(gen)) return;
            if (r.success && r.data != null && !string.IsNullOrEmpty(r.data.answer))
            {
                AskResponse data = r.data;
                if (data.fallback || data.source == "fallback") RecheckHealth();
                ui.AppendChatMessage(ChatRole.Insight, data.answer, "AI 原理补充 · 第 " + displayStep + "/8 步 · " + DescribeSource(data.source, data.fallback, data.latencyMs, data.model));
                if (voice != null) voice.Speak(data.answer);
            }
            else if (!r.success && r.httpCode == 0)
            {
                // Only a network failure flips the status chip; the local principle is already on the step card.
                SetOnline(false);
            }
        }

        /// <summary>Local copy in the same spirit as BuildFlow step hints: principle + concrete action.</summary>
        public string LocalAskCopy(string errorSnapshot, int backendStep)
        {
            string text;
            if (BuildFlow.Complete)
            {
                text = "整机已经装好并开机了。想再练一遍按 F2；想回顾某一步，可以看左侧步骤卡的「H 原理」。";
            }
            else
            {
                BuildStepDef step = BuildFlow.Current;
                text = "（离线提示）当前第 " + (BuildFlow.CurrentIndex + 1) + " 步「" + step.title + "」。\n"
                    + step.why + "\n操作：" + step.action;
            }
            if (!string.IsNullOrEmpty(errorSnapshot)) text += "\n刚才的失误：" + errorSnapshot;
            return text;
        }

        // ── Explain / FR-36 ───────────────────────────────────────────────────

        /// <summary>Enhances a freshly recorded rule violation; repeat mistakes are already filtered by BuildFlow.</summary>
        public void ExplainError(BuildErrorKind kind, PartCategory category, string message)
        {
            lastError = message;
            int gen = generation;
            int step = ApiStepMap.BackendStepForError(kind, category);
            string errorType = ApiStepMap.ErrorType(kind);
            string partId = ApiStepMap.PartIdForError(kind, category, message);

            var request = new ExplainRequest
            {
                sessionId = sessionId,
                stepIndex = step,
                errorType = errorType,
                partId = partId
            };

            if (client == null)
            {
                DeliverExplain(gen, new ApiResultFor<ExplainResponse> { error = "client missing" }, kind, category, step);
                return;
            }
            client.Explain(request, r => DeliverExplain(gen, Wrap(r), kind, category, step));
        }

        private void DeliverExplain(int gen, ApiResultFor<ExplainResponse> r, BuildErrorKind kind, PartCategory category, int step)
        {
            if (!IsCurrent(gen)) return;
            if (r.success && r.data != null && !string.IsNullOrEmpty(r.data.explanation))
            {
                ExplainResponse data = r.data;
                if (data.fallback || data.source == "fallback") RecheckHealth();
                string text = data.explanation.Trim();
                if (!string.IsNullOrEmpty(data.cause)) text += "\n原因：" + data.cause.Trim();
                ui.AppendChatMessage(ChatRole.Insight, text, "AI 错因解析 · 第 " + step + "/8 步 · " + DescribeSource(data.source, data.fallback, data.latencyMs, null));
                if (voice != null) voice.Speak(text);
                return;
            }
            SetOnline(false);
            string local = "（本地诊断）" + ApiStepMap.LocalErrorCause(kind, category);
            ui.AppendChatMessage(ChatRole.Insight, local, "本地回退 · 第 " + step + "/8 步");
        }

        // ── Finish / FR-37 ────────────────────────────────────────────────────

        /// <summary>Asks for the settlement comment; the sheet shows the local comment immediately and swaps when this lands.</summary>
        public void Finish(int score, float elapsedSeconds)
        {
            int gen = generation;
            var errors = new System.Collections.Generic.List<FinishError>();
            var log = BuildFlow.ErrorLog;
            for (int i = 0; i < log.Count; i++)
            {
                BuildErrorEntry e = log[i];
                errors.Add(new FinishError
                {
                    stepIndex = ApiStepMap.BackendStepForError(e.kind, e.category),
                    errorType = ApiStepMap.ErrorType(e.kind)
                });
            }
            var request = new FinishRequest
            {
                sessionId = sessionId,
                score = Mathf.Clamp(score, 0, 100),
                durationSec = Mathf.Max(0, Mathf.RoundToInt(elapsedSeconds)),
                errors = errors.ToArray()
            };

            if (client == null)
            {
                DeliverFinish(gen, new ApiResultFor<FinishResponse> { error = "client missing" });
                return;
            }
            client.Finish(request, r => DeliverFinish(gen, Wrap(r)));
        }

        private void DeliverFinish(int gen, ApiResultFor<FinishResponse> r)
        {
            if (!IsCurrent(gen)) return;
            if (r.success && r.data != null && !string.IsNullOrEmpty(r.data.comment))
            {
                FinishResponse data = r.data;
                if (data.fallback || data.source == "fallback") RecheckHealth();
                ui.UpdateResultComment(data.comment, data.tips, DescribeSource(data.source, data.fallback, data.latencyMs, null));
                return;
            }
            SetOnline(false);
            ui.UpdateResultComment(null, null, "离线评语 · 本地回退");
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        public static string DescribeSource(string source, bool fallback, int latencyMs, string model)
        {
            string label;
            if (fallback || source == "fallback") label = "离线备用文案";
            else if (source == "cache") label = "缓存命中";
            else if (source == "mock") label = "Mock 后端";
            else label = "AI 生成";
            if (!string.IsNullOrEmpty(model) && (source == "ai" || source == "cache")) label += " · " + model;
            if (latencyMs > 0) label += " · " + latencyMs + " ms";
            return label;
        }

        /// <summary>Uniform wrapper so null responses from a destroyed client are handled once.</summary>
        private class ApiResultFor<T>
        {
            public bool success;
            public T data;
            public string error;
            public long httpCode;
            public float elapsedMs;
        }

        private static ApiResultFor<T> Wrap<T>(AIChatClient.ApiResult<T> r)
        {
            if (r == null) return new ApiResultFor<T> { success = false, error = "no response" };
            return new ApiResultFor<T> { success = r.success, data = r.data, error = r.error, httpCode = r.httpCode, elapsedMs = r.elapsedMs };
        }
    }
}
