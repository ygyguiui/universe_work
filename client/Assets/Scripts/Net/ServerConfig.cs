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

        public const float AskTimeoutSeconds = 3f;
        public const float ExplainTimeoutSeconds = 3f;
        public const float FinishTimeoutSeconds = 8f;
        public const float HealthTimeoutSeconds = 2f;
        public const int DefaultRetries = 1;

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

        /// <summary>PRD session id format: "s_20261201_1530".</summary>
        public static string NewSessionId()
        {
            return "s_" + DateTime.Now.ToString("yyyyMMdd_HHmm");
        }
    }
}
