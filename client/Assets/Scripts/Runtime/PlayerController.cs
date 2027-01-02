using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Starforge
{
    [System.Serializable]
    public class PortalZone
    {
        public string targetRoom;
        public Vector3 center;
        public float radius;
    }

    /// <summary>First-person controller using Unity's legacy input axes. Handles movement, look, focus and interaction keys.</summary>
    public class PlayerController : MonoBehaviour
    {
        public CyberForgeApp app;
        public Camera cam;
        public float eyeHeight = 1.68f;
        public float walkSpeed = 2.8f;
        public float sprintSpeed = 4.5f;
        public float mouseSensitivity = 2.05f;
        public float yaw;
        public float pitch = -3.2f;
        public Interactable focus;
        public CharacterController controller;
        /// <summary>True while the VR rig (VrRig) drives head tracking, locomotion and the camera instead of mouse/keyboard.</summary>
        public bool vrMode;
        // Last VR controller aim ray pushed in by VrRig (world space); drives focus, bench pickup and bay alignment.
        private bool vrAimRayValid;
        private Vector3 vrAimOrigin;
        private Vector3 vrAimDirection = Vector3.forward;
        private float verticalVelocity;
        private float bobPhase;
        private float bobAmount;
        private bool cursorWasLocked;
        private float ignoreLookUntil;

        public void Initialize(CyberForgeApp application, Camera playerCamera)
        {
            app = application;
            cam = playerCamera;
            controller = GetComponent<CharacterController>();
            if (controller == null) controller = gameObject.AddComponent<CharacterController>();
            controller.height = 1.78f;
            controller.radius = 0.27f;
            controller.center = new Vector3(0f, 0.89f, 0f);
            controller.stepOffset = 0.22f;
            controller.slopeLimit = 42f;
            controller.skinWidth = 0.035f;
            controller.minMoveDistance = 0f;
            ApplyCamera(0f);
        }

        public void Teleport(Vector3 pos, float targetYaw, float targetPitch = -3.4f)
        {
            bool was = controller.enabled;
            controller.enabled = false;
            transform.position = pos;
            controller.enabled = true;
            yaw = targetYaw;
            pitch = targetPitch;
            verticalVelocity = -2f;
            focus = null;
            bobAmount = 0f;
            ignoreLookUntil = Time.unscaledTime + 0.12f;
            ApplyCamera(0f);
        }

        private void Update()
        {
            if (app == null) return;
            if (vrMode)
            {
                app.SetDesktopPrimaryHeld(false);
                return;
            }
            bool lockedNow = Cursor.lockState == CursorLockMode.Locked;
            bool capturedAtFrameStart = lockedNow;
            if (lockedNow && !cursorWasLocked)
            {
                // Closing a modal re-captures the pointer; ignore the centroid warp so the view never jumps.
                ignoreLookUntil = Time.unscaledTime + 0.30f;
            }
            cursorWasLocked = lockedNow;
            if (!app.PlayerInputEnabled)
            {
                app.SetDesktopPrimaryHeld(false);
                if (focus != null)
                {
                    focus = null;
                    app.SetFocus(null);
                }
                return;
            }

            // A click on the game view captures the pointer. Until then WASD still works but look is intentionally still.
            // While the non-modal chat panel is open, clicks on its buttons must not steal the pointer back.
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                bool overUi = app.ChatOpen && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (Input.GetMouseButtonDown(0) && !overUi)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    // Pointer capture can emit one large centroid-warp delta; never let that jolt the camera.
                    ignoreLookUntil = Time.unscaledTime + 0.22f;
                }
            }
            else if (Time.unscaledTime >= ignoreLookUntil)
            {
                float mouseX = Mathf.Clamp(Input.GetAxisRaw("Mouse X"), -160f, 160f) * mouseSensitivity;
                float mouseY = Mathf.Clamp(Input.GetAxisRaw("Mouse Y"), -160f, 160f) * mouseSensitivity;
                yaw += mouseX;
                pitch = Mathf.Clamp(pitch - mouseY, -68f, 68f);
            }

            float dt = Time.deltaTime;
            // Arrow keys are a precise, keyboard-only camera alternative: each tap turns 15° or tilts 8°.
            if (Input.GetKeyDown(KeyCode.RightArrow)) yaw += 15f;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) yaw -= 15f;
            if (Input.GetKeyDown(KeyCode.UpArrow)) pitch = Mathf.Clamp(pitch - 8f, -68f, 68f);
            if (Input.GetKeyDown(KeyCode.DownArrow)) pitch = Mathf.Clamp(pitch + 8f, -68f, 68f);

            float h = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            float v = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            Vector3 input = new Vector3(h, 0f, v);
            if (input.sqrMagnitude > 1f) input.Normalize();
            bool sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            float speed = sprint ? sprintSpeed : walkSpeed;
            Vector3 planar = Quaternion.Euler(0f, yaw, 0f) * input * speed;

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2.2f;
            verticalVelocity += Physics.gravity.y * dt;
            controller.Move((planar + Vector3.up * verticalVelocity) * dt);

            float moving = input.sqrMagnitude > 0.01f && controller.isGrounded ? 1f : 0f;
            bobAmount = Mathf.MoveTowards(bobAmount, moving, dt * 5.5f);
            if (moving > 0.01f) bobPhase += dt * (sprint ? 11.5f : 8.6f);

            if (app.IsCarryingPart) SetFocus(null);
            else UpdateFocus();
            ApplyCamera(dt);
            // E / captured left click: first-person assembly (pick up, seat, power) shares the same primary action as normal interactions.
            bool primaryClicked = capturedAtFrameStart && Cursor.lockState == CursorLockMode.Locked && Input.GetMouseButtonDown(0);
            bool primaryHeld = (capturedAtFrameStart && Cursor.lockState == CursorLockMode.Locked && Input.GetMouseButton(0)) || Input.GetKey(KeyCode.E);
            app.SetDesktopPrimaryHeld(primaryHeld);
            if (Input.GetKeyDown(KeyCode.E) || primaryClicked) app.HandlePrimaryInput();
            if (Input.GetKeyDown(KeyCode.Escape) && Cursor.lockState == CursorLockMode.Locked && !app.ChatOpen)
            {
                // The editor handles Esc itself, but this also gives standalone builds the expected cursor release.
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public void ApplyCamera(float dt)
        {
            if (cam == null || vrMode) return;
            float bob = Mathf.Sin(bobPhase) * 0.024f * bobAmount;
            cam.transform.position = transform.position + Vector3.up * (eyeHeight + bob);
            cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        /// <summary>VR head gaze has no mouse-driven Update, so VrRig asks the same soft-target scan to refresh focus.</summary>
        public void RefreshFocusForVr()
        {
            vrAimRayValid = false;
            if (app == null || cam == null) return;
            if (!app.PlayerInputEnabled || app.IsCarryingPart)
            {
                SetFocus(null);
                return;
            }
            UpdateFocus();
        }

        /// <summary>
        /// VR controller pointing: both hand controllers provide aim rays and the best-scoring ray drives the soft focus
        /// target as well as AimRay (bench pickup, bay alignment, drag). preferLeft picks which hand owns AimRay when no
        /// interactable is focused (e.g. the hand that is currently holding the trigger while carrying a part).
        /// </summary>
        public void RefreshFocusForVr(Ray rightRay, bool rightValid, Ray leftRay, bool leftValid, bool preferLeft)
        {
            bool anyValid = rightValid || leftValid;
            vrAimRayValid = anyValid;
            if (!anyValid)
            {
                if (cam != null) { vrAimOrigin = cam.transform.position; vrAimDirection = cam.transform.forward; }
                SetFocus(null);
                return;
            }
            Ray fallback = (preferLeft && leftValid) || !rightValid ? leftRay : rightRay;
            if (app == null || cam == null)
            {
                vrAimOrigin = fallback.origin;
                vrAimDirection = fallback.direction.sqrMagnitude > 1e-6f ? fallback.direction.normalized : Vector3.forward;
                return;
            }
            if (!app.PlayerInputEnabled || app.IsCarryingPart || app.Interactables == null)
            {
                vrAimOrigin = fallback.origin;
                vrAimDirection = fallback.direction.sqrMagnitude > 1e-6f ? fallback.direction.normalized : cam.transform.forward;
                SetFocus(null);
                return;
            }
            Interactable best = null;
            float bestScore = float.MaxValue;
            Ray bestRay = fallback;
            ScoreVrRay(rightRay, rightValid, ref best, ref bestScore, ref bestRay);
            ScoreVrRay(leftRay, leftValid, ref best, ref bestScore, ref bestRay);
            if (best == null) bestRay = fallback;
            vrAimOrigin = bestRay.origin;
            vrAimDirection = bestRay.direction.sqrMagnitude > 1e-6f ? bestRay.direction.normalized : cam.transform.forward;
            SetFocus(best);
        }

        private void ScoreVrRay(Ray ray, bool valid, ref Interactable best, ref float bestScore, ref Ray bestRay)
        {
            if (!valid || ray.direction.sqrMagnitude < 1e-6f) return;
            Vector3 dir = ray.direction.normalized;
            for (int i = 0; i < app.Interactables.Count; i++)
            {
                var it = app.Interactables[i];
                if (it == null || !it.available || !it.gameObject.activeInHierarchy) continue;
                Vector3 to = it.FocusPoint - ray.origin;
                float dist = to.magnitude;
                if (dist > it.range || dist < 0.05f) continue;
                float angle = Vector3.Angle(dir, to / dist);
                float allowed = it.focusAngle;
                if (angle > allowed) continue;
                float score = angle / Mathf.Max(1f, allowed) + dist * 0.012f;
                if (score < bestScore)
                {
                    best = it;
                    bestScore = score;
                    bestRay = new Ray(ray.origin, dir);
                }
            }
        }

        private void UpdateFocus()
        {
            if (cam == null || app.Interactables == null)
            {
                SetFocus(null);
                return;
            }
            Interactable best = null;
            float bestScore = float.MaxValue;
            Vector3 origin = cam.transform.position;
            Vector3 forward = cam.transform.forward;
            for (int i = 0; i < app.Interactables.Count; i++)
            {
                var it = app.Interactables[i];
                if (it == null || !it.available || !it.gameObject.activeInHierarchy) continue;
                Vector3 to = it.FocusPoint - origin;
                float dist = to.magnitude;
                if (dist > it.range || dist < 0.05f) continue;
                float angle = Vector3.Angle(forward, to / dist);
                // Portal can be used from further away down to point-blank: its generous focus area matches the large visual.
                float allowed = it.focusAngle;
                if (angle > allowed) continue;
                float score = angle / Mathf.Max(1f, allowed) + dist * 0.012f;
                if (score < bestScore)
                {
                    best = it;
                    bestScore = score;
                }
            }
            SetFocus(best);
        }

        /// <summary>True while aiming with the VR controller ray instead of the desktop camera ray.</summary>
        public bool UsingControllerRay { get { return vrAimRayValid; } }

        /// <summary>Unified aiming ray: the VR hand controller's forward ray when tracked, otherwise the desktop camera ray.</summary>
        public Ray AimRay
        {
            get
            {
                if (vrAimRayValid) return new Ray(vrAimOrigin, vrAimDirection);
                return new Ray(cam.transform.position, cam.transform.forward);
            }
        }

        private void SetFocus(Interactable next)
        {
            if (focus == next) return;
            focus = next;
            app.SetFocus(next);
        }
    }
}
