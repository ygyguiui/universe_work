using UnityEngine;

namespace Starforge
{
    /// <summary>
    /// Once the player picks up the Phillips screwdriver from the parts bench it rides in the right hand: resting at
    /// the lower right while walking, pointing at the next screw when the reticle is on a screw anchor, and twisting /
    /// pushing while the screw is being driven in. VR re-parents it to the tracked right controller.
    /// </summary>
    public class ScrewdriverCarry : MonoBehaviour
    {
        private CyberForgeApp app;
        private Camera cam;
        private Transform tool;
        private Transform vrHand;
        private bool vrMode;
        private bool promptShown;

        private static readonly Vector3 DesktopGrip = new Vector3(0.178f, -0.132f, 0.475f);
        // Hand-root local grip point. The prosthetic arm root sits at the ELBOW end of the rig (its wrist is at local
        // z = -0.385 and the fingers reach to about -0.55), so a tool has to be addressed in palm space, around
        // z = -0.452. Placing it next to the root origin put the screwdriver ~0.43 m behind the controller.
        private static readonly Vector3 VrGrip = new Vector3(0.010f, 0.0f, -0.452f);
        // How far along the pointing axis the handle origin sits ahead of the palm so the fist closes around the grip.
        private const float VrGripForward = 0.035f;

        public bool HasTool { get { return tool != null; } }

        public void Initialize(CyberForgeApp application, Camera camera)
        {
            app = application;
            cam = camera;
        }

        public void Equip(Transform prop)
        {
            if (prop == null) return;
            tool = prop;
            if (vrMode && vrHand != null)
            {
                tool.SetParent(vrHand, false);
                tool.localPosition = VrGrip;
                tool.localRotation = Quaternion.identity;
            }
            else if (cam != null)
            {
                tool.SetParent(cam.transform, false);
                tool.localPosition = DesktopGrip;
                tool.localRotation = Quaternion.identity;
            }
            tool.gameObject.SetActive(true);
        }

        public Transform Unequip()
        {
            Transform prop = tool;
            tool = null;
            return prop;
        }

        public void AttachToVrHand(Transform handRoot)
        {
            vrMode = true;
            vrHand = handRoot;
            if (tool != null && handRoot != null)
            {
                tool.SetParent(handRoot, false);
                tool.localPosition = VrGrip;
                tool.localRotation = Quaternion.identity;
            }
        }

        private static bool IsScrewAnchor(Interactable focus)
        {
            if (focus == null || focus.kind != InteractionKind.SubAction) return false;
            SubActionDef expected = AssemblyActions.Expected(focus.category, focus.actionKey);
            return expected != null && expected.kind == SubActionKind.Screw;
        }

        private void LateUpdate()
        {
            if (tool == null)
            {
                if (promptShown && app != null)
                {
                    app.SetScrewdriverPrompt(false, false);
                    promptShown = false;
                }
                return;
            }
            bool show = app != null && app.HasScrewdriver && app.PlayerInputEnabled && !GameState.Powered;
            if (tool.gameObject.activeSelf != show) tool.gameObject.SetActive(show);
            if (!show)
            {
                if (promptShown && app != null)
                {
                    app.SetScrewdriverPrompt(false, false);
                    promptShown = false;
                }
                return;
            }

            float phase = Time.unscaledTime * 15f;
            float twist = app.HoldActive ? Mathf.Sin(phase) * 18f : 0f;
            float push = app.HoldActive ? Mathf.Sin(phase) * 0.006f : 0f;
            Interactable focus = app.FocusTarget;
            bool aimed = app.HoldActive || IsScrewAnchor(focus);
            if (!app.IsCarryingPart)
            {
                app.SetScrewdriverPrompt(true, aimed);
                promptShown = true;
            }
            else if (promptShown)
            {
                app.SetScrewdriverPrompt(false, false);
                promptShown = false;
            }

            if (!vrMode)
            {
                if (cam == null) return;
                float bob = Mathf.Sin((Time.unscaledTime + 1.3f) * 1.7f) * 0.003f;
                Vector3 gripWorld = cam.transform.TransformPoint(DesktopGrip + new Vector3(0f, bob, 0f));
                Vector3 restAim = (cam.transform.forward + cam.transform.up * 0.16f - cam.transform.right * 0.16f).normalized;
                Vector3 aim = aimed && focus != null ? focus.transform.position - gripWorld : restAim;
                if (aim.sqrMagnitude < 1e-5f) aim = restAim;
                aim.Normalize();
                tool.position = gripWorld + aim * push;
                tool.rotation = Quaternion.LookRotation(aim, cam.transform.up) * Quaternion.Euler(0f, 0f, twist);
            }
            else
            {
                if (vrHand == null) return;
                Vector3 gripWorld = vrHand.TransformPoint(VrGrip);
                // The arm root is yawed 180° (hand fingers follow controller +Z), so the pointing axis is -forward.
                Vector3 pointAxis = -vrHand.forward;
                Vector3 aim = aimed && focus != null ? focus.FocusPoint - gripWorld : pointAxis;
                if (aim.sqrMagnitude < 1e-5f) aim = pointAxis;
                aim.Normalize();
                Vector3 up = cam != null ? cam.transform.up : Vector3.up;
                tool.position = gripWorld + aim * (VrGripForward + push);
                tool.rotation = Quaternion.LookRotation(aim, up) * Quaternion.Euler(0f, 0f, twist);
            }
        }
    }
}
