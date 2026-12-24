using System;
using System.Collections;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace Starforge
{
    /// <summary>
    /// Frontend wrapper for the four backend endpoints in PRD §13.1. The gameplay wiring lives in
    /// <see cref="AssistantService"/>: it feeds the request DTOs from <see cref="BuildFlow"/>/<see cref="GameState"/>,
    /// maps steps through <see cref="ApiStepMap"/> and keeps the local copy as the fallback whenever
    /// <see cref="ApiResult{T}.success"/> is false.
    /// </summary>
    public class AIChatClient : MonoBehaviour
    {
        public class ApiResult<T>
        {
            public bool success;
            public T data;
            public string error;
            public long httpCode;
            public float elapsedMs;
        }

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Include,
            MissingMemberHandling = MissingMemberHandling.Ignore
        };

        public static AIChatClient Create(Transform parent)
        {
            var go = new GameObject("AI Chat Client // Runtime HTTP");
            go.transform.SetParent(parent, false);
            return go.AddComponent<AIChatClient>();
        }

        /// <summary>POST /api/v1/assistant/ask — FR-33 / FR-30..35.</summary>
        public void Ask(AskRequest request, Action<ApiResult<AskResponse>> onDone)
        {
            if (request == null) { Deliver(onDone, Failure<AskResponse>("request is null")); return; }
            StartCoroutine(SendJson(ApiRoutes.Ask, request, ServerConfig.AskTimeoutSeconds, ServerConfig.DefaultRetries, onDone));
        }

        /// <summary>POST /api/v1/assistant/explain — FR-36 enhanced error explanation.</summary>
        public void Explain(ExplainRequest request, Action<ApiResult<ExplainResponse>> onDone)
        {
            if (request == null) { Deliver(onDone, Failure<ExplainResponse>("request is null")); return; }
            StartCoroutine(SendJson(ApiRoutes.Explain, request, ServerConfig.ExplainTimeoutSeconds, ServerConfig.DefaultRetries, onDone));
        }

        /// <summary>POST /api/v1/session/finish — FR-37 settlement comment (single 8s attempt, no retry).</summary>
        public void Finish(FinishRequest request, Action<ApiResult<FinishResponse>> onDone)
        {
            if (request == null) { Deliver(onDone, Failure<FinishResponse>("request is null")); return; }
            StartCoroutine(SendJson(ApiRoutes.Finish, request, ServerConfig.FinishTimeoutSeconds, 0, onDone));
        }

        /// <summary>GET /api/v1/health — FR-38 offline badge / liveness probe.</summary>
        public void Health(Action<ApiResult<HealthResponse>> onDone)
        {
            StartCoroutine(Send(ApiRoutes.Health, null, false, ServerConfig.HealthTimeoutSeconds, 0, onDone));
        }

        private IEnumerator SendJson<TResponse>(string route, object body, float timeoutSeconds, int retries, Action<ApiResult<TResponse>> onDone)
        {
            string json;
            try
            {
                json = JsonConvert.SerializeObject(body, JsonSettings);
            }
            catch (Exception ex)
            {
                Deliver(onDone, Failure<TResponse>("serialize error: " + ex.Message));
                yield break;
            }
            yield return Send(route, json, true, timeoutSeconds, retries, onDone);
        }

        private IEnumerator Send<TResponse>(string route, string jsonBody, bool isPost, float timeoutSeconds, int retries, Action<ApiResult<TResponse>> onDone)
        {
            string url = ServerConfig.BaseUrl + route;
            float started = Time.realtimeSinceStartup;
            int attempts = Mathf.Max(0, retries) + 1;
            ApiResult<TResponse> last = Failure<TResponse>("request never ran");

            for (int attempt = 0; attempt < attempts; attempt++)
            {
                using (UnityWebRequest req = isPost ? BuildPost(url, jsonBody) : UnityWebRequest.Get(url))
                {
                    req.timeout = Mathf.Max(1, Mathf.CeilToInt(timeoutSeconds));
                    req.SetRequestHeader("Accept", "application/json");
                    string token = ServerConfig.AuthToken;
                    if (!string.IsNullOrEmpty(token)) req.SetRequestHeader("Authorization", "Bearer " + token);
                    yield return req.SendWebRequest();

                    long code = req.responseCode;
                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        string text = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
                        if (string.IsNullOrEmpty(text))
                        {
                            last = Failure<TResponse>("empty response body", code);
                        }
                        else
                        {
                            try
                            {
                                TResponse parsed = JsonConvert.DeserializeObject<TResponse>(text, JsonSettings);
                                if (parsed == null) last = Failure<TResponse>("response parsed to null", code);
                                else last = new ApiResult<TResponse> { success = true, data = parsed, httpCode = code };
                            }
                            catch (Exception ex)
                            {
                                last = Failure<TResponse>("invalid JSON: " + ex.Message, code);
                            }
                        }
                    }
                    else
                    {
                        string reason = string.IsNullOrEmpty(req.error) ? "request failed" : req.error;
                        last = Failure<TResponse>("HTTP " + code + " · " + reason, code);
                    }
                }

                if (last.success) break;
                // Auth failures (accounts enabled on the backend) never get better by retrying.
                if (last.httpCode == 401 || last.httpCode == 403) break;
                if (attempt + 1 < attempts) yield return new WaitForSecondsRealtime(0.15f);
            }

            last.elapsedMs = (Time.realtimeSinceStartup - started) * 1000f;
            Deliver(onDone, last);
        }

        private static UnityWebRequest BuildPost(string url, string jsonBody)
        {
            var req = new UnityWebRequest(url, "POST");
            byte[] payload = Encoding.UTF8.GetBytes(string.IsNullOrEmpty(jsonBody) ? "{}" : jsonBody);
            req.uploadHandler = new UploadHandlerRaw(payload);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            return req;
        }

        private static ApiResult<T> Failure<T>(string error, long httpCode = 0)
        {
            return new ApiResult<T>
            {
                success = false,
                data = default(T),
                error = string.IsNullOrEmpty(error) ? "unknown error" : error,
                httpCode = httpCode
            };
        }

        private static void Deliver<T>(Action<ApiResult<T>> onDone, ApiResult<T> result)
        {
            if (onDone != null) onDone(result);
        }
    }
}
