using UnityEngine;

namespace Starforge
{
    public class CyberBloom : MonoBehaviour
    {
        public float threshold = 0.86f;
        public float intensity = 0.95f;
        public float spread = 1.15f;
        private Material material;

        private void OnEnable()
        {
            var shader = Shader.Find("Hidden/CyberForge/Bloom");
            if (shader == null)
            {
                enabled = false;
                return;
            }
            material = new Material(shader);
            material.hideFlags = HideFlags.HideAndDontSave;
        }

        private void OnDisable()
        {
            if (material != null)
            {
                Destroy(material);
                material = null;
            }
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }
            int w = Mathf.Max(320, source.width / 2);
            int h = Mathf.Max(180, source.height / 2);
            RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR)
                ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.ARGB32;
            RenderTexture a = RenderTexture.GetTemporary(w, h, 0, format);
            RenderTexture b = RenderTexture.GetTemporary(w, h, 0, format);
            a.filterMode = FilterMode.Bilinear;
            b.filterMode = FilterMode.Bilinear;
            a.wrapMode = TextureWrapMode.Clamp;
            b.wrapMode = TextureWrapMode.Clamp;
            material.SetFloat("_Threshold", threshold);
            Graphics.Blit(source, a, material, 0);
            for (int i = 0; i < 3; i++)
            {
                float radius = (1.25f + i * 1.15f) * spread;
                material.SetFloat("_BlurRadius", radius);
                material.SetVector("_BlurDir", new Vector4(1f, 0f, 0f, 0f));
                Graphics.Blit(a, b, material, 1);
                material.SetFloat("_BlurRadius", radius * 0.85f);
                material.SetVector("_BlurDir", new Vector4(0f, 1f, 0f, 0f));
                Graphics.Blit(b, a, material, 1);
            }
            material.SetTexture("_BloomTex", a);
            material.SetFloat("_Intensity", intensity);
            Graphics.Blit(source, destination, material, 2);
            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(b);
        }
    }
}
