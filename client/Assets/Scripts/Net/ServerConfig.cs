using System;
using UnityEngine;

namespace Starforge
{
    /// <summary>
    /// PRD FR-42: the backend address is kept in PlayerPrefs so the venue IP can be changed on site without a rebuild.
    /// Timeouts and retry policy mirror FR-38 (3s timeout, retry once, degrade to local copy).
    /// </summary>
    public static class ServerConfig
    {
        public const string DefaultBaseUrl = "http://127.0.0.1:8000";
        public const string BaseUrlKey = "starforge.server.base_url";
        public const string AuthTokenKey = "starforge.server.token";

        // The local qwen3:8b model on Ollama takes several seconds per answer, and the backend itself waits up to
        // 15s (ask/explain) or 45s (finish) before it answers with its own fallback text. The client waits a little
        // longer than the server so the server's fallback wins instead of an Unreal-side timeout.
        public const float AskTimeoutSeconds = 20f;
        public const float ExplainTimeoutSeconds = 20f;
        public const float FinishTimeoutSeconds = 50f;
        public const float HealthTimeoutSeconds = 3f;
        public const int DefaultRetries = 1;

        /// <summary>Optional bearer token (accounts from the c/server backend). Empty means anonymous requests.</summary>
        public static string AuthToken
        {
            get { return PlayerPrefs.GetString(AuthTokenKey, string.Empty); }
            set
            {
                if (string.IsNullOrEmpty(value)) PlayerPrefs.DeleteKey(AuthTokenKey);
                else PlayerPrefs.SetString(AuthTokenKey, value.Trim());
                PlayerPrefs.Save();
            }
        }

        /// <summary>
        /// Base URL without a trailing slash, e.g. "http://127.0.0.1:8000".
        /// 优先级：PlayerPrefs（应用内/测试里设置）→ 编辑器/电脑端固定走 127.0.0.1 → 设备上的 server_url.txt
        /// → 随包打包的 Resources/server_url.txt → 默认 127.0.0.1。
        /// 编辑器里不用 server_url.txt 的局域网 IP：那个地址是给头显打包用的，本机 DHCP 换了 IP 后
        /// 旧地址 3 秒超时，界面就会显示“AI 助教 离线 · 本地提示模式”。
        /// </summary>
        public static string BaseUrl
        {
            get
            {
                string stored = PlayerPrefs.GetString(BaseUrlKey, string.Empty);
                if (!string.IsNullOrEmpty(stored)) return Normalize(stored);
#if UNITY_EDITOR
                return DefaultBaseUrl;
#else
                return Normalize(DeviceBaseUrl());
#endif
            }
            set { PlayerPrefs.SetString(BaseUrlKey, Normalize(value)); PlayerPrefs.Save(); }
        }

        private static string deviceBaseUrl;
        private static bool deviceBaseUrlChecked;

        /// <summary>
        /// 打包后（头显/独立运行）的后端地址来源，没有配置时返回 null：
        /// 1) Application.persistentDataPath/server_url.txt —— 一行 http://PC的IP:8000，
        ///    用 adb push 到 /sdcard/Android/data/&lt;包名&gt;/files/server_url.txt 即可，现场换 IP 不用重新打包；
        /// 2) Resources/server_url.txt —— 打包时随包带入（构建前放进 Assets/Resources/ 即可）。
        /// </summary>
        public static string DeviceBaseUrl()
        {
            if (deviceBaseUrlChecked) return deviceBaseUrl;
            deviceBaseUrlChecked = true;
            deviceBaseUrl = CleanUrl(ReadUrlFile(System.IO.Path.Combine(Application.persistentDataPath, "server_url.txt")));
            if (string.IsNullOrEmpty(deviceBaseUrl))
            {
                TextAsset bundled = Resources.Load<TextAsset>("server_url");
                if (bundled != null) deviceBaseUrl = CleanUrl(bundled.text);
            }
            return deviceBaseUrl;
        }

        /// <summary>改完 server_url.txt 后调用，下次读取重新加载（无需重启应用）。</summary>
        public static void ReloadDeviceBaseUrl()
        {
            deviceBaseUrlChecked = false;
            deviceBaseUrl = null;
        }

        private static string ReadUrlFile(string path)
        {
            try
            {
                if (System.IO.File.Exists(path)) return System.IO.File.ReadAllText(path);
            }
            catch (Exception)
            {
                // 读不到当作没有配置
            }
            return null;
        }

        private static string CleanUrl(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string[] lines = raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                return line;
            }
            return null;
        }

        public static bool HasCustomBaseUrl
        {
            get { return PlayerPrefs.HasKey(BaseUrlKey); }
        }

        public static string Normalize(string raw)
        {
            string value = (raw ?? string.Empty).Trim();
            if (value.Length == 0) return DefaultBaseUrl;
            if (!value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                value = "http://" + value;
            return value.TrimEnd('/');
        }

        public static void ResetToDefault()
        {
            PlayerPrefs.DeleteKey(BaseUrlKey);
            PlayerPrefs.Save();
        }

        /// <summary>PRD session id format "s_20261201_1530", extended with seconds so F2 restarts get their own session.</summary>
        public static string NewSessionId()
        {
            return "s_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        }
    }
}
