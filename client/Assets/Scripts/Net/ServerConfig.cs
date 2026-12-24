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

        /// <summary>Base URL without a trailing slash, e.g. "http://127.0.0.1:8000".</summary>
        public static string BaseUrl
        {
            get { return Normalize(PlayerPrefs.GetString(BaseUrlKey, DefaultBaseUrl)); }
            set { PlayerPrefs.SetString(BaseUrlKey, Normalize(value)); PlayerPrefs.Save(); }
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
