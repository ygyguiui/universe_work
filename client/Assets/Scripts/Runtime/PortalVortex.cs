using UnityEngine;

namespace Starforge
{
    public class PortalVortex : MonoBehaviour
    {
        public Transform[] rings;
        public Vector3[] ringSpeeds;
        public Material energyMaterial;
        public Color colorA = new Color(0.05f, 0.85f, 1f);
        public Color colorB = new Color(1f, 0.16f, 0.72f);
        public Light portalLight;
        public float baseLightIntensity = 3f;
        public float baseIntensity = 1.8f;
        private float seed;

        private void Start()
        {
            seed = transform.position.z * 0.17f + transform.position.x * 0.09f;
        }

        public void SetPalette(Color a, Color b)
        {
            colorA = a;
            colorB = b;
            if (energyMaterial != null)
            {
                energyMaterial.SetColor("_ColorA", a);
                energyMaterial.SetColor("_ColorB", b);
            }
            if (portalLight != null) portalLight.color = Color.Lerp(a, b, 0.42f);
        }

        private void Update()
        {
            if (rings != null)
            {
                for (int i = 0; i < rings.Length; i++)
                {
                    if (rings[i] == null) continue;
                    Vector3 axis = ringSpeeds != null && i < ringSpeeds.Length ? ringSpeeds[i] : new Vector3(0, 0, 20f + i * 11f);
                    rings[i].Rotate(axis, Time.deltaTime, Space.Self);
                }
            }
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.4f + seed);
            if (energyMaterial != null) energyMaterial.SetFloat("_Intensity", baseIntensity * (0.88f + 0.22f * wave));
            if (portalLight != null) portalLight.intensity = baseLightIntensity * (0.85f + 0.25f * wave);
        }
    }
}
