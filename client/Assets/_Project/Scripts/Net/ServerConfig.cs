// ServerConfig.cs
// 一个可挂到场景里的配置对象，避免地址和超时散落在各处。

using UnityEngine;

namespace BuildItVR.Net
{
    [CreateAssetMenu(fileName = "ServerConfig", menuName = "BuildItVR/Server Config")]
    public class ServerConfig : ScriptableObject
    {
        [Header("后端地址（Quest 串流调试用 127.0.0.1，一体机用 PC 局域网 IP）")]
        public string baseUrl = "http://127.0.0.1:8000";

        [Header("单次请求超时（秒）。ADEQUATE 8~10 秒，超时就走本地兜底")]
        [Range(3f, 30f)] public float timeoutSec = 10f;

        [Header("网络失败重试次数（只重试连接类错误，不重试业务错误）")]
        [Range(0, 2)] public int retryCount = 1;

        [Header("健康检查间隔（秒），0 表示只在开始时查一次")]
        [Range(0f, 60f)] public float healthCheckIntervalSec = 15f;

        [Header("离线时是否使用本地兜底话术")]
        public bool useLocalFallback = true;

        public string AskUrl => baseUrl.TrimEnd('/') + "/api/v1/assistant/ask";
        public string ExplainUrl => baseUrl.TrimEnd('/') + "/api/v1/assistant/explain";
        public string FinishUrl => baseUrl.TrimEnd('/') + "/api/v1/session/finish";
        public string HealthUrl => baseUrl.TrimEnd('/') + "/api/v1/health";

        // 账号接口（与 server/app/routers/auth.py 对应）
        public string RegisterUrl => baseUrl.TrimEnd('/') + "/api/v1/auth/register";
        public string LoginUrl => baseUrl.TrimEnd('/') + "/api/v1/auth/login";
        public string LogoutUrl => baseUrl.TrimEnd('/') + "/api/v1/auth/logout";
        public string MeUrl => baseUrl.TrimEnd('/') + "/api/v1/auth/me";
    }
}
