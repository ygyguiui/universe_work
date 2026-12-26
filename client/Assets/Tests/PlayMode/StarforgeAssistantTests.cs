using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Starforge.Tests
{
    /// <summary>
    /// PRD FR-30..38: step mapping, offline degradation (never blocks gameplay) and, when a backend is running on
    /// the default address, the three live endpoints through the real <see cref="AssistantService"/>.
    /// </summary>
    public class StarforgeAssistantTests
    {
        private bool hadBaseUrl;
        private string savedBaseUrl;
        private string savedToken;

        [SetUp]
        public void SavePrefs()
        {
            hadBaseUrl = PlayerPrefs.HasKey(ServerConfig.BaseUrlKey);
            savedBaseUrl = PlayerPrefs.GetString(ServerConfig.BaseUrlKey, ServerConfig.DefaultBaseUrl);
            savedToken = PlayerPrefs.GetString(ServerConfig.AuthTokenKey, string.Empty);
        }

        [TearDown]
        public void RestorePrefs()
        {
            if (hadBaseUrl) PlayerPrefs.SetString(ServerConfig.BaseUrlKey, savedBaseUrl);
            else PlayerPrefs.DeleteKey(ServerConfig.BaseUrlKey);
            if (!string.IsNullOrEmpty(savedToken)) PlayerPrefs.SetString(ServerConfig.AuthTokenKey, savedToken);
            else PlayerPrefs.DeleteKey(ServerConfig.AuthTokenKey);
            PlayerPrefs.Save();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private static IEnumerator LoadMain()
        {
            GameState.Reset();
            SceneManager.LoadScene("Main", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static IEnumerator WaitForPlayerInput(CyberForgeApp app)
        {
            float until = Time.realtimeSinceStartup + 8f;
            while (!app.PlayerInputEnabled && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(app.PlayerInputEnabled, "intro fade should release player input");
        }

        [Test]
        public void ApiStepMap_BridgesStarforgeOrderToBackendOrder()
        {
            // BuildFlow: 主板入箱, CPU, 散热器, 内存, M.2, 显卡, 电源, POST
            // Backend:   step 5, 1, 4, 2, 3, 7, 6, 8
            int[] expected = { 5, 1, 4, 2, 3, 7, 6, 8 };
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], ApiStepMap.ToBackendStep(i), "flow step " + i);

            Assert.AreEqual("mb", ApiStepMap.PartId(PartCategory.Motherboard));
            Assert.AreEqual("cpu", ApiStepMap.PartId(PartCategory.CPU));
            Assert.AreEqual("cooler", ApiStepMap.PartId(PartCategory.Cooler));
            Assert.AreEqual("ram", ApiStepMap.PartId(PartCategory.RAM));
            Assert.AreEqual("ssd", ApiStepMap.PartId(PartCategory.Storage));
            Assert.AreEqual("gpu", ApiStepMap.PartId(PartCategory.GPU));
            Assert.AreEqual("psu", ApiStepMap.PartId(PartCategory.PSU));

            Assert.AreEqual("wrong_order", ApiStepMap.ErrorType(BuildErrorKind.WrongOrder));
            Assert.AreEqual("wrong_slot", ApiStepMap.ErrorType(BuildErrorKind.WrongBay));
            Assert.AreEqual("orientation", ApiStepMap.ErrorType(BuildErrorKind.WrongOrientation));
            Assert.AreEqual("missing_part", ApiStepMap.ErrorType(BuildErrorKind.MissingOnPost));
            Assert.AreEqual("missing_part", ApiStepMap.ErrorType(BuildErrorKind.MissingCable));

            Assert.AreEqual(8, ApiStepMap.BackendStepForError(BuildErrorKind.MissingOnPost, PartCategory.RAM));
            Assert.AreEqual("post_check", ApiStepMap.PartIdForError(BuildErrorKind.MissingOnPost, PartCategory.RAM, "还差内存没有装"));
            Assert.AreEqual(6, ApiStepMap.BackendStepForError(BuildErrorKind.MissingCable, PartCategory.PSU));
            Assert.AreEqual("cable_24p", ApiStepMap.PartIdForError(BuildErrorKind.MissingCable, PartCategory.PSU, "24-pin 主板供电线没有接"));
            Assert.AreEqual("cable_8p", ApiStepMap.PartIdForError(BuildErrorKind.MissingCable, PartCategory.PSU, "8-pin CPU 供电线没有接"));
            Assert.AreEqual(7, ApiStepMap.BackendStepForError(BuildErrorKind.WrongBay, PartCategory.GPU));
            Assert.AreEqual(1, ApiStepMap.BackendStepForError(BuildErrorKind.WrongOrientation, PartCategory.CPU));
        }

        [UnityTest]
        public IEnumerator Chat_Offline_FallsBackToLocalCopy()
        {
            ServerConfig.BaseUrl = "http://127.0.0.1:9";
            ServerConfig.AuthToken = string.Empty;
            yield return LoadMain();

            var app = Object.FindObjectOfType<CyberForgeApp>();
            var ui = Object.FindObjectOfType<GameUI>();
            Assert.IsNotNull(app);
            Assert.IsNotNull(ui);
            yield return WaitForPlayerInput(app);

            app.OpenChat();
            yield return null;
            Assert.IsTrue(app.ChatOpen, "T / OpenChat should open the chat panel");
            Assert.IsTrue(app.PlayerInputEnabled, "the chat panel is a non-modal overlay: first-person input and the build stopwatch keep running");
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "the chat panel frees the cursor so its buttons stay clickable");
            Assert.IsNotNull(app.Assistant);

            int before = ui.ChatMessageCount;
            app.SubmitAssistantQuestion("这一步怎么做？");
            yield return null;
            Assert.AreEqual(before + 1, ui.ChatMessageCount, "the question is echoed immediately");
            Assert.AreEqual(ChatRole.User, ui.LastChatRole);

            float until = Time.realtimeSinceStartup + 12f;
            while ((ui.ChatBusy || ui.ChatMessageCount < before + 2) && Time.realtimeSinceStartup < until) yield return null;

            Assert.IsFalse(ui.ChatBusy, "pending flag clears when the request settles");
            Assert.AreEqual(before + 2, ui.ChatMessageCount);
            Assert.AreEqual(ChatRole.Local, ui.LastChatRole, "a dead backend must degrade to the local copy");
            StringAssert.Contains("离线提示", ui.LastChatText);
            StringAssert.Contains("后端未连接", ui.LastChatMeta);

            app.CloseChat();
            yield return null;
            Assert.IsFalse(app.ChatOpen);
            Assert.IsTrue(app.PlayerInputEnabled, "closing the chat leaves first-person input enabled");

            Object.Destroy(app.gameObject);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Explain_Offline_ShowsInsightCardWithoutBlocking()
        {
            ServerConfig.BaseUrl = "http://127.0.0.1:9";
            ServerConfig.AuthToken = string.Empty;
            yield return LoadMain();

            var app = Object.FindObjectOfType<CyberForgeApp>();
            var ui = Object.FindObjectOfType<GameUI>();
            Assert.IsNotNull(app);
            Assert.IsNotNull(ui);
            yield return WaitForPlayerInput(app);

            app.ReportBuildError(BuildErrorKind.WrongOrder, PartCategory.GPU, "顺序不对  ·  先完成前面的步骤");
            yield return null;
            Assert.IsTrue(app.PlayerInputEnabled, "an explain request never locks gameplay");
            Assert.IsFalse(ui.ChatOpen, "the insight card shows while the chat stays closed");

            float until = Time.realtimeSinceStartup + 12f;
            while (!ui.InsightVisible && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(ui.InsightVisible, "explain fallback should surface as the insight card");
            Assert.AreEqual(ChatRole.Insight, ui.LastChatRole);
            StringAssert.Contains("本地诊断", ui.LastChatText);

            // Opening the chat later still shows the stored explanation in the conversation log.
            int before = ui.ChatMessageCount;
            app.OpenChat();
            yield return null;
            Assert.AreEqual(before, ui.ChatMessageCount, "the insight is already part of the chat log");
            Assert.IsFalse(ui.InsightVisible, "opening the chat dismisses the floating card");

            Object.Destroy(app.gameObject);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator LiveBackend_AskExplainFinish_WhenServerReachable()
        {
            bool reachable = false;
            using (UnityWebRequest req = UnityWebRequest.Get(ServerConfig.DefaultBaseUrl + ApiRoutes.Health))
            {
                req.timeout = 2;
                yield return req.SendWebRequest();
                reachable = req.result == UnityWebRequest.Result.Success;
                if (!reachable)
                    Debug.Log("[assistant] backend not reachable at " + ServerConfig.DefaultBaseUrl + " → live test skipped (" + req.error + ")");
            }
            if (!reachable)
            {
                Assert.Ignore("backend not running at " + ServerConfig.DefaultBaseUrl);
                yield break;
            }

            ServerConfig.BaseUrl = ServerConfig.DefaultBaseUrl;
            ServerConfig.AuthToken = string.Empty;
            yield return LoadMain();

            var app = Object.FindObjectOfType<CyberForgeApp>();
            var ui = Object.FindObjectOfType<GameUI>();
            Assert.IsNotNull(app);
            Assert.IsNotNull(ui);
            yield return WaitForPlayerInput(app);

            app.OpenChat();
            yield return null;

            app.SubmitAssistantQuestion("CPU 三角标记要怎么对准？");
            float until = Time.realtimeSinceStartup + ServerConfig.AskTimeoutSeconds + 6f;
            while (ui.ChatBusy && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsFalse(ui.ChatBusy, "Ask should settle within the client timeout");
            Assert.AreEqual(ChatRole.Assistant, ui.LastChatRole, "a running backend must answer through HTTP, not the local copy");
            Assert.IsNotEmpty(ui.LastChatText);
            Debug.Log("[assistant] ask meta=" + ui.LastChatMeta + " | text=" + ui.LastChatText);

            int before = ui.ChatMessageCount;
            app.Assistant.ExplainError(BuildErrorKind.WrongOrientation, PartCategory.CPU, "方向反了  ·  CPU还没装入");
            until = Time.realtimeSinceStartup + ServerConfig.ExplainTimeoutSeconds + 6f;
            while (ui.ChatMessageCount == before && Time.realtimeSinceStartup < until) yield return null;
            Assert.Greater(ui.ChatMessageCount, before, "Explain should deliver an insight");
            Assert.AreEqual(ChatRole.Insight, ui.LastChatRole);
            Debug.Log("[assistant] explain meta=" + ui.LastChatMeta + " | text=" + ui.LastChatText);

            app.Assistant.Finish(88, 240f);
            until = Time.realtimeSinceStartup + ServerConfig.FinishTimeoutSeconds + 6f;
            while (!ui.LastResultCommentFromBackend && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(ui.LastResultCommentFromBackend, "Finish should return a backend comment");
            Debug.Log("[assistant] finish comment=" + ui.ResultCommentText);

            Object.Destroy(app.gameObject);
            yield return null;
            yield return null;
        }
    }
}
