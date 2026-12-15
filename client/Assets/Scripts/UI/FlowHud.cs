using UnityEngine;
using UnityEngine.UI;
using BuildItVR.Core;

namespace BuildItVR.UI
{
    /// <summary>
    /// 最小 HUD：显示当前步骤标题 / 提示 / 最近一次错误。挂在世界空间 Canvas 上。
    /// </summary>
    public class FlowHud : MonoBehaviour
    {
        [SerializeField] private AssemblyFlowController flow;
        [SerializeField] private Text titleText;
        [SerializeField] private Text hintText;
        [SerializeField] private Text messageText;

        private void OnEnable()
        {
            if (flow == null) return;
            flow.StepChanged += OnStepChanged;
            flow.PartRejected += OnPartRejected;
            flow.AllStepsCompleted += OnAllCompleted;
        }

        private void OnDisable()
        {
            if (flow == null) return;
            flow.StepChanged -= OnStepChanged;
            flow.PartRejected -= OnPartRejected;
            flow.AllStepsCompleted -= OnAllCompleted;
        }

        private void Start()
        {
            if (flow != null && flow.CurrentIndex >= 0)
                OnStepChanged(flow.CurrentIndex, flow.Current);
        }

        private void OnStepChanged(int index, StepDefinition step)
        {
            if (titleText != null)
                titleText.text = step != null ? "步骤 " + (index + 1) + "/" + flow.TotalSteps + "：" + step.title : "已完成";
            if (hintText != null)
                hintText.text = step != null ? step.hint : "全部零件安装完成！";
            if (messageText != null)
                messageText.text = "";
        }

        private void OnPartRejected(string errorType, string partId, string message)
        {
            if (messageText != null)
                messageText.text = "X " + message;
        }

        private void OnAllCompleted()
        {
            if (titleText != null) titleText.text = "装机完成";
            if (hintText != null) hintText.text = "全部步骤完成！";
            if (messageText != null) messageText.text = "";
        }
    }
}
