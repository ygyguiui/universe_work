using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuildItVR.Core
{
    /// <summary>
    /// 8 步装机状态机。纯逻辑，不依赖 XRI，也不依赖网络。
    /// 由 PartSocket 调用 ReportPartPlaced，由 HUD 订阅事件刷新界面。
    ///
    /// 设计要点：所有判定都在这里做，AI 只负责解释结果（PRD §9.1）。
    /// </summary>
    public class AssemblyFlowController : MonoBehaviour
    {
        [Header("步骤（按 stepIndex 顺序拖入）")]
        [SerializeField] private StepDefinition[] steps = new StepDefinition[0];

        [Header("调试")]
        [Tooltip("开：允许跳步安装（方便单独测某一步）；关：严格按顺序")]
        [SerializeField] private bool allowOutOfOrder;

        /// <summary>步骤切换时触发：新步骤序号、定义</summary>
        public event Action<int, StepDefinition> StepChanged;

        /// <summary>错误发生时触发：错误类型、零件 ID、一句话说明</summary>
        public event Action<string, string, string> PartRejected;

        /// <summary>全部 8 步完成</summary>
        public event Action AllStepsCompleted;

        private readonly HashSet<string> placedParts = new HashSet<string>();

        public int CurrentIndex { get; private set; } = -1;
        public int TotalSteps => steps != null ? steps.Length : 0;
        public bool IsFinished { get; private set; }

        public StepDefinition Current
        {
            get
            {
                if (steps == null || CurrentIndex < 0 || CurrentIndex >= steps.Length) return null;
                return steps[CurrentIndex];
            }
        }

        public IReadOnlyCollection<string> PlacedParts => placedParts;

        private void Start()
        {
            if (TotalSteps == 0)
            {
                Debug.LogWarning("[AssemblyFlow] 没有配置任何 StepDefinition，状态机不会启动");
                return;
            }
            GoToStep(0);
        }

        // ───────────────────────── 对外接口 ─────────────────────────

        /// <summary>
        /// 零件装入插槽后由 PartSocket 调用。
        /// </summary>
        /// <param name="partId">零件 ID</param>
        /// <param name="correct">插槽类型与方向是否都正确</param>
        /// <returns>true 表示被接受</returns>
        public bool ReportPartPlaced(string partId, bool correct)
        {
            if (IsFinished) return false;

            if (!correct)
            {
                PartRejected?.Invoke("wrong_placement", partId, Current != null ? Current.errorTip : "这个装法不对，拆下来重装。");
                return false;
            }

            StepDefinition step = Current;
            if (step == null) return false;

            if (!step.Requires(partId))
            {
                // 零件本身没问题，但不是这一步该装的 → 顺序错
                if (!allowOutOfOrder)
                {
                    PartRejected?.Invoke("wrong_order", partId,
                        $"这一步应该装「{step.title}」，先把这个放回去。");
                    return false;
                }
            }

            placedParts.Add(partId);
            TryAdvance();
            return true;
        }

        /// <summary>零件被拆下（挑战模式允许返工）</summary>
        public void ReportPartRemoved(string partId)
        {
            placedParts.Remove(partId);
            IsFinished = false;
        }

        /// <summary>当前步骤的依赖是否已满足（散热器不能先于 CPU 装）</summary>
        public bool IsPrerequisiteSatisfied(StepDefinition step)
        {
            if (step == null || step.prerequisitePartIds == null) return true;
            for (int i = 0; i < step.prerequisitePartIds.Length; i++)
                if (!placedParts.Contains(step.prerequisitePartIds[i])) return false;
            return true;
        }

        /// <summary>某零件的类型是否属于当前步骤</summary>
        public bool IsCurrentStepPart(string partId)
        {
            return Current != null && Current.Requires(partId);
        }

        public string[] GetInstalledPartIds()
        {
            var list = new string[placedParts.Count];
            placedParts.CopyTo(list);
            return list;
        }

        /// <summary>重新开始（结算页"再玩一次"）</summary>
        public void ResetFlow()
        {
            placedParts.Clear();
            IsFinished = false;
            CurrentIndex = -1;
            if (TotalSteps > 0) GoToStep(0);
        }

        // ───────────────────────── 内部 ─────────────────────────

        private void TryAdvance()
        {
            StepDefinition step = Current;
            if (step == null) return;

            if (step.requiredPartIds != null)
            {
                for (int i = 0; i < step.requiredPartIds.Length; i++)
                    if (!placedParts.Contains(step.requiredPartIds[i])) return;
            }

            int next = CurrentIndex + 1;
            if (next >= TotalSteps)
            {
                IsFinished = true;
                AllStepsCompleted?.Invoke();
                return;
            }

            GoToStep(next);
        }

        private void GoToStep(int index)
        {
            CurrentIndex = index;
            StepChanged?.Invoke(index, Current);
        }
    }
}
