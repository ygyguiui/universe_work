using UnityEngine;

namespace Starforge
{
    public class Bob : MonoBehaviour
    {
        public Vector3 basePosition;
        public Vector3 amplitude = new Vector3(0f, 0.08f, 0f);
        public float speed = 1.2f;
        public float phase = 0f;
        public Vector3 rotateAmplitude = Vector3.zero;
        public Vector3 baseEuler;

        private void Awake()
        {
            basePosition = transform.localPosition;
            baseEuler = transform.localEulerAngles;
        }

        private void Update()
        {
            float t = Time.time * speed + phase;
            transform.localPosition = basePosition + new Vector3(
                Mathf.Sin(t) * amplitude.x,
                Mathf.Sin(t * 1.07f + 0.7f) * amplitude.y,
                Mathf.Cos(t * 0.83f) * amplitude.z);
            transform.localEulerAngles = baseEuler + new Vector3(
                Mathf.Sin(t * 0.71f) * rotateAmplitude.x,
                Mathf.Sin(t * 0.59f + 1.1f) * rotateAmplitude.y,
                Mathf.Cos(t * 0.66f) * rotateAmplitude.z);
        }
    }
}
