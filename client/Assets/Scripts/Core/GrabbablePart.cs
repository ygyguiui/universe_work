using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace BuildItVR.Core
{
    /// <summary>
    /// 所有可抓取零件的基类。挂在零件预制体根节点，替代裸的 XRGrabInteractable。
    /// 只做两件事：携带定义、抓取时给手柄一个短震动。业务判定全部交给 PartSocket。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class GrabbablePart : XRGrabInteractable
    {
        [Header("零件数据")]
        [SerializeField] private PartDefinition definition;

        [Header("手感")]
        [SerializeField] private bool hapticOnGrab = true;
        [SerializeField, Range(0f, 1f)] private float hapticAmplitude = 0.5f;
        [SerializeField, Range(0f, 1f)] private float hapticDuration = 0.08f;

        public PartDefinition Definition => definition;

        /// <summary>没有配置 PartDefinition 时退化为物体名，方便早期灰盒测试</summary>
        public string PartId => definition != null ? definition.partId : name;

        /// <summary>是否已经装进某个插槽</summary>
        public bool IsInstalled { get; internal set; }

        protected override void Awake()
        {
            base.Awake();
            selectEntered.AddListener(HandleSelectEntered);
        }

        private void HandleSelectEntered(SelectEnterEventArgs args)
        {
            if (!hapticOnGrab) return;

            // XRI 2.6 的 XRBaseControllerInteractor.SendHapticImpulse 只有 (amplitude, duration) 两个参数；
            // 带 channel 的三参版本在 XRBaseController 上，不是交互器上。
            if (args.interactorObject is XRBaseControllerInteractor controller)
                controller.SendHapticImpulse(hapticAmplitude, hapticDuration);
        }
    }
}
