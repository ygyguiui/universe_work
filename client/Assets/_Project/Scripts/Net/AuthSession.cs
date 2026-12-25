// AuthSession.cs
// 当前登录态的单一存放点：token 与账号信息都放这里，并用 PlayerPrefs 持久化。
// AIChatClient 只读这里拿 token，不直接依赖 AuthClient / UI，互相解耦。

using System;
using UnityEngine;

namespace BuildItVR.Net
{
    public static class AuthSession
    {
        private const string KeyToken = "buildit.auth.token";
        private const string KeyUserId = "buildit.auth.userId";
        private const string KeyUsername = "buildit.auth.username";
        private const string KeyDisplayName = "buildit.auth.displayName";
        private const string KeyIsAdmin = "buildit.auth.isAdmin";

        public static string Token { get; private set; } = string.Empty;
        public static int UserId { get; private set; }
        public static string Username { get; private set; } = string.Empty;
        public static string DisplayName { get; private set; } = string.Empty;
        public static bool IsAdmin { get; private set; }

        public static bool IsLoggedIn => !string.IsNullOrEmpty(Token);

        /// <summary>登录、退出或 token 被清空时触发，UI 据此刷新。</summary>
        public static event Action Changed;

        static AuthSession()
        {
            Load();
        }

        public static void Load()
        {
            Token = PlayerPrefs.GetString(KeyToken, string.Empty);
            UserId = PlayerPrefs.GetInt(KeyUserId, 0);
            Username = PlayerPrefs.GetString(KeyUsername, string.Empty);
            DisplayName = PlayerPrefs.GetString(KeyDisplayName, string.Empty);
            IsAdmin = PlayerPrefs.GetInt(KeyIsAdmin, 0) == 1;
        }

        public static void Save(AccountResponse account)
        {
            if (account == null || string.IsNullOrEmpty(account.token))
            {
                return;
            }

            Token = account.token;
            UserId = account.userId;
            Username = account.username ?? string.Empty;
            DisplayName = string.IsNullOrEmpty(account.displayName) ? Username : account.displayName;
            IsAdmin = account.isAdmin;

            PlayerPrefs.SetString(KeyToken, Token);
            PlayerPrefs.SetInt(KeyUserId, UserId);
            PlayerPrefs.SetString(KeyUsername, Username);
            PlayerPrefs.SetString(KeyDisplayName, DisplayName);
            PlayerPrefs.SetInt(KeyIsAdmin, IsAdmin ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>清掉本地登录态（不负责通知后端吊销令牌）。</summary>
        public static void Clear()
        {
            bool had = IsLoggedIn || !string.IsNullOrEmpty(Username);
            Token = string.Empty;
            UserId = 0;
            Username = string.Empty;
            DisplayName = string.Empty;
            IsAdmin = false;

            PlayerPrefs.DeleteKey(KeyToken);
            PlayerPrefs.DeleteKey(KeyUserId);
            PlayerPrefs.DeleteKey(KeyUsername);
            PlayerPrefs.DeleteKey(KeyDisplayName);
            PlayerPrefs.DeleteKey(KeyIsAdmin);
            PlayerPrefs.Save();
            if (had)
            {
                Changed?.Invoke();
            }
        }
    }
}
