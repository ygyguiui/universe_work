using UnityEngine;

namespace Starforge
{
    /// <summary>
    /// Rigid-segment robotic hand built from the downloaded prosthetic arm glTF. Each finger segment is parented to its
    /// own bone, so a grip pose is simply a slerp between the open rest rotations and the fist pose sampled from the
    /// model's own animation. Serves both the desktop first-person hands and the future VR controller hands.
    /// </summary>
    public class HandModel : MonoBehaviour
    {
        public Transform wrist;
        [Tooltip("Local rest position of the wrist relative to the hand root (used to line the wrist up with a hand anchor).")]
        public Vector3 wristRestLocal;
        public Transform[] gripBones = new Transform[0];
        public Quaternion[] openRot = new Quaternion[0];
        public Quaternion[] gripRot = new Quaternion[0];

        private float grip = -1f;

        public float Grip { get { return Mathf.Max(0f, grip); } }

        /// <summary>0 = flat open hand, 1 = closed fist (used while carrying parts or gripping tools).</summary>
        public void SetGrip(float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (Mathf.Abs(amount - grip) < 0.002f) return;
            grip = amount;
            float eased = Mathf.SmoothStep(0f, 1f, amount);
            int count = Mathf.Min(gripBones.Length, Mathf.Min(openRot.Length, gripRot.Length));
            for (int i = 0; i < count; i++)
            {
                if (gripBones[i] == null) continue;
                gripBones[i].localRotation = Quaternion.Slerp(openRot[i], gripRot[i], eased);
            }
        }
    }
}
