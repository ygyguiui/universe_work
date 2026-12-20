using UnityEngine;

namespace Starforge
{
    public class Spin : MonoBehaviour
    {
        public Vector3 axis = Vector3.forward;
        public float degreesPerSecond = 60f;
        public bool unscaledTime = false;

        private void Update()
        {
            transform.Rotate(axis, degreesPerSecond * (unscaledTime ? Time.unscaledDeltaTime : Time.deltaTime), Space.Self);
        }
    }
}
