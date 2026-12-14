using System;
using UnityEngine;

namespace BuildItVR.Core
{
    /// <summary>
    /// 单个装机步骤的配置。8 个步骤 = 8 个资产。
    /// 存放位置：Assets/Data/Steps/
    /// </summary>
    [CreateAssetMenu(menuName = "BuildItVR/步骤定义 Step Definition", fileName = "Step_")]
    public class StepDefinition : ScriptableObject
    {
        [Header("标识")]
        [Tooltip("从 0 开始，必须与数组顺序一致")]
        public int stepIndex;
        public string title;

        [Header("文案")]
        [TextArea(1, 3)] public string hint;
        [TextArea(1, 3)] public string errorTip;

        [Header("完成条件")]
        [Tooltip("本步必须装入的零件 partId")]
        public string[] requiredPartIds = new string[0];
        [Tooltip("这些零件必须已装好，本步才可开始（依赖校验）")]
        public string[] prerequisitePartIds = new string[0];

        [Header("AI 助教")]
        [Tooltip("面板上展示的快捷问题，按本步动态生成")]
        public string[] quickQuestions = new string[0];

        public bool Requires(string partId)
        {
            if (requiredPartIds == null) return false;
            for (int i = 0; i < requiredPartIds.Length; i++)
                if (requiredPartIds[i] == partId) return true;
            return false;
        }
    }
}
