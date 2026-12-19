// AuthClient.cs
// 账号接口客户端：注册 / 登录 / 登出。
// 成功后把 token 与账号信息写入 AuthSession（AIChatClient 会自动带上）。
// 错误一律转成一句中文提示交给 onDone（null 表示成功）。

using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace BuildItVR.Net
{
    public class AuthClient : MonoBehaviour
    {
        [SerializeField] private ServerConfig config;

        public bool IsBusy { get; private set; }

        private void Awake()
        {
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<ServerConfig>();
                Debug.LogWarning("[AuthClient] 未挂 ServerConfig，使用默认配置 127.0.0.1:8000。");
            }
        }

        public void Register(string username, string password, string displayName, Action<string> onDone)
        {
            if (IsBusy) return;

            var payload = new RegisterRequest
            {
                username = (username ?? string.Empty).Trim(),
                password = password ?? string.Empty,
                displayName = (displayName ?? string.Empty).Trim()
            };
            StartCoroutine(PostRoutine(config.RegisterUrl, JsonUtility.ToJson(payload), false, onDone));
        }

        public void Login(string username, string password, Action<string> onDone)
        {
            if (IsBusy) return;

            var payload = new LoginRequest
            {
                username = (username ?? string.Empty).Trim(),
                password = password ?? string.Empty
            };
            StartCoroutine(PostRoutine(config.LoginUrl, JsonUtility.ToJson(payload), false, onDone));
        }

        public void Logout(Action onDone = null)
        {
            if (IsBusy)
            {
                onDone?.Invoke();
                return;
            }

            if (string.IsNullOrEmpty(AuthSession.Token))
            {
                AuthSession.Clear();
                onDone?.Invoke();
                return;
            }

            StartCoroutine(LogoutRoutine(onDone));
        }

        private IEnumerator LogoutRoutine(Action onDone)
        {
            IsBusy = true;
            using (var request = BuildPost(config.LogoutUrl, "{}", true))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[AuthClient] logout 失败：{request.error} (code {request.responseCode})");
                }
            }
            IsBusy = false;

            // 不管后端是否收到，本地登录态一律清掉，避免卡在“已登录但用不了”。
            AuthSession.Clear();
            onDone?.Invoke();
        }

        private IEnumerator PostRoutine(string url, string body, bool withAuth, Action<string> onDone)
        {
            IsBusy = true;
            string error = null;

            using (var request = BuildPost(url, body, withAuth))
            {
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    var account = SafeParse<AccountResponse>(request.downloadHandler.text);
                    if (account == null || string.IsNullOrEmpty(account.token))
                    {
                        error = "服务器返回的数据看不懂，请确认后端版本一致。";
                    }
                    else
                    {
                        AuthSession.Save(account);
                    }
                }
                else
                {
                    error = DescribeError(request);
                }
            }

            IsBusy = false;
            onDone?.Invoke(error);
        }

        private UnityWebRequest BuildPost(string url, string json, bool withAuth)
        {
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            byte[] raw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(raw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = Mathf.CeilToInt(config.timeoutSec);
            if (withAuth && !string.IsNullOrEmpty(AuthSession.Token))
            {
                request.SetRequestHeader("Authorization", "Bearer " + AuthSession.Token);
            }
            return request;
        }

        private static string DescribeError(UnityWebRequest request)
        {
            if (request.result == UnityWebRequest.Result.ConnectionError || request.responseCode == 0)
            {
                return "连不上服务器，请检查后端是否已启动、地址是否正确。";
            }

            string body = request.downloadHandler != null ? request.downloadHandler.text : string.Empty;
            var envelope = SafeParse<ApiErrorEnvelope>(body);
            if (envelope != null && envelope.detail != null && !string.IsNullOrEmpty(envelope.detail.detail))
            {
                return envelope.detail.detail;
            }

            switch (request.responseCode)
            {
                case 401: return "用户名或密码错误";
                case 403: return "账号已被管理员停用，请联系管理员";
                case 409: return "用户名已被占用，换一个试试";
                case 422: return "输入不符合要求：用户名 3–32 位字母/数字/下划线，密码至少 6 位";
                default: return "请求失败（HTTP " + request.responseCode + "）";
            }
        }

        private static T SafeParse<T>(string json) where T : class
        {
            try
            {
                return JsonUtility.FromJson<T>(json);
            }
            catch (Exception exc)
            {
                Debug.LogWarning($"[AuthClient] JSON 解析失败：{exc.Message}");
                return null;
            }
        }
    }
}
