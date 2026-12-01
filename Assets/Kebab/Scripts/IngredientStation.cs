using UnityEngine;

namespace Brasa
{
    /// <summary>
    /// Row of independent ingredient containers on the counter (lettuce, tomato, onion and free slots for
    /// future ingredients). The containers are ordinary children: move, add or remove them freely in the editor.
    /// Reserved slots are empty transforms drawn as wire boxes in the Scene view.
    /// </summary>
    public sealed class IngredientStation : MonoBehaviour
    {
        public IngredientContainer[] containers;
        [Tooltip("Empty places kept free for future ingredients (pivot at the base, like a container).")]
        public Transform[] reservedSlots;
        [Tooltip("Footprint drawn for every reserved slot: width, height, length (metres).")]
        public Vector3 reservedSlotSize = new(0.176f, 0.1f, 0.325f);

        /// <summary>First container that holds the given ingredient, or null.</summary>
        public IngredientContainer Find(IngredientKind kind)
        {
            if (containers == null) return null;
            foreach (var c in containers) if (c && c.ingredient == kind) return c;
            return null;
        }

        void OnDrawGizmos()
        {
            if (reservedSlots == null) return;
            Gizmos.color = new Color(0.3f, 0.75f, 1f, 0.9f);
            foreach (var slot in reservedSlots)
            {
                if (!slot) continue;
                Gizmos.matrix = slot.localToWorldMatrix;
                Gizmos.DrawWireCube(new Vector3(0f, reservedSlotSize.y * 0.5f, 0f), reservedSlotSize);
            }
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
