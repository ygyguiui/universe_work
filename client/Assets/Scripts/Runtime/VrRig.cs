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
        // Fixed workshop wall board: the persistent HUD panels live on the big front-window glass behind the workbenches.
        private Transform glassBoardRoot;
        private Canvas glassBoardCanvas;
        private Transform chatAnchor;
        private Canvas chatCanvas;
        private Canvas voiceBubbleCanvas;

        // Controller ray pointers used to click world-space UI and pick world targets. Both hands carry one identical
        // laser so the player can aim / select with the left controller exactly like the right one.
        private sealed class HandPointer
        {
            public Transform line;
            public Transform dot;
            public Renderer lineRenderer;
            public Renderer dotRenderer;
            public GameObject hoveredUi;
            public Vector3 worldHit;
            public bool worldLocked;
        }

        private HandPointer leftPointer;
        private HandPointer rightPointer;
        private Material vrPointerMat;
        private Material vrPointerHoverMat;
        private Material vrPointerFocusMat;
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
        private bool prevLeftTrigger;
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
        // Persistent HUD panels are pinned, enlarged, to the studio's front window glass (z = 4.53, glass face 4.52):
        // 1600x900 design grid x 0.0025 = 4.0 m x 2.25 m board floating 12 cm in front of the glass, facing the spawn.
        private const float GlassBoardScale = 0.0025f;
        private static readonly Vector3 GlassBoardPosition = new Vector3(0f, 2.18f, 4.40f);
        private static readonly Quaternion GlassBoardRotation = Quaternion.Euler(-4f, 0f, 0f);
        // Vertical eye-height calibration for the headset (one-off, see LateUpdate).
        private float vrHeightBias;
        private bool vrHeightCalibrated;
        private float vrCalibrateTimer;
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
            SetupGlassBoard();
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
        /// VR: moves the persistent info panels (brand, objective, step card, build manifest, AI chip, control legend)
        /// off the camera-following HUD onto a dedicated world-space canvas pinned to the workshop's front window glass.
        /// </summary>
        private void SetupGlassBoard()
        {
            if (app == null || app.Ui == null || cam == null || glassBoardRoot != null) return;
            var go = new GameObject("VR Glass Board // Workshop Window", typeof(RectTransform), typeof(Canvas));
            go.layer = 5;
            glassBoardCanvas = go.GetComponent<Canvas>();
            glassBoardCanvas.renderMode = RenderMode.WorldSpace;
            glassBoardCanvas.worldCamera = cam;
            glassBoardCanvas.sortingOrder = 99;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(HudDesignW, HudDesignH);
            rt.localScale = Vector3.one * GlassBoardScale;
            rt.position = GlassBoardPosition;
            rt.rotation = GlassBoardRotation;
            glassBoardRoot = rt;
            app.Ui.MoveInfoPanelsTo(rt);
        }

        /// <summary>
        /// The panel board is a fixture of the workshop window: it stays bolted to the front glass in every room and
        /// never follows the player. Outside the studio there is no window in front of the camera, so the board simply
        /// stays parked in the workshop and is switched off instead of dragging along with the view.
        /// </summary>
        private void UpdateGlassBoard()
        {
            if (glassBoardRoot == null) return;
            bool inStudio = app == null || app.CurrentRoom == "studio";
            if (glassBoardCanvas != null)
                glassBoardCanvas.enabled = inStudio && (app == null || app.Ui == null || app.Ui.HudVisible);
            glassBoardRoot.position = GlassBoardPosition;
            glassBoardRoot.rotation = GlassBoardRotation;
            glassBoardRoot.localScale = Vector3.one * GlassBoardScale;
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
            if (rightPointer != null || cam == null) return;
            vrPointerMat = Kit.Solid("vr_pointer", new Color(0.16f, 0.86f, 1f), 0.1f, 0.4f, new Color(0.16f, 0.86f, 1f), 1.8f);
            vrPointerHoverMat = Kit.Solid("vr_pointer_hover", new Color(1f, 0.62f, 0.30f), 0.1f, 0.4f, new Color(1f, 0.62f, 0.30f), 2.2f);
            vrPointerFocusMat = Kit.Solid("vr_pointer_focus", new Color(0.42f, 1f, 0.58f), 0.1f, 0.4f, new Color(0.42f, 1f, 0.58f), 2.2f);
            rightPointer = CreateHandPointer("VR Pointer // Right");
            leftPointer = CreateHandPointer("VR Pointer // Left");
        }

        private HandPointer CreateHandPointer(string label)
        {
            var hp = new HandPointer();

            GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = label + " Ray";
            line.layer = 5;
            Collider lineCol = line.GetComponent<Collider>();
            if (lineCol != null) Destroy(lineCol);
            hp.line = line.transform;
            hp.lineRenderer = line.GetComponent<Renderer>();
            hp.lineRenderer.sharedMaterial = vrPointerMat;
            hp.lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hp.lineRenderer.receiveShadows = false;

            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            dot.name = label + " Dot";
            dot.layer = 5;
            Collider dotCol = dot.GetComponent<Collider>();
            if (dotCol != null) Destroy(dotCol);
            hp.dot = dot.transform;
            hp.dotRenderer = dot.GetComponent<Renderer>();
            hp.dotRenderer.sharedMaterial = vrPointerMat;
            hp.dotRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hp.dotRenderer.receiveShadows = false;

            hp.line.gameObject.SetActive(false);
            hp.dot.gameObject.SetActive(false);
            return hp;
        }

        private bool TryGetPointerRay(bool left, out Ray ray)
        {
            if (left)
            {
                if (leftControllerTracked)
                {
                    ray = new Ray(leftControllerPos, leftControllerRot * Vector3.forward);
                    return true;
                }
            }
            else if (rightControllerTracked)
            {
                // Controller +Z is the pointing axis (see UpdateHandPose).
                ray = new Ray(rightControllerPos, rightControllerRot * Vector3.forward);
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
            if (rightPointer == null || cam == null) return;
            UpdateHandPointer(leftPointer, true);
            UpdateHandPointer(rightPointer, false);
        }

        private void UpdateHandPointer(HandPointer hp, bool left)
        {
            if (hp == null || hp.line == null) return;
            Ray ray;
            if (!TryGetPointerRay(left, out ray))
            {
                hp.hoveredUi = null;
                hp.worldLocked = false;
                if (hp.line.gameObject.activeSelf) hp.line.gameObject.SetActive(false);
                if (hp.dot != null && hp.dot.gameObject.activeSelf) hp.dot.gameObject.SetActive(false);
                return;
            }
            hp.hoveredUi = null;
            hp.worldLocked = false;
            float bestDist = float.MaxValue;
            Vector3 bestPoint = ray.GetPoint(PointerMaxDistance);
            float dist; Vector3 point; GameObject handler;
            if (ProbeUiCanvas(hudCanvas, ray, out dist, out point, out handler) && dist < bestDist)
            {
                bestDist = dist; bestPoint = point; hp.hoveredUi = handler;
            }
            GameUI gameUi = app != null ? app.Ui : null;
            if (gameUi != null && ProbeUiCanvas(gameUi.ChatCanvas, ray, out dist, out point, out handler) && dist < bestDist)
            {
                bestDist = dist; bestPoint = point; hp.hoveredUi = handler;
            }
            // No UI under the ray: if the controller ray is resting on a world interactable (part, screw, cable,
            // power key, kiosk…) terminate the laser there so pointing feels locked on. With two lasers only the hand
            // that actually won the world focus locks onto the target; the other hand stays a free beam so both dots
            // never snap to the same point while one hand is just idling in the air.
            if (hp.hoveredUi == null && app != null && app.FocusTarget != null)
            {
                Vector3 fp = app.FocusTarget.FocusPoint;
                Vector3 to = fp - ray.origin;
                float fd = to.magnitude;
                if (fd > 0.05f && fd <= PointerMaxDistance + 1.2f)
                {
                    float allowed = Mathf.Max(1f, app.FocusTarget.focusAngle);
                    float norm = Vector3.Angle(ray.direction, to / fd) / allowed;
                    Ray otherRay;
                    bool otherBeats = false;
                    if (norm <= 1f && TryGetPointerRay(!left, out otherRay))
                    {
                        Vector3 oto = fp - otherRay.origin;
                        float ofd = oto.magnitude;
                        if (ofd > 0.05f && ofd <= PointerMaxDistance + 1.2f)
                        {
                            float onorm = Vector3.Angle(otherRay.direction, oto / ofd) / allowed;
                            otherBeats = onorm < norm;
                        }
                    }
                    if (norm <= 1f && !otherBeats)
                    {
                        bestPoint = fp;
                        hp.worldLocked = true;
                    }
                }
            }
            hp.worldHit = bestPoint;
            UpdatePointerVisual(hp, ray.origin, bestPoint, hp.hoveredUi != null ? 2 : (hp.worldLocked ? 1 : 0));
        }

        private void UpdatePointerVisual(HandPointer hp, Vector3 from, Vector3 to, int state)
        {
            // state: 0 idle, 1 world target locked, 2 UI hover.
            if (hp == null || hp.line == null || hp.dot == null) return;
            if (!hp.line.gameObject.activeSelf) hp.line.gameObject.SetActive(true);
            if (!hp.dot.gameObject.activeSelf) hp.dot.gameObject.SetActive(true);
            Vector3 delta = to - from;
            float len = Mathf.Max(0.02f, delta.magnitude);
            hp.line.position = from + delta * 0.5f;
            hp.line.rotation = Quaternion.LookRotation(delta.sqrMagnitude > 1e-6f ? delta / len : Vector3.forward, Vector3.up);
            float width = state == 2 ? 0.006f : (state == 1 ? 0.005f : 0.0036f);
            hp.line.localScale = new Vector3(width, width, len);
            hp.dot.position = to;
            hp.dot.localScale = Vector3.one * (state == 2 ? 0.026f : (state == 1 ? 0.022f : 0.014f));
            Material mat = state == 2 ? vrPointerHoverMat : (state == 1 ? vrPointerFocusMat : vrPointerMat);
            if (hp.lineRenderer != null) hp.lineRenderer.sharedMaterial = mat;
            if (hp.dotRenderer != null) hp.dotRenderer.sharedMaterial = mat;
        }

        private void PulsePointerHaptic(float amplitude, float duration)
        {
            PulsePointerHaptic(!rightControllerTracked && leftControllerTracked, amplitude, duration);
        }

        private void PulsePointerHaptic(bool left, float amplitude, float duration)
        {
            InputDevice device = left
                ? (leftControllerTracked ? leftDevice : rightDevice)
                : (rightControllerTracked ? rightDevice : leftDevice);
            if (!device.isValid) return;
            HapticCapabilities caps;
            if (device.TryGetHapticCapabilities(out caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0u, amplitude, duration);
        }

        private void ClickHoveredUi(HandPointer hp)
        {
            if (hp == null || hp.hoveredUi == null || cam == null || EventSystem.current == null) return;
            PointerEventData ped = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = cam.WorldToScreenPoint(hp.worldHit)
            };
            ExecuteEvents.Execute(hp.hoveredUi, ped, ExecuteEvents.pointerClickHandler);
            PulsePointerHaptic(hp == leftPointer, 0.35f, 0.045f);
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
            // Eye height. The desktop camera sits at player.eyeHeight (1.68 m) above the floor. Floor-origin headsets
            // report the user's real standing / seated eye height (often ~1.5-1.6 m, lower when seated), so adding
            // headPos.y alone leaves the VR view visibly lower than the desktop framing. Calibrate a one-off vertical
            // bias from the first tracked pose so the initial eye line matches the desktop camera (physical crouching
            // still works on top of it); eye-level runtimes report head y ≈ 0 and get the full eyeHeight lift.
            float eyeHeight = player != null ? player.eyeHeight : 1.68f;
            float heightLift = eyeHeight; // provisional: treat as eye-level until the runtime proves otherwise
            if (headDevice.isValid)
            {
                if (!vrHeightCalibrated)
                {
                    vrCalibrateTimer += Time.unscaledDeltaTime;
                    // Floor-origin runtimes report real eye height (>= 0.5 m); eye-level runtimes sit around 0.
                    bool floorOrigin = headPos.y >= 0.5f && headPos.y < 2.4f;
                    if (floorOrigin || vrCalibrateTimer > 1.2f)
                    {
                        float reported = floorOrigin ? headPos.y : 0f;
                        vrHeightBias = Mathf.Clamp(eyeHeight - reported, -0.25f, 0.95f);
                        vrHeightCalibrated = true;
                    }
                }
                if (vrHeightCalibrated) heightLift = vrHeightBias;
            }
            else
            {
                heightLift = 0f;
                vrHeightBias = 0f;
                vrHeightCalibrated = false;
                vrCalibrateTimer = 0f;
            }
            Vector3 trackOffset = Vector3.up * heightLift;
            cam.transform.position = origin + originRot * (headPos + trackOffset);
            cam.transform.rotation = originRot * headRot;

            UpdateHandPose(rightHandRoot, rightModel, rightDevice, origin, originRot, trackOffset, false);
            UpdateHandPose(leftHandRoot, leftModel, leftDevice, origin, originRot, trackOffset, true);

            // The hand controller's forward ray is the world soft target (shops, sub-actions, cables, power key);
            // both hands aim equally, and head gaze stays as the fallback when neither controller is tracked.
            if (player != null)
            {
                Ray leftRay, rightRay;
                bool leftValid = TryGetPointerRay(true, out leftRay);
                bool rightValid = TryGetPointerRay(false, out rightRay);
                if (leftValid || rightValid)
                {
                    // While exactly one trigger is held, that hand owns the carry / seating aim ray.
                    bool leftHeld = Pressed(leftDevice, CommonUsages.triggerButton, CommonUsages.trigger);
                    bool rightHeld = Pressed(rightDevice, CommonUsages.triggerButton, CommonUsages.trigger);
                    player.RefreshFocusForVr(rightRay, rightValid, leftRay, leftValid, leftHeld && !rightHeld);
                }
                else player.RefreshFocusForVr();
            }

            UpdateLocomotion();
            UpdateVrPointer();
            UpdateActions();
            UpdateHud();
            UpdateGlassBoard();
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
            bool trigger = Pressed(rightDevice, CommonUsages.triggerButton, CommonUsages.trigger);
            bool leftTrigger = Pressed(leftDevice, CommonUsages.triggerButton, CommonUsages.trigger);
            bool rightDown = trigger && !prevTrigger;
            bool leftDown = leftTrigger && !prevLeftTrigger;
            bool rightUi = rightPointer != null && rightPointer.hoveredUi != null;
            bool leftUi = leftPointer != null && leftPointer.hoveredUi != null;
            bool grip = Pressed(rightDevice, CommonUsages.gripButton, CommonUsages.grip);
            bool leftGrip = Pressed(leftDevice, CommonUsages.gripButton, CommonUsages.grip);
            bool primary = Feature(rightDevice, CommonUsages.primaryButton);
            bool secondary = Feature(leftDevice, CommonUsages.primaryButton);
            bool leftSecondary = Feature(leftDevice, CommonUsages.secondaryButton);
            bool rightSecondary = Feature(rightDevice, CommonUsages.secondaryButton);

            // Trigger on either hand while that hand's ray rests on a UI button/key: consume the click for the panel
            // instead of the world. Right hand is evaluated first so a same-frame double pull still yields one click.
            bool uiClicked = false;
            if (rightDown && Time.unscaledTime >= pickupGuardUntil && rightUi)
            {
                ClickHoveredUi(rightPointer);
                uiClicked = true;
            }
            if (!uiClicked && leftDown && Time.unscaledTime >= pickupGuardUntil && leftUi)
            {
                ClickHoveredUi(leftPointer);
                uiClicked = true;
            }
            app.SetVrPrimaryHeld(app.PlayerInputEnabled && (trigger && !rightUi || leftTrigger && !leftUi));
            if (app.PlayerInputEnabled)
            {
                // Trigger = click / E (pick up, seat part, start a hold-to-operate sub-action or push a plug in).
                // Either hand can fire it; the click is attributed to the hand that pulled its trigger.
                bool rightWorldClick = rightDown && !rightUi && Time.unscaledTime >= pickupGuardUntil;
                bool leftWorldClick = leftDown && !leftUi && Time.unscaledTime >= pickupGuardUntil;
                if (rightWorldClick || leftWorldClick)
                {
                    bool firingLeft = leftWorldClick && !rightWorldClick;
                    bool hadWorldFocus = app.FocusTarget != null;
                    app.HandlePrimaryInput();
                    if (hadWorldFocus) PulsePointerHaptic(firingLeft, 0.28f, 0.05f);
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
                PulsePointerHaptic(false, 0.25f, 0.05f);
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
            if (trigger || leftTrigger) pickupGuardUntil = Time.unscaledTime + 0.12f;
            prevTrigger = trigger;
            prevLeftTrigger = leftTrigger;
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
