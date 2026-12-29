using UnityEngine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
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
        private Transform chatAnchor;
        private Canvas chatCanvas;
        private Canvas voiceBubbleCanvas;

        // Controller ray pointer used to click world-space UI (chat panel, quick questions, shop, result).
        private Transform vrPointerLine;
        private Transform vrPointerDot;
        private Renderer vrPointerLineRenderer;
        private Renderer vrPointerDotRenderer;
        private Material vrPointerMat;
        private Material vrPointerHoverMat;
        private Material vrPointerFocusMat;
        private GameObject hoveredUi;
        private Vector3 pointerWorldHit;
        private readonly List<RaycastResult> uiRaycastBuffer = new List<RaycastResult>();

        // Last tracked controller poses in world space (origin + snap yaw * tracking-space pose).
        private Vector3 rightControllerPos;
        private Quaternion rightControllerRot = Quaternion.identity;
        private bool rightControllerTracked;
        private Vector3 leftControllerPos;
        private Quaternion leftControllerRot = Quaternion.identity;
        private bool leftControllerTracked;

        private bool vrActive;
        private float checkTimer;
        private float snapYaw;
        private bool snapLatch;
        private bool prevTrigger;
        private bool prevGrip;
        private bool prevPrimary;
        private bool prevSecondary;
        private bool prevLeftSecondary;
        private bool prevRightSecondary;
        private float pickupGuardUntil;
        // VR counterpart of desktop F2: hold the left grip for one second to restart the demo.
        private float leftGripHoldStart = -1f;
        private bool restartWarned;
        private bool restartFired;
        private const float VrRestartHoldSeconds = 1.0f;
        private const float VrRestartWarnSeconds = 0.35f;

        // Tunables for the PICO Neo 3 controllers.
        private const float MoveSpeed = 2.2f;
        private const float SnapAngle = 30f;
        private const float HudDistance = 1.62f;
        // The HUD canvas is laid out on a 1600x900 design grid (not 1920x1080) so every card and label is ~20% larger
        // and each canvas pixel maps to far more eye pixels: text reads crisp instead of being minified 2:1.
        private const float HudWorldScale = 0.00115f;
        private const float HudDesignW = 1600f;
        private const float HudDesignH = 900f;
        // Chat panel: 1000 px wide canvas -> 0.52 m (≈0.5 m × 0.35 m body).
        private const float ChatWorldScale = 0.00052f;
        private const float ChatCanvasW = 1000f;
        private const float ChatCanvasH = 990f;
        // Display-only speech bubble next to Miibot: ~0.45 m wide at 660 px design width.
        private const float VoiceBubbleWorldScale = 0.00068f;
        private const float VoiceBubbleW = 660f;
        private const float PointerMaxDistance = 2.6f;

        // PICO Neo 3 (XR2) render profile: keep the desktop look on PC, but cut the mobile GPU/CPU load in VR.
        private const int VrPixelLightCount = 2;
        private const int VrMsaa = 2;
        private const int VrTargetFrameRate = 72;
        private const float VrEyeResolutionScale = 0.88f;

        public bool IsVrActive { get { return vrActive; } }

        /// <summary>Right controller world pose (position + pointing rotation). False when VR is off or the controller is not tracked.</summary>
        public bool TryGetHandPose(out Vector3 position, out Quaternion rotation)
        {
            if (!vrActive || !rightControllerTracked)
            {
                position = Vector3.zero;
                rotation = Quaternion.identity;
                return false;
            }
            position = rightControllerPos;
            rotation = rightControllerRot;
            return true;
        }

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
            SetupChatCanvas();
            CreateVrPointer();
            if (app != null && app.Ui != null) app.Ui.SetVrPresentation(true);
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
            // Mobile bandwidth saver: stream half-resolution world textures (staged parts / case / scenery). Hardware
            // geometry is untouched, and the HUD + UI are separate canvases so text stays crisp.
            QualitySettings.globalTextureMipmapLimit = 1;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = VrTargetFrameRate;
            if (cam != null)
            {
                cam.allowHDR = false;
                cam.allowMSAA = true;
                if (cam.farClipPlane > 45f) cam.farClipPlane = 45f;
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
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one * HudWorldScale;
            rt.sizeDelta = new Vector2(HudDesignW, HudDesignH);
            CanvasScaler scaler = hudCanvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1f;
            }
        }

        /// <summary>
        /// PRD FR-30: in VR the chat panel is its own 0.5×0.35 m world-space board floating on the player's left-hand
        /// side (roughly 0.4 m left, 0.5 m forward, tilted 15° up), instead of the desktop full-screen modal.
        /// </summary>
        private void SetupChatCanvas()
        {
            if (app == null || app.Ui == null || cam == null) return;
            chatCanvas = app.Ui.ChatCanvas;
            if (chatCanvas == null) return;
            var anchorGo = new GameObject("VR Chat Anchor");
            anchorGo.transform.SetParent(transform, false);
            chatAnchor = anchorGo.transform;
            chatCanvas.transform.SetParent(chatAnchor, false);
            chatCanvas.renderMode = RenderMode.WorldSpace;
            chatCanvas.worldCamera = cam;
            RectTransform rt = chatCanvas.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.localPosition = Vector3.zero;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one * ChatWorldScale;
            rt.sizeDelta = new Vector2(ChatCanvasW, ChatCanvasH);
            CanvasScaler scaler = chatCanvas.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1f;
            }

            // The non-modal speech bubble rides on the same anchor, slightly lower, beside the summoned Miibot.
            voiceBubbleCanvas = app.Ui.VoiceBubbleCanvas;
            if (voiceBubbleCanvas != null)
            {
                voiceBubbleCanvas.transform.SetParent(chatAnchor, false);
                voiceBubbleCanvas.renderMode = RenderMode.WorldSpace;
                voiceBubbleCanvas.worldCamera = cam;
                RectTransform vrt = voiceBubbleCanvas.GetComponent<RectTransform>();
                vrt.anchorMin = vrt.anchorMax = new Vector2(0.5f, 0.5f);
                vrt.pivot = new Vector2(0.5f, 0.5f);
                vrt.anchoredPosition = Vector2.zero;
                vrt.localPosition = new Vector3(0f, -0.06f, 0f);
                vrt.localRotation = Quaternion.identity;
                vrt.localScale = Vector3.one * VoiceBubbleWorldScale;
                vrt.sizeDelta = new Vector2(VoiceBubbleW, 240f);
                CanvasScaler vsc = voiceBubbleCanvas.GetComponent<CanvasScaler>();
                if (vsc != null)
                {
                    vsc.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                    vsc.scaleFactor = 1f;
                }
            }
        }

        private void UpdateChatPose()
        {
            if (chatAnchor == null || cam == null) return;
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            Quaternion yawRot = fwd.sqrMagnitude > 0.0004f
                ? Quaternion.LookRotation(fwd.normalized, Vector3.up)
                : Quaternion.Euler(0f, snapYaw, 0f);
            // Park the translucent chat panel on the lower-right beside the floating Miibot (which peeks above it),
            // keeping the centre of the view clear for assembly work. Pulled slightly toward the centre so the panel
            // sits comfortably inside the comfortable field of view instead of hugging the corner.
            Vector3 pos = cam.transform.position + yawRot * new Vector3(0.29f, -0.155f, 0.72f);
            chatAnchor.position = pos;
            // Canvas +Z points away from the viewer (same convention as the world-space HUD), tilted 15° upward.
            chatAnchor.rotation = Quaternion.LookRotation(pos - cam.transform.position, Vector3.up) * Quaternion.Euler(15f, 0f, 0f);
        }

        private void CreateVrPointer()
        {
            if (vrPointerLine != null || cam == null) return;
            vrPointerMat = Kit.Solid("vr_pointer", new Color(0.16f, 0.86f, 1f), 0.1f, 0.4f, new Color(0.16f, 0.86f, 1f), 1.8f);
            vrPointerHoverMat = Kit.Solid("vr_pointer_hover", new Color(1f, 0.62f, 0.30f), 0.1f, 0.4f, new Color(1f, 0.62f, 0.30f), 2.2f);
            vrPointerFocusMat = Kit.Solid("vr_pointer_focus", new Color(0.42f, 1f, 0.58f), 0.1f, 0.4f, new Color(0.42f, 1f, 0.58f), 2.2f);

            GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = "VR Pointer // Ray";
            line.layer = 5;
            Collider lineCol = line.GetComponent<Collider>();
            if (lineCol != null) Destroy(lineCol);
            vrPointerLine = line.transform;
            vrPointerLineRenderer = line.GetComponent<Renderer>();
            vrPointerLineRenderer.sharedMaterial = vrPointerMat;
            vrPointerLineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vrPointerLineRenderer.receiveShadows = false;

            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            dot.name = "VR Pointer // Dot";
            dot.layer = 5;
            Collider dotCol = dot.GetComponent<Collider>();
            if (dotCol != null) Destroy(dotCol);
            vrPointerDot = dot.transform;
            vrPointerDotRenderer = dot.GetComponent<Renderer>();
            vrPointerDotRenderer.sharedMaterial = vrPointerMat;
            vrPointerDotRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vrPointerDotRenderer.receiveShadows = false;

            vrPointerLine.gameObject.SetActive(false);
            vrPointerDot.gameObject.SetActive(false);
        }

        private bool TryGetPointerRay(out Ray ray)
        {
            if (rightControllerTracked)
            {
                // Controller +Z is the pointing axis (see UpdateHandPose).
                ray = new Ray(rightControllerPos, rightControllerRot * Vector3.forward);
                return true;
            }
            if (leftControllerTracked)
            {
                ray = new Ray(leftControllerPos, leftControllerRot * Vector3.forward);
                return true;
            }
            ray = default(Ray);
            return false;
        }

        private bool ProbeUiCanvas(Canvas canvas, Ray ray, out float distance, out Vector3 worldPoint, out GameObject handler)
        {
            distance = 0f;
            worldPoint = Vector3.zero;
            handler = null;
            if (canvas == null || cam == null || !canvas.gameObject.activeInHierarchy || canvas.renderMode != RenderMode.WorldSpace) return false;
            GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
            if (raycaster == null) return false;
            if (EventSystem.current == null) return false;
            Plane plane = new Plane(-canvas.transform.forward, canvas.transform.position);
            float enter;
            if (!plane.Raycast(ray, out enter) || enter <= 0.02f || enter > PointerMaxDistance) return false;
            Vector3 wp = ray.GetPoint(enter);
            Vector3 sp = cam.WorldToScreenPoint(wp);
            if (sp.z <= 0f) return false;
            PointerEventData ped = new PointerEventData(EventSystem.current) { position = sp };
            uiRaycastBuffer.Clear();
            raycaster.Raycast(ped, uiRaycastBuffer);
            for (int i = 0; i < uiRaycastBuffer.Count; i++)
            {
                GameObject go = uiRaycastBuffer[i].gameObject;
                if (go == null) continue;
                Button button = go.GetComponentInParent<Button>();
                if (button != null && button.IsInteractable() && button.gameObject.activeInHierarchy)
                {
                    handler = button.gameObject;
                    distance = enter;
                    worldPoint = wp;
                    return true;
                }
                InputField field = go.GetComponentInParent<InputField>();
                if (field != null && field.IsInteractable() && field.gameObject.activeInHierarchy)
                {
                    handler = field.gameObject;
                    distance = enter;
                    worldPoint = wp;
                    return true;
                }
            }
            return false;
        }

        private void UpdateVrPointer()
        {
            if (vrPointerLine == null || cam == null) return;
            Ray ray;
            if (!TryGetPointerRay(out ray))
            {
                hoveredUi = null;
                if (vrPointerLine.gameObject.activeSelf) vrPointerLine.gameObject.SetActive(false);
                if (vrPointerDot != null && vrPointerDot.gameObject.activeSelf) vrPointerDot.gameObject.SetActive(false);
                return;
            }
            hoveredUi = null;
            float bestDist = float.MaxValue;
            Vector3 bestPoint = ray.GetPoint(PointerMaxDistance);
            float dist; Vector3 point; GameObject handler;
            if (ProbeUiCanvas(hudCanvas, ray, out dist, out point, out handler) && dist < bestDist)
            {
                bestDist = dist; bestPoint = point; hoveredUi = handler;
            }
            GameUI gameUi = app != null ? app.Ui : null;
            if (gameUi != null && ProbeUiCanvas(gameUi.ChatCanvas, ray, out dist, out point, out handler) && dist < bestDist)
            {
                bestDist = dist; bestPoint = point; hoveredUi = handler;
            }
            // No UI under the ray: if the controller ray is resting on a world interactable (part, screw, cable,
            // power key, kiosk…) terminate the laser there so pointing feels locked on.
            bool worldFocus = false;
            if (hoveredUi == null && app != null && app.FocusTarget != null)
            {
                Vector3 fp = app.FocusTarget.FocusPoint;
                float fd = Vector3.Distance(ray.origin, fp);
                if (fd > 0.05f && fd <= PointerMaxDistance + 1.2f)
                {
                    bestPoint = fp;
                    worldFocus = true;
                }
            }
            pointerWorldHit = bestPoint;
            UpdatePointerVisual(ray.origin, bestPoint, hoveredUi != null ? 2 : (worldFocus ? 1 : 0));
        }

        private void UpdatePointerVisual(Vector3 from, Vector3 to, int state)
        {
            // state: 0 idle, 1 world target locked, 2 UI hover.
            if (vrPointerLine == null || vrPointerDot == null) return;
            if (!vrPointerLine.gameObject.activeSelf) vrPointerLine.gameObject.SetActive(true);
            if (!vrPointerDot.gameObject.activeSelf) vrPointerDot.gameObject.SetActive(true);
            Vector3 delta = to - from;
            float len = Mathf.Max(0.02f, delta.magnitude);
            vrPointerLine.position = from + delta * 0.5f;
            vrPointerLine.rotation = Quaternion.LookRotation(delta.sqrMagnitude > 1e-6f ? delta / len : Vector3.forward, Vector3.up);
            float width = state == 2 ? 0.006f : (state == 1 ? 0.005f : 0.0036f);
            vrPointerLine.localScale = new Vector3(width, width, len);
            vrPointerDot.position = to;
            vrPointerDot.localScale = Vector3.one * (state == 2 ? 0.026f : (state == 1 ? 0.022f : 0.014f));
            Material mat = state == 2 ? vrPointerHoverMat : (state == 1 ? vrPointerFocusMat : vrPointerMat);
            if (vrPointerLineRenderer != null) vrPointerLineRenderer.sharedMaterial = mat;
            if (vrPointerDotRenderer != null) vrPointerDotRenderer.sharedMaterial = mat;
        }

        private void PulsePointerHaptic(float amplitude, float duration)
        {
            InputDevice device = rightControllerTracked ? rightDevice : (leftControllerTracked ? leftDevice : default(InputDevice));
            if (!device.isValid) return;
            HapticCapabilities caps;
            if (device.TryGetHapticCapabilities(out caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0u, amplitude, duration);
        }

        private void ClickHoveredUi()
        {
            if (hoveredUi == null || cam == null || EventSystem.current == null) return;
            PointerEventData ped = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = cam.WorldToScreenPoint(pointerWorldHit)
            };
            ExecuteEvents.Execute(hoveredUi, ped, ExecuteEvents.pointerClickHandler);
            PulsePointerHaptic(0.35f, 0.045f);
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

            // Head tracking drives the main camera. Some runtimes report an eye-level origin (head y ≈ 0) while
            // PICO's floor origin reports head y ≈ 1.6 m; lift eye-level tracking into the rig so both work.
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
            float trackingLift = 0f;
            if (headDevice.isValid && headPos.y < 0.5f && headPos.y > -0.8f)
                trackingLift = player != null ? player.eyeHeight : 1.62f;
            Vector3 trackOffset = Vector3.up * trackingLift;
            cam.transform.position = origin + originRot * (headPos + trackOffset);
            cam.transform.rotation = originRot * headRot;

            UpdateHandPose(rightHandRoot, rightModel, rightDevice, origin, originRot, trackOffset, false);
            UpdateHandPose(leftHandRoot, leftModel, leftDevice, origin, originRot, trackOffset, true);

            // The hand controller's forward ray is the world soft target (shops, sub-actions, cables, power key);
            // head gaze stays as the fallback when neither controller is tracked.
            if (player != null)
            {
                Ray focusRay;
                if (TryGetPointerRay(out focusRay)) player.RefreshFocusForVr(focusRay.origin, focusRay.direction);
                else player.RefreshFocusForVr();
            }

            UpdateLocomotion();
            UpdateVrPointer();
            UpdateActions();
            UpdateHud();
            UpdateChatPose();
        }

        private static InputDevice Refresh(InputDevice device, XRNode node)
        {
            if (device.isValid) return device;
            return InputDevices.GetDeviceAtXRNode(node);
        }

        /// <summary>Button flag with an analog fallback: some controller firmwares only fully populate trigger/grip axes.</summary>
        private static bool Pressed(InputDevice device, InputFeatureUsage<bool> button, InputFeatureUsage<float> axis)
        {
            if (!device.isValid) return false;
            bool down;
            if (device.TryGetFeatureValue(button, out down) && down) return true;
            float value;
            return device.TryGetFeatureValue(axis, out value) && value > 0.55f;
        }

        private void UpdateHandPose(Transform handRoot, HandModel model, InputDevice device, Vector3 origin, Quaternion originRot, Vector3 trackOffset, bool left)
        {
            bool tracked = device.isValid;
            if (left) leftControllerTracked = tracked; else rightControllerTracked = tracked;
            if (handRoot == null) return;
            if (handRoot.gameObject.activeSelf != tracked) handRoot.gameObject.SetActive(tracked);
            if (!tracked) return;
            Vector3 pos;
            Quaternion rot;
            if (!device.TryGetFeatureValue(CommonUsages.devicePosition, out pos)) pos = Vector3.zero;
            if (!device.TryGetFeatureValue(CommonUsages.deviceRotation, out rot)) rot = Quaternion.identity;
            Vector3 worldPos = origin + originRot * (pos + trackOffset);
            Quaternion worldRot = originRot * rot;
            if (left) { leftControllerPos = worldPos; leftControllerRot = worldRot; }
            else { rightControllerPos = worldPos; rightControllerRot = worldRot; }
            // Controller +Z is the pointing direction; the arm model's fingers extend along -Z, so yaw it 180°.
            // The prosthetic arm prefab is authored palm-down relative to that yaw, so roll it 180° around the finger
            // axis as well: a player holding the controller palm-up then sees the palm, not the knuckles.
            Quaternion handRot = worldRot * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(0f, 0f, 180f);
            Vector3 wristOffset = handRot * Vector3.Scale(model != null ? model.wristRestLocal : new Vector3(0f, 0f, -0.385f), new Vector3(left ? -1f : 1f, 1f, 1f));
            handRoot.position = worldPos - wristOffset;
            handRoot.rotation = handRot;
            if (model != null)
            {
                bool closed = Pressed(device, CommonUsages.gripButton, CommonUsages.grip) ||
                              (app != null && (app.IsCarryingPart || app.HoldActive || (!left && app.HasScrewdriver)));
                model.SetGrip(closed ? 1f : 0.15f);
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
            bool trigger = Pressed(rightDevice, CommonUsages.triggerButton, CommonUsages.trigger) ||
                           Pressed(leftDevice, CommonUsages.triggerButton, CommonUsages.trigger);
            bool grip = Pressed(rightDevice, CommonUsages.gripButton, CommonUsages.grip);
            bool leftGrip = Pressed(leftDevice, CommonUsages.gripButton, CommonUsages.grip);
            bool primary = Feature(rightDevice, CommonUsages.primaryButton);
            bool secondary = Feature(leftDevice, CommonUsages.primaryButton);
            bool leftSecondary = Feature(leftDevice, CommonUsages.secondaryButton);
            bool rightSecondary = Feature(rightDevice, CommonUsages.secondaryButton);

            // Trigger pressed while the ray rests on a UI button/key: consume the click for the panel instead of the world.
            if (trigger && !prevTrigger && Time.unscaledTime >= pickupGuardUntil && hoveredUi != null)
            {
                ClickHoveredUi();
            }
            app.SetVrPrimaryHeld(app.PlayerInputEnabled && trigger && hoveredUi == null);
            if (app.PlayerInputEnabled)
            {
                // Trigger = click / E (pick up, seat part, start a hold-to-operate sub-action or push a plug in).
                if (trigger && !prevTrigger && Time.unscaledTime >= pickupGuardUntil && hoveredUi == null)
                {
                    bool hadWorldFocus = app.FocusTarget != null;
                    app.HandlePrimaryInput();
                    if (hadWorldFocus) PulsePointerHaptic(0.28f, 0.05f);
                }
                // Right grip or A: rotate the carried part 90° (same as the R key).
                if ((grip && !prevGrip) || (primary && !prevPrimary))
                {
                    if (app.IsCarryingPart && app.Drag != null) app.Drag.QaRotateHeld(90f);
                    else if (primary && !prevPrimary) app.HandlePrimaryInput();
                }
                // X = principle hint (H).
                if (secondary && !prevSecondary) app.RequestHint();
            }
            // Y = AI coach: opens the left-hand chat panel (or closes it / returns from building while it is open).
            if (leftSecondary && !prevLeftSecondary) app.ToggleAssistantChat();
            // Right B = voice question. Outside the modal chat this never opens the big panel: Miibot swings in
            // beside a display-only speech transcript while the player keeps working.
            if (rightSecondary && !prevRightSecondary)
            {
                app.ToggleVoiceInput();
                PulsePointerHaptic(0.25f, 0.05f);
            }
            // Long-press the left grip to restart the demo (VR counterpart of F2). Short presses do nothing, so it can
            // never collide with a gameplay action; releasing early simply cancels.
            if (leftGrip)
            {
                if (leftGripHoldStart < 0f)
                {
                    leftGripHoldStart = Time.unscaledTime;
                    restartWarned = false;
                    restartFired = false;
                }
                float held = Time.unscaledTime - leftGripHoldStart;
                if (!restartWarned && held >= VrRestartWarnSeconds)
                {
                    restartWarned = true;
                    if (app.Ui != null) app.Ui.ShowToast("继续按住左手握把重开演示…", UITheme.Amber, 0.85f);
                }
                if (!restartFired && held >= VrRestartHoldSeconds)
                {
                    restartFired = true;
                    PulsePointerHaptic(0.55f, 0.09f);
                    app.RestartDemo();
                    snapYaw = 0f;
                }
            }
            else
            {
                leftGripHoldStart = -1f;
                restartWarned = false;
                restartFired = false;
            }
            if (trigger) pickupGuardUntil = Time.unscaledTime + 0.12f;
            prevTrigger = trigger;
            prevGrip = grip;
            prevPrimary = primary;
            prevSecondary = secondary;
            prevLeftSecondary = leftSecondary;
            prevRightSecondary = rightSecondary;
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
