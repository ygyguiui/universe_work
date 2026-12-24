using UnityEngine;

namespace Starforge
{
    public class Pulse : MonoBehaviour
    {
        public Renderer[] renderers;
        public Color emissionColor = Color.white;
        public float basePower = 1.5f;
        public float amplitude = 0.5f;
        public float speed = 1.8f;
        public float phase = 0f;
        public Light targetLight;
        public float baseLightIntensity = 2f;
        private readonly System.Collections.Generic.List<Material> mats = new System.Collections.Generic.List<Material>();

        private void Start()
        {
            if (renderers == null) return;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                foreach (var m in r.materials)
                {
                    mats.Add(m);
                }
            }
        }

        private void Update()
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * speed + phase);
            float p = basePower + amplitude * wave;
            for (int i = 0; i < mats.Count; i++)
            {
                if (mats[i] != null) Kit.SetEmission(mats[i], emissionColor, p);
            }
            if (targetLight != null) targetLight.intensity = baseLightIntensity * (0.75f + 0.25f * wave);
        }
    }
}
