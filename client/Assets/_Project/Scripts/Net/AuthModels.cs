// AuthModels.cs
// 账号接口（server/app/routers/auth.py）的请求/响应模型。
// 字段名必须与后端 JSON key 完全一致，JsonUtility 才不会静默丢字段。

using System;

namespace BuildItVR.Net
{
    [Serializable]
    public class RegisterRequest
    {
        public string username;
        public string password;
        public string displayName;
    }

    [Serializable]
    public class LoginRequest
    {
        public string username;
        public string password;
    }

    [Serializable]
    public class AccountResponse
    {
        public int userId;
        public string username;
        public string displayName;
        public string token;
        public string expiresAt;
        public bool isAdmin;
    }

    /// <summary>后端业务错误：{"detail":{"error":"...","detail":"中文提示"}}。</summary>
    [Serializable]
    public class ApiErrorDetail
    {
        public string error;
        public string detail;
    }

    [Serializable]
    public class ApiErrorEnvelope
    {
        public ApiErrorDetail detail;
    }

    [Serializable]
    public class OkResponse
    {
        public bool ok;
    }
}
