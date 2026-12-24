using UnityEngine;

namespace Starforge
{
    public enum InteractionKind
    {
        Shop,
        Portal,
        Case,
        Power,
        CableAtx,
        CableEps,
        SidePanel,
        SubAction,
        Tool
    }

    /// <summary>A soft-targetable world object. The crosshair uses angular proximity rather than tiny physics colliders.</summary>
    public class Interactable : MonoBehaviour
    {
        public InteractionKind kind;
        public PartCategory category;
        public string title;
        public string actionHint;
        public Color accent = Color.white;
        public float range = 4.5f;
        public float focusAngle = 10f;
        public Vector3 focusOffset = Vector3.zero;
        public bool available = true;
        /// <summary>For SubAction interactables: key of the procedural anchor (CPU lever / RAM latch / screw / press point).</summary>
        public string actionKey;

        public Vector3 FocusPoint
        {
            get { return transform.TransformPoint(focusOffset); }
        }
    }
}
