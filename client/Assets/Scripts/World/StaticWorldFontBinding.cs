using UnityEngine;

namespace Starforge
{
    /// <summary>
    /// Runtime OS fonts cannot be serialized into scene assets. Static-world TextMesh labels keep this tiny style tag;
    /// in Edit Mode and Play Mode it restores the matching dynamic font from UITheme.
    /// </summary>
    [ExecuteAlways]
    public class StaticWorldFontBinding : MonoBehaviour
    {
        [SerializeField] private int style;

        public void Configure(Font usedFont)
        {
            if (usedFont == UITheme.FontDisplay) style = 3;
            else if (usedFont == UITheme.FontMono) style = 2;
            else if (usedFont == UITheme.FontBold) style = 1;
            else style = 0;
            Apply();
        }

        private void OnEnable()
        {
            Apply();
        }

        public void Apply()
        {
            var tm = GetComponent<TextMesh>();
            if (tm == null) return;
            Font f;
            switch (style)
            {
                case 3: f = UITheme.FontDisplay; break;
                case 2: f = UITheme.FontMono; break;
                case 1: f = UITheme.FontBold; break;
                default: f = UITheme.FontCN; break;
            }
            if (f != null)
            {
                tm.font = f;
                var mr = tm.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = f.material;
            }
        }
    }
}
