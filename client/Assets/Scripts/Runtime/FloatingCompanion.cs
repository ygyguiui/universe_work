using UnityEngine;

namespace Starforge
{
    /// <summary>
    /// The player's hovering AI-buddy shell. By default it trails behind the player's right shoulder, out of sight;
    /// when summoned or when it has a reminder to give, it swings around the player's side into the lower-right corner
    /// of the view, stays a few seconds, then drifts back behind. Voice / local Ollama dialogue hangs off this object.
    /// </summary>
    public class FloatingCompanion : MonoBehaviour
    {
        private CyberForgeApp app;
        private Camera cam;
        private Transform visual;
        private Vector3 velocity;
        private Vector3 smoothPos;
        private Quaternion baseRot = Quaternion.identity;
        private float bobSeed;
        private float presence;
        private float presentUntil = -1f;

        // Offsets from the eye position, in the player's yaw-only frame: x = right, y = up, z = forward (metres).
        // Present spot: tucked into the lower-right corner, clear of the crosshair and HUD cards.
        private static readonly Vector3 PresentOffset = new Vector3(0.50f, -0.26f, 0.76f);
        // Chat spot: hovers just above the translucent lower-right chat panel like a buddy peeking over its top edge.
        private static readonly Vector3 ChatPresentOffset = new Vector3(0.49f, 0.17f, 0.76f);
        // Voice bubble spot: hovers just above the left side of the compact speech transcript, beside the answer box.
        private static readonly Vector3 VoicePresentOffset = new Vector3(0.38f, -0.11f, 0.78f);
        // Trailing spot: behind the player's right shoulder, outside the forward view.
        private static readonly Vector3 BehindOffset = new Vector3(0.30f, 0.12f, -1.30f);
        private const float FollowSmoothTime = 0.20f;
        private const float SnapDistance = 4.0f;

        public bool HasModel { get { return visual != null; } }
        public Transform Visual { get { return visual; } }
        public bool IsPresent { get { return presence > 0.5f; } }

        /// <summary>Swings the companion into the corner of the view for a few seconds (hint, warning or explicit call).</summary>
        public void Summon(float staySeconds = 6f)
        {
            presentUntil = Mathf.Max(presentUntil, Time.unscaledTime + staySeconds);
        }

        public void Initialize(CyberForgeApp application, Camera camera)
        {
            app = application;
            cam = camera;
            bobSeed = Random.value *6f;
            GameObject prefab = Resources.Load<GameObject>("Companions/Miibot");
            if (prefab == null)
            {
                Debug.LogWarning("STARFORGE: Resources/Companions/Miibot.prefab missing — run STARFORGE > QA > Build Companion Prefab.");
                return;
            }
            GameObject go = Instantiate(prefab, transform);
            go.name = "AI Companion // Miibot";
            visual = go.transform;
            if (cam != null)
            {
                presence = 0f;
                smoothPos = TargetPosition();
                baseRot = TrailingRotation();
                visual.position = smoothPos;
                visual.rotation = baseRot;
            }
        }

        private static void Polar(Vector3 offset, out float angle, out float radius)
        {
            angle = Mathf.Atan2(offset.x, offset.z);
            radius = Mathf.Sqrt(offset.x * offset.x + offset.z * offset.z);
        }

        private Vector3 TargetPosition()
        {
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 eye = cam.transform.position;

            // Interpolate in polar coordinates around the player so the buddy arcs around the right side on its way in/out
            // instead of cutting straight through the camera.
            float e = presence * presence * (3f - 2f * presence);
            Vector3 present = PresentOffset;
            if (app != null && app.ChatOpen) present = ChatPresentOffset;
            else if (app != null && app.VoiceBubbleVisible) present = VoicePresentOffset;
            float aP, rP, aB, rB;
            Polar(present, out aP, out rP);
            Polar(BehindOffset, out aB, out rB);
            float ang = Mathf.Lerp(aB, aP, e);
            float rad = Mathf.Lerp(rB, rP, e);
            float h = Mathf.Lerp(BehindOffset.y, present.y, e);
            Vector3 flat = fwd * Mathf.Cos(ang) + right * Mathf.Sin(ang);
            return eye + flat * rad + Vector3.up * h;
        }

        private Quaternion TrailingRotation()
        {
            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) return Quaternion.identity;
            return Quaternion.LookRotation(fwd.normalized, Vector3.up);
        }

        private Quaternion LookAtPlayer()
        {
            Vector3 to = cam.transform.position - smoothPos;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return baseRot;
            return Quaternion.LookRotation(to.normalized, Vector3.up);
        }

        private void Update()
        {
            if (visual == null || cam == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            // Stay in view for the whole chat / voice session so the panel always has its buddy beside it.
            bool want = Time.unscaledTime < presentUntil || (app != null && (app.ChatOpen || app.VoiceBubbleVisible));
            // Rushes out when called, drifts back behind more leisurely.
            float speed = want ? 4.5f : 1.3f;
            presence = Mathf.MoveTowards(presence, want ? 1f : 0f, speed * dt);

            Vector3 target = TargetPosition();
            if ((smoothPos - target).sqrMagnitude > SnapDistance * SnapDistance)
            {
                smoothPos = target;
                velocity = Vector3.zero;
            }
            else
            {
                smoothPos = Vector3.SmoothDamp(smoothPos, target, ref velocity, FollowSmoothTime, 12f, Time.unscaledDeltaTime);
            }

            // Faces the player while presenting; faces forward like the player while trailing behind.
            Quaternion desired = presence > 0.02f ? LookAtPlayer() : TrailingRotation();
            baseRot = Quaternion.Slerp(baseRot, desired, 1f - Mathf.Exp(-6f * dt));

            // Gentle hover bob and a lazy sway on top of the smoothed position (never fed back into the spring).
            float e = presence * presence * (3f - 2f * presence);
            float amp = 0.35f + 0.65f * e;
            float t = Time.unscaledTime + bobSeed;
            visual.position = smoothPos + Vector3.up * (Mathf.Sin(t * 1.6f) * 0.018f * amp);
            visual.rotation = baseRot * Quaternion.Euler(Mathf.Sin(t * 0.9f) * 1.8f * amp, 0f, Mathf.Sin(t * 1.3f) * 2.2f * amp);
        }
    }
}
