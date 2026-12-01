// AssistantDebugSetup.cs
// 放在 Assets 下即可，不需要手动搭场景。
// 菜单：BuildItVR → 创建联调测试物体

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BuildItVR.DebugTools
{
    public static class AssistantDebugSetup
    {
        private const string ObjectName = "AIAssistant_Debug";

        [MenuItem("BuildItVR/创建联调测试物体")]
        public static void CreateDebugObject()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.isLoaded)
            {
                EditorUtility.DisplayDialog("BuildIt VR", "先打开一个场景（比如 SampleScene）。", "好");
                return;
            }

            GameObject existing = GameObject.Find(ObjectName);
            if (existing != null)
            {
                Selection.activeGameObject = existing;
                EditorGUIUtility.PingObject(existing);
                Debug.Log("[BuildItVR] 场景里已经有联调物体了，已选中。");
                return;
            }

            var go = new GameObject(ObjectName);
            go.AddComponent<Net.AIChatClient>();
            go.AddComponent<AssistantDebugUI>();

            Undo.RegisterCreatedObjectUndo(go, "Create AI Assistant Debug Object");
            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(scene);

            Debug.Log("[BuildItVR] 已创建联调物体：点 Play，右上角出面板，输入问题回车即可。");
        }
    }
}
#endif
