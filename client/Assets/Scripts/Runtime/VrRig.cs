using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace Starforge
{
    /// <summary>
    /// PICO / OpenXR headset driver that sits on top of the existing first-person game logic.
    /// When an XR device becomes active it takes over the camera (6DoF head tracking), spawns controller-tracked
    /// prosthetic hands, maps the PICO controllers to the same primary / rotate / hint / companion actions as the
    /// desktop mouse &amp; keyboard, drives smooth locomotion with the left stick + snap turn with the right stick,
    /// and converts the screen-space HUD into a camera-following world-space panel.
    /// Desktop mode is untouched when no headset is active.
    /// </summary>
    public class VrRig : MonoBehaviour
    {
        private CyberForgeApp app;
        private Camera cam;
        private PlayerController player;
        private FirstPersonHands desktopHands;
        private ScrewdriverCarry screwdriverCarry;

        private InputDevice headDevice;
        private InputDevice leftDevice;
        private InputDevice rightDevice;

        private Transform rightHandRoot;
        private Transform leftHandRoot;
        private HandModel rightModel;
        private HandModel leftModel;
        private Transform hudRoot;
        private Canvas hudCanvas;

        private bool vrActive;
        private float checkTimer;
        private float snapYaw;
        private bool snapLatch;
        private bool prevTrigger;
        private bool prevGrip;
        private bool prevPrimary;
        private bool prevSecondary;
        private bool prevLeftSecondary;
        private float pickupGuardUntil;

        // Tunables for the PICO Neo 3 controllers.
        private const float MoveSpeed = 2.2f;
        private const float SnapAngle = 30f;
        private const float HudDistance = 1.85f;
        private const float HudWorldScale = 0.00105f;

        // PICO Neo 3 (XR2) render profile: keep the desktop look on PC, but cut the mobile GPU/CPU load in VR.
        private const int VrPixelLightCount = 2;
        private const int VrMsaa = 2;
        private const int VrTargetFrameRate = 72;
        private const float VrEyeResolutionScale = 0.85f;

        public bool IsVrActive { get { return vrActive; } }

        public void Initialize(CyberForgeApp application, Camera camera, PlayerController controller, FirstPersonHands hands, ScrewdriverCarry carry)
        {
            app = application;
            cam = camera;
            player = controller;
            desktopHands = hands;
            screwdriverCarry = carry;
        }

        private void Update()
        {
            if (vrActive || app == null || cam == null) return;
            checkTimer -= Time.unscaledDeltaTime;
            if (checkTimer > 0f) return;
            checkTimer = 0.4f;
            if (XRSettings.isDeviceActive) EnterVr();
        }

        private void EnterVr()
        {
            vrActive = true;
            if (player != null) player.vrMode = true;
            if (desktopHands != null) desktopHands.SetVisible(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            snapYaw = player != null ? player.yaw : 0f;
            if (player != null) player.yaw = 0f;
            ApplyVrRenderProfile();
            SpawnHands();
            if (screwdriverCarry != null) screwdriverCarry.AttachToVrHand(rightHandRoot);
            SetupWorldSpaceHud();
            Debug.Log("[VrRig] XR headset detected (" + XRSettings.loadedDeviceName + ") — VR mode active.");
        }

        /// <summary>
        /// Standalone VR rubber band: drops the desktop scene from 12 pixel lights + soft shadows + HDR + full-screen
        /// bloom to a mobile-friendly forward setup that fits PICO Neo 3's XR2 at 72 Hz.
        /// </summary>
        private void ApplyVrRenderProfile()
        {
            QualitySettings.pixelLightCount = VrPixelLightCount;
            QualitySettings.shadows = ShadowQuality.Disable;
            QualitySettings.shadowDistance = 0f;
            QualitySettings.antiAliasing = VrMsaa;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
            QualitySettings.realtimeReflectionProbes = false;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = VrTargetFrameRate;
            if (cam != null)
            {
                cam.allowHDR = false;
                cam.allowMSAA = true;
                CyberBloom bloom = cam.GetComponent<CyberBloom>();
                if (bloom != null) bloom.enabled = false;
            }
            XRSettings.eyeTextureResolutionScale = VrEyeResolutionScale;
            XRSettings.useOcclusionMesh = true;
        }

        private void SpawnHands()
        {
            GameObject prefab = Resources.Load<GameObject>("Hands/ProstheticArm");
            if (prefab == null)
            {
                Debug.LogWarning("STARFORGE: Resources/Hands/ProstheticArm.prefab missing — run STARFORGE > QA > Build Hand Prefab.");
                return;
            }
            GameObject rightGo = Instantiate(prefab, transform);
            rightGo.name = "VR Hand // R";
            rightHandRoot = rightGo.transform;
            rightModel = rightGo.GetComponent<HandModel>();
            GameObject leftGo = Instantiate(prefab, transform);
            leftGo.name = "VR Hand // L";
            leftHandRoot = leftGo.transform;
            leftModel = leftGo.GetComponent<HandModel>();
            leftHandRoot.localScale = new Vector3(-1f, 1f, 1f);
            if (rightModel != null) rightModel.SetGrip(0.15f);
            if (leftModel != null) leftModel.SetGrip(0.15f);
        }

        private void SetupWorldSpaceHud()
        {
            Canvas[] canvases = app.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i].isRootCanvas && canvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    hudCanvas = canvases[i];
                    break;
                }
            }
            if (hudCanvas == null) return;
            var hudGo = new GameObject("VR HUD Anchor");
            hudGo.transform.SetParent(transform, false);
            hudRoot = hudGo.transform;
            hudCanvas.transform.SetParent(hudRoot, false);
            hudCanvas.renderMode = RenderMode.WorldSpace;
            hudCanvas.worldCamera = cam;
            RectTransform rt = hudCanvas.GetComponent<RectTransform>();
            rt.anchoredPosition = Vector2.zero;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one * HudWorldScale;
            rt.sizeDelta = new Vector2(1920f, 1080f);
            CanvasScaler scaler = hudCanvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1f;
            }
        }

        private static bool Feature(InputDevice device, InputFeatureUsage<bool> usage)
        {
            bool value;
            return device.isValid && device.TryGetFeatureValue(usage, out value) && value;
        }

        private void LateUpdate()
        {
            if (!vrActive) return;
            headDevice = Refresh(headDevice, XRNode.Head);
            leftDevice = Refresh(leftDevice, XRNode.LeftHand);
            rightDevice = Refresh(rightDevice, XRNode.RightHand);

            Vector3 origin = player != null ? player.transform.position : transform.position;
            Quaternion originRot = Quaternion.Euler(0f, snapYaw, 0f);

            // Head tracking drives the main camera (position relative to the tracking-space floor origin).
            Vector3 headPos = Vector3.zero;
            Quaternion headRot = Quaternion.identity;
            if (headDevice.isValid)
            {
                headDevice.TryGetFeatureValue(CommonUsages.devicePosition, out headPos);
                if (!headDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out headRot)) headRot = Quaternion.identity;
            }
            else
            {
                headPos = new Vector3(0f, 1.62f, 0f);
            }
            cam.transform.position = origin + originRot * headPos;
            cam.transform.rotation = originRot * headRot;
            // Head gaze drives the same soft-target scan as the desktop reticle, so VR can also focus shops,
            // sub-action anchors, cables and the power key.
            if (player != null) player.RefreshFocusForVr();

            UpdateHandPose(rightHandRoot, rightModel, rightDevice, origin, originRot, false);
            UpdateHandPose(leftHandRoot, leftModel, leftDevice, origin, originRot, true);
            UpdateLocomotion();
            UpdateActions();
            UpdateHud();
        }

        private static InputDevice Refresh(InputDevice device, XRNode node)
        {
            if (device.isValid) return device;
            return InputDevices.GetDeviceAtXRNode(node);
        }

        private void UpdateHandPose(Transform handRoot, HandModel model, InputDevice device, Vector3 origin, Quaternion originRot, bool left)
        {
            if (handRoot == null) return;
            bool tracked = device.isValid;
            if (handRoot.gameObject.activeSelf != tracked) handRoot.gameObject.SetActive(tracked);
            if (!tracked) return;
            Vector3 pos;
            Quaternion rot;
            if (!device.TryGetFeatureValue(CommonUsages.devicePosition, out pos)) pos = Vector3.zero;
            if (!device.TryGetFeatureValue(CommonUsages.deviceRotation, out rot)) rot = Quaternion.identity;
            Vector3 worldPos = origin + originRot * pos;
            Quaternion worldRot = originRot * rot;
            // Controller +Z is the pointing direction; the arm model's fingers extend along -Z, so yaw it 180°.
            Quaternion handRot = worldRot * Quaternion.Euler(0f, 180f, 0f);
            Vector3 wristOffset = handRot * Vector3.Scale(model != null ? model.wristRestLocal : new Vector3(0f, 0f, -0.385f), new Vector3(left ? -1f : 1f, 1f, 1f));
            handRoot.position = worldPos - wristOffset;
            handRoot.rotation = handRot;
            if (model != null)
            {
                float grip = Feature(device, CommonUsages.gripButton) || (app != null && app.IsCarryingPart) ? 1f : 0.15f;
                model.SetGrip(grip);
            }
        }

        private void UpdateLocomotion()
        {
            if (player == null) return;
            Vector2 move = Vector2.zero;
            leftDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out move);
            if (leftDevice.isValid && move.sqrMagnitude > 0.02f && app.PlayerInputEnabled)
            {
                Vector3 fwd = cam.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.0001f) fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Vector3 planar = (fwd * move.y + right * move.x) * (MoveSpeed * Time.deltaTime);
                CharacterController cc = player.controller;
                if (cc != null && cc.enabled) cc.Move(planar);
                else player.transform.position += planar;
            }
            // Right stick: snap turn.
            Vector2 turn = Vector2.zero;
            rightDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out turn);
            if (rightDevice.isValid)
            {
                if (Mathf.Abs(turn.x) > 0.7f)
                {
                    if (!snapLatch)
                    {
                        snapLatch = true;
                        snapYaw += Mathf.Sign(turn.x) * SnapAngle;
                    }
                }
                else if (Mathf.Abs(turn.x) < 0.3f)
                {
                    snapLatch = false;
                }
            }
        }

        private void UpdateActions()
        {
            if (app == null) return;
            bool trigger = Feature(rightDevice, CommonUsages.triggerButton) || Feature(leftDevice, CommonUsages.triggerButton);
            bool grip = Feature(rightDevice, CommonUsages.gripButton);
            bool primary = Feature(rightDevice, CommonUsages.primaryButton);
            bool secondary = Feature(leftDevice, CommonUsages.primaryButton);
            bool leftSecondary = Feature(leftDevice, CommonUsages.secondaryButton);

            app.SetVrPrimaryHeld(app.PlayerInputEnabled && trigger);
            if (app.PlayerInputEnabled)
            {
                // Trigger = click / E (pick up, seat part, start a hold-to-operate sub-action or push a plug in).
                if (trigger && !prevTrigger && Time.unscaledTime >= pickupGuardUntil)
                    app.HandlePrimaryInput();
                // Right grip or A: rotate the carried part 90° (same as the R key).
                if ((grip && !prevGrip) || (primary && !prevPrimary))
                {
                    if (app.IsCarryingPart && app.Drag != null) app.Drag.QaRotateHeld(90f);
                    else if (primary && !prevPrimary) app.HandlePrimaryInput();
                }
                // X = principle hint (H), Y = call companion (C).
                if (secondary && !prevSecondary) app.RequestHint();
                if (leftSecondary && !prevLeftSecondary) app.CallCompanion();
                if (trigger) pickupGuardUntil = Time.unscaledTime + 0.12f;
            }
            if (!vrActive) app.SetVrPrimaryHeld(false);
            prevTrigger = trigger;
            prevGrip = grip;
            prevPrimary = primary;
            prevSecondary = secondary;
            prevLeftSecondary = leftSecondary;
        }

        private void UpdateHud()
        {
            if (hudRoot == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 pos = cam.transform.position + fwd * HudDistance + Vector3.down * 0.04f;
            hudRoot.position = pos;
            hudRoot.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(10f, 0f, 0f);
        }
    }
}
