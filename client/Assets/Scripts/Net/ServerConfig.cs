using UnityEngine;

namespace BuildItVR.Net
{
    /// <summary>
    /// 后端地址与超时配置。
    /// 存放位置：Assets/Data/ServerConfig.asset（由场景里挂 AIChatClient 的物体直接引用，不进 Resources）
    ///
    /// 支持运行时覆盖（FR-42）：设置页改完 IP 会写入 PlayerPrefs，
    /// 下次启动仍生效，现场救急不用重新打包。
    /// </summary>
    [CreateAssetMenu(menuName = "BuildItVR/服务器配置 Server Config", fileName = "ServerConfig")]
    public class ServerConfig : ScriptableObject
    {
        private const string PrefKey = "builditvr.server.baseurl";

        [Header("后端地址")]
        [Tooltip("adb reverse 场景填 http://127.0.0.1:8000；局域网填 http://192.168.x.x:8000")]
        [SerializeField] private string baseUrl = "http://127.0.0.1:8000";

        [Header("超时（秒）")]
        [SerializeField] private float askTimeout = 3f;
        [SerializeField] private float explainTimeout = 3f;
        [SerializeField] private float finishTimeout = 8f;

        [Header("重试")]
        [Tooltip("仅对网络类错误重试，超时不重试（重试只会让玩家多等一个超时）")]
        [SerializeField] private int maxRetries = 1;

        [Header("调试")]
        [Tooltip("勾上后不打后端，直接返回假数据。A 在 C 的 Mock 就绪前用它开发")]
        [SerializeField] private bool useMock;

        public float AskTimeout => Mathf.Max(0.5f, askTimeout);
        public float ExplainTimeout => Mathf.Max(0.5f, explainTimeout);
        public float FinishTimeout => Mathf.Max(0.5f, finishTimeout);
        public int MaxRetries => Mathf.Max(0, maxRetries);
        public bool UseMock => useMock;

        /// <summary>实际生效的地址：PlayerPrefs 覆盖值优先，否则用资产里的值</summary>
        public string BaseUrl
        {
            get
            {
                string overridden = PlayerPrefs.GetString(PrefKey, string.Empty);
                string url = string.IsNullOrEmpty(overridden) ? baseUrl : overridden;
                return url.TrimEnd('/');
            }
        }

        public string DefaultBaseUrl => baseUrl.TrimEnd('/');

        public void SetRuntimeOverride(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) PlayerPrefs.DeleteKey(PrefKey);
            else PlayerPrefs.SetString(PrefKey, url.Trim().TrimEnd('/'));
            PlayerPrefs.Save();
        }

        public bool HasRuntimeOverride => !string.IsNullOrEmpty(PlayerPrefs.GetString(PrefKey, string.Empty));
    }
}
