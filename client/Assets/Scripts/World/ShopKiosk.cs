using UnityEngine;

namespace Starforge
{
    public class ShopKiosk : MonoBehaviour
    {
        public PartCategory category;
        public TextMesh selectedTag;
        public GameObject selectedBadge;
        public Light accentLight;
        public float baseLight;

        public void SetSelected(PartSpec spec)
        {
            if (selectedBadge != null) selectedBadge.SetActive(spec != null);
            if (selectedTag != null && spec != null)
                selectedTag.text = "✓ 已选用  //  " + spec.shortName;
        }
    }
}
