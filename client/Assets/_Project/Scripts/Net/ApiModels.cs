// ApiModels.cs
// 与后端 server/app/models.py 一一对应的请求/响应模型。
// 字段名必须与 JSON key 完全一致，JsonUtility 才不会静默丢字段。

using System;
using System.Collections.Generic;

namespace BuildItVR.Net
{
    [Serializable]
    public class AskContext
    {
        public List<string> installedParts = new List<string>();
        public string lastError; // 可为 null，直接传 null 即可
    }

    [Serializable]
    public class AskRequest
    {
        public string sessionId;
        public int stepIndex;
        public string question;
        public AskContext context = new AskContext();
    }

    [Serializable]
    public class AskResponse
    {
        public string answer;
        public string source;   // ai / cache / fallback / mock
        public bool fallback;
        public int latencyMs;
        public string model;
        public string promptVersion;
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
        public string model;
        public string promptVersion;
    }

    [Serializable]
    public class ErrorItem
    {
        public int stepIndex;
        public string errorType;
        public string partId;
    }

    [Serializable]
    public class FinishRequest
    {
        public string sessionId;
        public int score;
        public int durationSec;
        public List<ErrorItem> errors = new List<ErrorItem>();
    }

    [Serializable]
    public class FinishResponse
    {
        public string comment;
        public List<string> tips = new List<string>();
        public string source;
        public bool fallback;
        public int latencyMs;
        public string model;
        public string promptVersion;
    }

    [Serializable]
    public class HealthResponse
    {
        public string status;        // ok / degraded
        public string model;
        public bool ollamaReachable;
        public bool modelAvailable;
        public bool warmedUp;
        public int avgLatencyMs;
        public int queueDepth;
        public bool mockMode;
        public string promptVersion;
    }
}
