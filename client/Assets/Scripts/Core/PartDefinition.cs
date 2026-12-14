using UnityEngine;

namespace BuildItVR.Core
{
    /// <summary>
    /// 零件数据定义。内容同学填字段，程序不碰内容。
    /// 存放位置：Assets/Data/Parts/
    /// </summary>
    [CreateAssetMenu(menuName = "BuildItVR/零件定义 Part Definition", fileName = "Part_")]
    public class PartDefinition : ScriptableObject
    {
        [Header("身份")]
        [Tooltip("唯一 ID，必须和预制体上的 GrabbablePart 一致，也是后端知识库的 partId")]
        public string partId;
        [Tooltip("显示名称，如「CPU 处理器」")]
        public string displayName;
        [TextArea(2, 3)] public string spec;
        [TextArea(2, 4)] public string knowledge;

        [Header("插槽规则")]
        [Tooltip("能插入哪种插槽，如 socket_cpu，必须与 PartSocket 的 socketTag 一致")]
        public string socketTag;
        [Tooltip("相对插槽的正确朝向（欧拉角）。CPU 这类有方向的零件必须填")]
        public Vector3 correctLocalEuler;
        [Tooltip("允许的角度偏差（度）")]
        public float angleTolerance = 15f;

        [Header("教学")]
        [TextArea(1, 3)] public string shortHint;

        /// <summary>该零件的类型是否与插槽匹配</summary>
        public bool FitsSocket(string tag)
        {
            return !string.IsNullOrEmpty(socketTag) && socketTag == tag;
        }
    }
}
