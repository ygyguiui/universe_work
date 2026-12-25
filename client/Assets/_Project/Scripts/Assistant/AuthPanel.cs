// AuthPanel.cs
// 登录面板控制器：未登录显示「用户名 / 密码 / 昵称 + 登录 / 注册」，
// 登录后切换成「当前账号 + 退出登录」。
// 真正发请求的是 AuthClient，token 存在 AuthSession（AIChatClient 自动读取）。

using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace BuildItVR.Assistant
{
    public class AuthPanel : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField] private Net.AuthClient authClient;
        [SerializeField] private GameObject loginForm;
        [SerializeField] private GameObject accountRow;
        [SerializeField] private InputField usernameInput;
        [SerializeField] private InputField passwordInput;
        [SerializeField] private InputField displayNameInput;
        [SerializeField] private Button loginButton;
        [SerializeField] private Button registerButton;
        [SerializeField] private Button logoutButton;
        [SerializeField] private Text accountText;
        [SerializeField] private Text statusText;

        static readonly Regex UsernamePattern = new Regex("^[A-Za-z0-9_]{3,32}$");

        static readonly Color ColorWarn = new Color(0.98f, 0.80f, 0.42f, 1f);
        static readonly Color ColorOk = new Color(0.55f, 0.85f, 0.65f, 1f);
        static readonly Color ColorIdle = new Color(0.72f, 0.76f, 0.84f, 1f);

        bool _busy;

        void OnEnable()
        {
            if (loginButton != null) loginButton.onClick.AddListener(OnLoginClicked);
            if (registerButton != null) registerButton.onClick.AddListener(OnRegisterClicked);
            if (logoutButton != null) logoutButton.onClick.AddListener(OnLogoutClicked);
            if (usernameInput != null) usernameInput.onEndEdit.AddListener(OnInputEndEdit);
            if (passwordInput != null) passwordInput.onEndEdit.AddListener(OnInputEndEdit);
            Net.AuthSession.Changed += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            if (loginButton != null) loginButton.onClick.RemoveListener(OnLoginClicked);
            if (registerButton != null) registerButton.onClick.RemoveListener(OnRegisterClicked);
            if (logoutButton != null) logoutButton.onClick.RemoveListener(OnLogoutClicked);
            if (usernameInput != null) usernameInput.onEndEdit.RemoveListener(OnInputEndEdit);
            if (passwordInput != null) passwordInput.onEndEdit.RemoveListener(OnInputEndEdit);
            Net.AuthSession.Changed -= Refresh;
        }

        void OnInputEndEdit(string _)
        {
            if (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                return;
            }
            if (!Net.AuthSession.IsLoggedIn)
            {
                OnLoginClicked();
            }
        }

        public void Refresh()
        {
            bool loggedIn = Net.AuthSession.IsLoggedIn;
            if (loginForm != null) loginForm.SetActive(!loggedIn);
            if (accountRow != null) accountRow.SetActive(loggedIn);

            if (accountText != null)
            {
                if (loggedIn)
                {
                    string name = string.IsNullOrEmpty(Net.AuthSession.DisplayName)
                        ? Net.AuthSession.Username
                        : Net.AuthSession.DisplayName;
                    string admin = Net.AuthSession.IsAdmin ? "（管理员）" : string.Empty;
                    accountText.text = "已登录：" + name + admin + "\n账号：" + Net.AuthSession.Username;
                }
                else
                {
                    accountText.text = string.Empty;
                }
            }
        }

        public void OnLoginClicked()
        {
            if (_busy) return;

            string username = usernameInput != null ? usernameInput.text.Trim() : string.Empty;
            string password = passwordInput != null ? passwordInput.text : string.Empty;

            if (string.IsNullOrEmpty(username))
            {
                SetStatus("先填用户名。", ColorWarn);
                return;
            }
            if (string.IsNullOrEmpty(password))
            {
                SetStatus("先填密码。", ColorWarn);
                return;
            }
            if (authClient == null)
            {
                SetStatus("面板未连接 AuthClient，请重新用菜单生成面板。", ColorWarn);
                return;
            }

            SetBusy(true);
            SetStatus("正在登录…", ColorIdle);
            authClient.Login(username, password, OnAuthDone);
        }

        public void OnRegisterClicked()
        {
            if (_busy) return;

            string username = usernameInput != null ? usernameInput.text.Trim() : string.Empty;
            string password = passwordInput != null ? passwordInput.text : string.Empty;
            string displayName = displayNameInput != null ? displayNameInput.text.Trim() : string.Empty;

            if (!UsernamePattern.IsMatch(username))
            {
                SetStatus("用户名需为 3–32 位字母、数字或下划线。", ColorWarn);
                return;
            }
            if (password.Length < 6 || password.Length > 128)
            {
                SetStatus("密码需为 6–128 位。", ColorWarn);
                return;
            }
            if (displayName.Length > 32)
            {
                SetStatus("昵称不能超过 32 个字。", ColorWarn);
                return;
            }
            if (authClient == null)
            {
                SetStatus("面板未连接 AuthClient，请重新用菜单生成面板。", ColorWarn);
                return;
            }

            SetBusy(true);
            SetStatus("正在注册…", ColorIdle);
            authClient.Register(username, password, displayName, OnAuthDone);
        }

        void OnLogoutClicked()
        {
            if (_busy) return;

            if (authClient == null)
            {
                Net.AuthSession.Clear();
                return;
            }

            SetBusy(true);
            SetStatus("正在退出…", ColorIdle);
            authClient.Logout(() =>
            {
                SetBusy(false);
                SetStatus("已退出登录，之后的提问按匿名记录。", ColorIdle);
            });
        }

        void OnAuthDone(string error)
        {
            SetBusy(false);
            if (!string.IsNullOrEmpty(error))
            {
                SetStatus(error, ColorWarn);
                return;
            }

            if (passwordInput != null) passwordInput.text = string.Empty;
            SetStatus("登录成功，之后的提问会记到你的账号名下。", ColorOk);
        }

        void SetBusy(bool busy)
        {
            _busy = busy;
            if (loginButton != null) loginButton.interactable = !busy;
            if (registerButton != null) registerButton.interactable = !busy;
            if (logoutButton != null) logoutButton.interactable = !busy;
        }

        void SetStatus(string text, Color color)
        {
            if (statusText == null) return;
            statusText.text = text;
            statusText.color = color;
        }
    }
}
