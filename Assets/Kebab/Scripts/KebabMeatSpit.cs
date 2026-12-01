using UnityEngine;

namespace Brasa
{
    /// <summary>
    /// Vertical doner spit: turns the Rotor (meat + rod) around the local Y axis of this object.
    /// Also exposes the lathe grid of the meat surface (KebabMeat_Layout.json, written by
    /// Tools/Blender/build_kebab_meat.py) for the future cutting system. Nothing is cut here.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KebabMeatSpit : MonoBehaviour
    {
        [Tooltip("Child that turns: meat and skewer. Its pivot lies on the spit axis.")]
        public Transform rotor;
        [Tooltip("Turning speed in degrees per second (real spits turn slowly). 0 = stopped.")]
        public float degreesPerSecond = 12f;
        public bool spinning = true;

        [Header("Future cutting system")]
        [Tooltip("Renderer of the meat. Its mesh will be replaced at runtime by a thinner copy as slices are cut.")]
        public MeshFilter meat;
        [Tooltip("Static collider around the meat (does not turn): the knife touches this.")]
        public Collider meatCollider;
        [Tooltip("KebabMeat_Layout.json: rings x sectors grid of the meat surface in local space.")]
        public TextAsset layout;

        KebabMeatLayout parsed;
        public KebabMeatLayout Layout => parsed ??= layout ? JsonUtility.FromJson<KebabMeatLayout>(layout.text) : null;

        /// <summary>Current angle of the rotor around the spit axis, in degrees.</summary>
        public float Angle => rotor ? rotor.localEulerAngles.y : 0f;

        void Update() { if (spinning) Spin(Time.deltaTime); }

        /// <summary>Advances the rotation by <paramref name="seconds"/> at the current speed.</summary>
        public void Spin(float seconds)
        {
            if (rotor && degreesPerSecond != 0f) rotor.Rotate(0f, degreesPerSecond * seconds, 0f, Space.Self);
        }
    }

    /// <summary>
    /// Meat surface as a lathe grid (Unity local space of the meat, axis +Y through the origin).
    /// Vertex (ring, sector) is at angleDeg / radius / height[ring * sectors + sector]. Each meat layer has a
    /// crease ring and a bulge ring. cellMaterial[band * sectors + sector] (band = ring..ring+1) indexes materials.
    /// A cutting system can lower radii (never below minCutRadius) and rebuild the mesh from this grid.
    /// </summary>
    [System.Serializable]
    public sealed class KebabMeatLayout
    {
        public int version, rings, sectors, layers;
        public float meatBottom, meatTop, topCenter, rodHalfWidth, minCutRadius;
        public string[] materials;
        public float[] angleDeg, radius, height, layerBounds;
        public int[] ringLayer, ringIsBulge, layerMaterial, cellMaterial;

        public int Index(int ring, int sector) => ring * sectors + sector;

        public Vector3 Vertex(int ring, int sector)
        {
            int i = Index(ring, sector);
            float a = angleDeg[i] * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * radius[i], height[i], Mathf.Sin(a) * radius[i]);
        }
    }
}
