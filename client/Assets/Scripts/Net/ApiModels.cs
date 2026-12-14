using System;

namespace BuildItVR.Net
{
    // ─────────────────────────────────────────────────────────────
    // 与后端契约一一对应（PRD §15.1）。字段名必须和后端 Pydantic 模型
    // 完全一致，大小写也不能变，否则 JsonUtility 静默解析成 null。
    // 用 JsonUtility 解析 → 只能用 public 字段，不能是属性。
    // ─────────────────────────────────────────────────────────────

    public static class ApiPaths
    {
        public const string Ask = "/api/v1/assistant/ask";
        public const string Explain = "/api/v1/assistant/explain";
        public const string Finish = "/api/v1/session/finish";
        public const string Health = "/api/v1/health";
    }

    [Serializable]
    public class AskContext
    {
        public string[] installedParts = new string[0];
        public string lastError;
    }

    [Serializable]
    public class AskRequest
    {
        public string sessionId;
        public int stepIndex;
        public string question;
        public AskContext context;
    }

    [Serializable]
    public class AskResponse
    {
        public string answer;
        public string source;
        public bool fallback;
        public int latencyMs;
        public string model;
    }

    [Serializable]
    public class ExplainRequest
    {
        public string sessionId;
        public int stepIndex;
        public string errorType;
        public string partId;
    }

    [Serializable]
    public class ExplainResponse
    {
        public string explanation;
        public string cause;
        public string source;
        public bool fallback;
        public int latencyMs;
    }

    [Serializable]
    public class SessionError
    {
        public int stepIndex;
        public string errorType;
    }

    [Serializable]
    public class FinishRequest
    {
        public string sessionId;
        public int score;
        public int durationSec;
        public SessionError[] errors = new SessionError[0];
    }

    [Serializable]
    public class FinishResponse
    {
        public string comment;
        public string[] tips = new string[0];
        public string source;
        public bool fallback;
    }

    [Serializable]
    public class HealthResponse
    {
        public string status;
        public string model;
        public bool ollamaReachable;
        public bool warmedUp;
        public int avgLatencyMs;
        public int queueDepth;
    }

    /// <summary>客户端统一结果结构。UI 层只认这个，不关心底层是 AI、缓存还是兜底。</summary>
    [Serializable]
    public class AIResult
    {
        public bool ok;
        public string text;
        /// <summary>ai / cache / fallback</summary>
        public string source;
        public int latencyMs;
        public string error;

        public static AIResult Success(string text, string source, int latencyMs)
        {
            return new AIResult { ok = true, text = text, source = source, latencyMs = latencyMs };
        }

        public static AIResult Fallback(string text, string error = null)
        {
            return new AIResult { ok = false, text = text, source = "fallback", error = error };
        }
    }
}
