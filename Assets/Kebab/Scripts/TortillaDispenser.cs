using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Brasa
{
    public sealed class TortillaDispenser : MonoBehaviour
    {
        public const int TortillaInteractionLayer = 4;
        public const int TortillaInteractionMask = 1 << TortillaInteractionLayer;

        [SerializeField] Transform supplyPoint;
        [SerializeField] XRGrabInteractable tortillaPrefab;
        [SerializeField] XRGrabInteractable availableTortilla;

        public void Configure(Transform point, XRGrabInteractable prefab, XRGrabInteractable initialTortilla)
        {
            supplyPoint = point;
            tortillaPrefab = prefab;
            availableTortilla = initialTortilla;
        }

        void LateUpdate()
        {
            if (availableTortilla &&
                (availableTortilla.transform.position - supplyPoint.position).sqrMagnitude < 0.29f * 0.29f)
                return;

            availableTortilla = Instantiate(tortillaPrefab, supplyPoint.position, supplyPoint.rotation);
            availableTortilla.name = tortillaPrefab.name;
        }
    }
}
