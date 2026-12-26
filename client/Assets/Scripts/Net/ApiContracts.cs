using Newtonsoft.Json;

namespace Starforge
{
    /// <summary>PRD §13.1: frozen endpoint paths. Only add fields, never rename or drop them.</summary>
    public static class ApiRoutes
    {
        public const string Ask = "/api/v1/assistant/ask";
        public const string Explain = "/api/v1/assistant/explain";
        public const string Finish = "/api/v1/session/finish";
        public const string Health = "/api/v1/health";
        public const string Speak = "/api/v1/assistant/speak";
        public const string Transcribe = "/api/v1/assistant/transcribe";
    }

    // ── POST /api/v1/assistant/ask ────────────────────────────────────────────

    [JsonObject(MemberSerialization.OptIn)]
    public class AskContext
    {
        [JsonProperty("installedParts")] public string[] installedParts;
        [JsonProperty("lastError")] public string lastError;
    }

    [JsonObject(MemberSerialization.OptIn)]
    public class AskRequest
    {
        [JsonProperty("sessionId")] public string sessionId;
        [JsonProperty("stepIndex")] public int stepIndex;
        [JsonProperty("question")] public string question;
        [JsonProperty("context")] public AskContext context;
    }

    [JsonObject(MemberSerialization.OptIn)]
    public class AskResponse
    {
        [JsonProperty("answer")] public string answer;
        [JsonProperty("source")] public string source;
        [JsonProperty("fallback")] public bool fallback;
        [JsonProperty("latencyMs")] public int latencyMs;
        [JsonProperty("model")] public string model;
    }

    // ── POST /api/v1/assistant/explain ────────────────────────────────────────

    [JsonObject(MemberSerialization.OptIn)]
    public class ExplainRequest
    {
        [JsonProperty("sessionId")] public string sessionId;
        [JsonProperty("stepIndex")] public int stepIndex;
        [JsonProperty("errorType")] public string errorType;
        [JsonProperty("partId")] public string partId;
    }

    [JsonObject(MemberSerialization.OptIn)]
    public class ExplainResponse
    {
        [JsonProperty("explanation")] public string explanation;
        [JsonProperty("cause")] public string cause;
        [JsonProperty("source")] public string source;
        [JsonProperty("fallback")] public bool fallback;
        [JsonProperty("latencyMs")] public int latencyMs;
    }

    // ── POST /api/v1/session/finish ───────────────────────────────────────────

    [JsonObject(MemberSerialization.OptIn)]
    public class FinishError
    {
        [JsonProperty("stepIndex")] public int stepIndex;
        [JsonProperty("errorType")] public string errorType;
    }

    [JsonObject(MemberSerialization.OptIn)]
    public class FinishRequest
    {
        [JsonProperty("sessionId")] public string sessionId;
        [JsonProperty("score")] public int score;
        [JsonProperty("durationSec")] public int durationSec;
        [JsonProperty("errors")] public FinishError[] errors;
    }

    [JsonObject(MemberSerialization.OptIn)]
    public class FinishResponse
    {
        [JsonProperty("comment")] public string comment;
        [JsonProperty("tips")] public string[] tips;
        [JsonProperty("source")] public string source;
        [JsonProperty("fallback")] public bool fallback;
        [JsonProperty("latencyMs")] public int latencyMs;
        [JsonProperty("model")] public string model;
    }

    // ── GET /api/v1/health ────────────────────────────────────────────────────

    [JsonObject(MemberSerialization.OptIn)]
    public class HealthResponse
    {
        [JsonProperty("status")] public string status;
        [JsonProperty("model")] public string model;
        [JsonProperty("ollamaReachable")] public bool ollamaReachable;
        [JsonProperty("modelAvailable")] public bool modelAvailable;
        [JsonProperty("warmedUp")] public bool warmedUp;
        [JsonProperty("avgLatencyMs")] public int avgLatencyMs;
        [JsonProperty("queueDepth")] public int queueDepth;
        [JsonProperty("mockMode")] public bool mockMode;
        [JsonProperty("promptVersion")] public string promptVersion;
    }
}
