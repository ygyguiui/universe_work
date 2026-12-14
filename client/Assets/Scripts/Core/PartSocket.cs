using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace BuildItVR.Core
{
    /// <summary>
    /// 装机插槽。直接继承 XRSocketInteractor，替换场景里挂的裸 XRSocketInteractor。
    ///
    /// 三件事：
    ///   1. 类型校验：只有 socketTag 匹配的零件才能吸附（在 CanSelect 阶段，吸不上就没有弹回的抖动）
    ///   2. 方向校验：算出零件相对插槽的当前朝向，超容差就拒绝
    ///   3. 成功后通知状态机：调用 AssemblyFlowController.ReportPartPlaced
    ///
    /// ⚠️ CanSelect 每帧会被调用多次，**绝不能在里面弹 UI 或播音效**。
    /// 拒绝原因只在 Console 里节流打印（每 2 秒一次），正式错误提示由 PartRejected 事件负责。
    /// </summary>
    public class PartSocket : XRSocketInteractor
    {
        [Header("插槽身份")]
        [Tooltip("与 PartDefinition.socketTag 一致，如 socket_cpu。留空则接受任何零件（仅灰盒调试用）")]
        public string socketTag;

        [Header("校验")]
        [Tooltip("开：检查零件朝向是否正确。CPU / 内存这类有方向的零件必须开")]
        public bool checkOrientation = true;

        [Header("联动")]
        [Tooltip("拖入场景里的 AssemblyFlowController。留空则只做吸附，不推进步骤")]
        [SerializeField] private AssemblyFlowController flow;

        /// <summary>吸附成功：partId</summary>
        public event System.Action<string> PartInstalled;

        private float lastRejectLog;

        public override bool CanSelect(IXRSelectInteractable interactable)
        {
            if (!base.CanSelect(interactable)) return false;

            var part = interactable as GrabbablePart;
            if (part == null) return false;                 // 不是我们的零件，不收

            string reason = RejectReason(part);
            if (reason == null) return true;

            // 节流打印，避免每帧刷屏
            if (Time.time - lastRejectLog > 2f)
            {
                Debug.Log($"[PartSocket {socketTag}] 拒绝 {part.PartId}：{reason}");
                lastRejectLog = Time.time;
            }
            return false;
        }

        /// <summary>返回拒绝原因，null 表示通过。CanSelect 与 OnSelectEntered 共用。</summary>
        private string RejectReason(GrabbablePart part)
        {
            // 类型校验：灰盒阶段零件可能还没挂 PartDefinition，用名字兜底
            if (!string.IsNullOrEmpty(socketTag))
            {
                var def = part.Definition;
                if (def != null)
                {
                    if (!def.FitsSocket(socketTag)) return "类型不符（socketTag 不匹配）";
                }
                else if (!part.PartId.Contains(socketTag))
                {
                    return "类型不符（零件名不含 socketTag）";
                }
            }

            // 方向校验：此时零件还没被 socket 摆正，读到的是玩家放入的真实朝向
            if (checkOrientation && part.Definition != null)
            {
                var def = part.Definition;
                Quaternion expected = Quaternion.Euler(def.correctLocalEuler);
                Quaternion actual = Quaternion.Inverse(transform.rotation) * part.transform.rotation;
                float angle = Quaternion.Angle(expected, actual);
                if (angle > def.angleTolerance)
                    return $"方向偏了 {angle:0}°（容差 {def.angleTolerance:0}°）";
            }

            return null;
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);   // 保留 XRI 的 socket snapping

            var part = args.interactableObject as GrabbablePart;
            if (part == null) return;

            // 双保险：CanSelect 已过滤过，这里再算一次防止配置在运行中变化
            string reason = RejectReason(part);
            if (reason != null)
            {
                if (interactionManager != null)
                    interactionManager.SelectExit(this, args.interactableObject);
                Debug.LogWarning($"[PartSocket {socketTag}] 已吸附但复核失败：{reason}");
                return;
            }

            part.IsInstalled = true;
            PartInstalled?.Invoke(part.PartId);

            // 通知状态机；被拒绝（如顺序错）时弹回
            bool accepted = flow == null || flow.ReportPartPlaced(part.PartId, true);
            if (!accepted && flow != null)
            {
                if (interactionManager != null)
                    interactionManager.SelectExit(this, args.interactableObject);
                part.IsInstalled = false;
            }
        }
    }
}
