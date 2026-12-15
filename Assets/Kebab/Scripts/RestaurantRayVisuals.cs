using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace Brasa
{
    public sealed class RestaurantRayVisuals : MonoBehaviour
    {
        public XRRayInteractor grabRay;
        public XRInteractorLineVisual grabLine;
        public XRRayInteractor teleportRay;
        public XRInteractorLineVisual teleportLine;
        public LineRenderer teleportRenderer;
        public Material validTeleportMaterial;
        public Material blockedTeleportMaterial;

        void Update()
        {
            bool aiming = teleportRay && teleportRay.selectInput.ReadIsPerformed();
            grabLine.enabled = !aiming && grabRay.hasHover && !grabRay.hasSelection;
            if (!teleportRay) return;

            teleportLine.enabled = aiming;
            if (aiming)
                teleportRenderer.sharedMaterial = teleportRay.hasHover ? validTeleportMaterial : blockedTeleportMaterial;
        }
    }
}
