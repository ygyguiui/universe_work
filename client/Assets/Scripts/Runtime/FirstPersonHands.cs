using UnityEngine;

namespace Starforge
{
    /// <summary>
    /// Shows the player's robotic prosthetic arms in view: a right arm on the lower right and a mirrored left arm on the
    /// lower left. Hands stay open while walking, curl into a grip while carrying a part or panel and half-close when the
    /// reticle rests on a hands-on sub-action anchor. The same HandModel prefab is meant to be re-parented to VR
    /// controller anchors once XR is wired up.
    /// </summary>
    public class FirstPersonHands : MonoBehaviour
    {
        // Anchor-relative placement constants: wrist targets are in camera-local metres, arms end before the upper arm.
        private CyberForgeApp app;
        private Camera cam;
        private HandModel rightHand;
        private HandModel leftHand;
        private float grip;
        private float swaySeed;

        private const float GripBlendSpeed = 10f;
        // Held in front of the chest like a pair of VR controllers: parallel, slightly inward, fingers visible.
        private static readonly Vector3 RightWristLocal = new Vector3(0.20f, -0.165f, 0.44f);
        private static readonly Vector3 LeftWristLocal = new Vector3(-0.20f, -0.165f, 0.44f);
        private static readonly Vector3 RightEuler = new Vector3(22f, 160f, 160f);
        private static readonly Vector3 LeftEuler = new Vector3(22f, -160f, -160f);
        /// <summary>Relaxed idle curl so the hands read as resting rather than splayed claws.</summary>
        private const float IdleCurl = 0.15f;

        public bool HasHands { get { return rightHand != null; } }
        public HandModel RightHand { get { return rightHand; } }
        public HandModel LeftHand { get { return leftHand; } }
        private bool desktopHidden;

        /// <summary>VR takes over the hands (controller-tracked); hide the desktop screen-space arms.</summary>
        public void SetVisible(bool visible)
        {
            desktopHidden = !visible;
            if (rightHand != null) rightHand.gameObject.SetActive(visible);
            if (leftHand != null) leftHand.gameObject.SetActive(visible);
        }

        public void Initialize(CyberForgeApp application, Camera camera)
        {
            app = application;
            cam = camera;
            swaySeed = Random.value * 6f;
            if (cam == null) return;
            GameObject prefab = Resources.Load<GameObject>("Hands/ProstheticArm");
            if (prefab == null)
            {
                Debug.LogWarning("STARFORGE: Resources/Hands/ProstheticArm.prefab missing — run STARFORGE > QA > Build Hand Prefab.");
                return;
            }
            rightHand = Spawn(prefab, "First Person Hand // R", RightWristLocal, RightEuler, false);
            leftHand = Spawn(prefab, "First Person Hand // L", LeftWristLocal, LeftEuler, true);
        }

        private HandModel Spawn(GameObject prefab, string handName, Vector3 wristTarget, Vector3 euler, bool mirror)
        {
            GameObject go = Instantiate(prefab, cam.transform);
            go.name = handName;
            HandModel model = go.GetComponent<HandModel>();
            if (model == null)
            {
                Destroy(go);
                return null;
            }
            Quaternion rot = Quaternion.Euler(euler);
            Vector3 scale = new Vector3(mirror ? -1f : 1f, 1f, 1f);
            go.transform.localScale = scale;
            go.transform.localRotation = rot;
            Vector3 wristOffset = rot * Vector3.Scale(model.wristRestLocal, scale);
            go.transform.localPosition = wristTarget - wristOffset;
            model.SetGrip(0f);
            return model;
        }

        private void Update()
        {
            if (desktopHidden) return;
            if (app == null || cam == null || rightHand == null) return;
            bool show = app.PlayerInputEnabled && !GameState.Powered;
            if (rightHand.gameObject.activeSelf != show) rightHand.gameObject.SetActive(show);
            if (leftHand != null && leftHand.gameObject.activeSelf != show) leftHand.gameObject.SetActive(show);
            if (!show) return;

            bool working = app.HoldActive && app.FocusTarget != null &&
                (app.FocusTarget.kind == InteractionKind.SubAction || app.FocusTarget.kind == InteractionKind.CableAtx ||
                 app.FocusTarget.kind == InteractionKind.CableEps || app.FocusTarget.kind == InteractionKind.Power);
            float target = IdleCurl;
            if (app.IsCarryingPart || (app.Drag != null && app.Drag.IsCarryingPanel) || app.HasScrewdriver) target = 1f;
            else if (working) target = 0.88f;
            else if (app.FocusTarget != null && app.FocusTarget.kind == InteractionKind.SubAction) target = 0.55f;
            grip = Mathf.MoveTowards(grip, target, Time.unscaledDeltaTime * GripBlendSpeed);
            rightHand.SetGrip(grip);
            if (leftHand != null) leftHand.SetGrip(working ? Mathf.Max(grip * 0.85f, 0.72f) : grip * 0.85f);

            // Subtle breathing / carrying sway so the arms never look frozen.
            float t = Time.unscaledTime + swaySeed;
            float bob = Mathf.Sin(t * 1.7f) * 0.004f;
            // While holding a mechanical action the right wrist works back and forth like turning a driver / lever.
            float workPhase = Time.unscaledTime * 15f;
            float twist = working ? Mathf.Sin(workPhase) * 15f : 0f;
            float push = working ? Mathf.Sin(workPhase) * 0.007f : 0f;
            rightHand.transform.localRotation = Quaternion.Euler(RightEuler + new Vector3(0f, 0f, twist));
            if (leftHand != null) leftHand.transform.localRotation = Quaternion.Euler(LeftEuler);
            float reach = app.IsCarryingPart ? 0.035f : (working ? 0.018f + push : 0f);
            rightHand.transform.localPosition = RightWristLocal + new Vector3(0f, bob, -reach) - rightHand.transform.localRotation * Vector3.Scale(rightHand.wristRestLocal, new Vector3(1f, 1f, 1f));
            if (leftHand != null)
                leftHand.transform.localPosition = LeftWristLocal + new Vector3(0f, -bob, -reach) - leftHand.transform.localRotation * Vector3.Scale(leftHand.wristRestLocal, new Vector3(-1f, 1f, 1f));
        }
    }
}
