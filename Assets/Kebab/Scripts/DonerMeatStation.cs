using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Brasa
{
    public sealed class DonerMeatStation : MonoBehaviour
    {
        public const int MeatInteractionLayer = 5;
        public const int MeatInteractionMask = 1 << MeatInteractionLayer;

        public Collider meatSurface;
        public Transform collectionPoint;
        public GameObject portionPrefab;
        public string portionName;
        public int interactionLayers;

        BoxCollider latestPortion;

        internal bool CanCutAt(Transform bladeFace)
        {
            if (!meatSurface || !meatSurface.enabled || !IsCollectionPointClear())
                return false;

            var forward = bladeFace.forward;
            var ray = new Ray(bladeFace.position - forward * 0.025f, forward);
            return meatSurface.Raycast(ray, out _, 0.11f);
        }

        bool IsCollectionPointClear()
        {
            if (!latestPortion)
                return true;

            var collectionBounds = new Bounds(collectionPoint.position, new Vector3(0.18f, 0.16f, 0.18f));
            return !collectionBounds.Intersects(latestPortion.bounds);
        }

        internal void DropPortion()
        {
            var portion = Instantiate(portionPrefab, collectionPoint.position, collectionPoint.rotation);
            portion.name = portionName;
            portion.transform.localScale *= 0.65f;
            latestPortion = portion.GetComponent<BoxCollider>();

            var body = portion.AddComponent<Rigidbody>();
            body.mass = 0.15f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var grab = portion.AddComponent<XRGrabInteractable>();
            grab.interactionLayers = interactionLayers | MeatInteractionMask;
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.useDynamicAttach = true;
            grab.throwVelocityScale = 0.65f;
        }
    }
}
