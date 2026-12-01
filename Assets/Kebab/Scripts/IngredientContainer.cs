using UnityEngine;

namespace Brasa
{
    /// <summary>Gastronorm footprint of a container: Small = GN 1/9, Medium = GN 1/3, Large = GN 1/2 (all 100 mm deep).</summary>
    public enum ContainerSize { Small, Medium, Large }

    /// <summary>What a container holds. Append new ingredients at the end so serialized values stay valid.</summary>
    public enum IngredientKind { None, Lettuce, Tomato, Onion }

    /// <summary>
    /// Open stainless-steel ingredient container (cubeta) modelled in Blender
    /// (Tools/Blender/build_ingredient_containers.py). Pivot at the centre of the base.
    /// This component only describes the container: the reference points where ingredient visuals will go and
    /// the interior trigger a future VR pick-up system will use. Nothing is picked up yet.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IngredientContainer : MonoBehaviour
    {
        public ContainerSize size = ContainerSize.Medium;
        [Tooltip("Ingredient this container is meant for. None = empty / reserved.")]
        public IngredientKind ingredient = IngredientKind.None;

        [Header("Reference points")]
        [Tooltip("Centre of the inner floor. Ingredient visuals are placed from here.")]
        public Transform ingredientAnchor;
        [Tooltip("Centre of the surface of a normal fill (25 mm under the rim).")]
        public Transform fillTop;
        [Tooltip("Interior size at the rim: x = width, y = depth, z = length (metres, local space).")]
        public Vector3 innerTopSize;
        [Tooltip("Interior size at the floor: x = width, y = 0, z = length (metres, local space).")]
        public Vector3 innerFloorSize;

        [Header("Future VR pick-up (not implemented yet)")]
        [Tooltip("Trigger filling the interior. A hand inside it will be able to take a portion.")]
        public BoxCollider grabZone;
        [Tooltip("Portion handed to the hand when it takes some ingredient. Assign it when the pick-up system exists.")]
        public GameObject portionPrefab;

        /// <summary>True if a world-space point is inside the interior of the container.</summary>
        public bool ContainsPoint(Vector3 worldPoint)
        {
            if (!grabZone) return false;
            Vector3 p = grabZone.transform.InverseTransformPoint(worldPoint) - grabZone.center;
            Vector3 h = grabZone.size * 0.5f;
            return Mathf.Abs(p.x) <= h.x && Mathf.Abs(p.y) <= h.y && Mathf.Abs(p.z) <= h.z;
        }

        /// <summary>
        /// World-space point on the fill surface. u and v go from -1 to 1 across the width (X) and length (Z);
        /// a margin keeps the point away from the walls. Useful to scatter ingredient pieces later.
        /// </summary>
        public Vector3 FillPoint(float u, float v, float margin = 0.012f)
        {
            Transform origin = fillTop ? fillTop : transform;
            float hx = Mathf.Max(0f, innerTopSize.x * 0.5f - margin), hz = Mathf.Max(0f, innerTopSize.z * 0.5f - margin);
            return origin.TransformPoint(new Vector3(Mathf.Clamp(u, -1f, 1f) * hx, 0f, Mathf.Clamp(v, -1f, 1f) * hz));
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.8f);
            if (grabZone)
            {
                Gizmos.matrix = grabZone.transform.localToWorldMatrix;
                Gizmos.DrawWireCube(grabZone.center, grabZone.size);
                Gizmos.matrix = Matrix4x4.identity;
            }
            if (ingredientAnchor) Gizmos.DrawWireSphere(ingredientAnchor.position, 0.01f);
            if (fillTop)
            {
                Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.8f);
                Gizmos.matrix = fillTop.localToWorldMatrix;
                Gizmos.DrawWireCube(Vector3.zero, new Vector3(innerTopSize.x, 0f, innerTopSize.z));
                Gizmos.matrix = Matrix4x4.identity;
            }
        }
    }
}
