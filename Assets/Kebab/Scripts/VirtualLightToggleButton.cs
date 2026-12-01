using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Brasa
{
    /// <summary>
    /// Boto virtual 3D amb XRSimpleInteractable (Apartats 3 i 6):
    /// diferencia els esdeveniments Hover, Select i Activate, i commuta l'estat d'un llum de l'escena.
    /// </summary>
    public sealed class VirtualLightToggleButton : MonoBehaviour
    {
        public Light targetSceneLight;
        public MeshRenderer lampBulbRenderer;
        public MeshRenderer buttonCapRenderer;
        public Transform buttonCapTransform;

        public Material lampOnMaterial;
        public Material lampOffMaterial;
        public Material capIdleMaterial;
        public Material capHoverMaterial;
        public Material capActiveMaterial;

        public bool isLightOn = false;
        public string lastEventReceived = "Idle";

        private XRSimpleInteractable simpleInteractable;
        private Vector3 initialCapLocalPos;

        void Awake()
        {
            simpleInteractable = GetComponent<XRSimpleInteractable>();
            if (buttonCapTransform) initialCapLocalPos = buttonCapTransform.localPosition;
            ApplyLightState(isLightOn);
        }

        void OnEnable()
        {
            if (!simpleInteractable) simpleInteractable = GetComponent<XRSimpleInteractable>();
            if (!simpleInteractable) return;

            simpleInteractable.hoverEntered.AddListener(OnHoverEntered);
            simpleInteractable.hoverExited.AddListener(OnHoverExited);
            simpleInteractable.selectEntered.AddListener(OnSelectEntered);
            simpleInteractable.selectExited.AddListener(OnSelectExited);
            simpleInteractable.activated.AddListener(OnActivated);
        }

        void OnDisable()
        {
            if (!simpleInteractable) return;
            simpleInteractable.hoverEntered.RemoveListener(OnHoverEntered);
            simpleInteractable.hoverExited.RemoveListener(OnHoverExited);
            simpleInteractable.selectEntered.RemoveListener(OnSelectEntered);
            simpleInteractable.selectExited.RemoveListener(OnSelectExited);
            simpleInteractable.activated.RemoveListener(OnActivated);
        }

        public void OnHoverEntered(HoverEnterEventArgs args)
        {
            lastEventReceived = "HoverEntered";
            if (buttonCapRenderer && capHoverMaterial) buttonCapRenderer.sharedMaterial = capHoverMaterial;
        }

        public void OnHoverExited(HoverExitEventArgs args)
        {
            lastEventReceived = "HoverExited";
            if (buttonCapRenderer && capIdleMaterial) buttonCapRenderer.sharedMaterial = capIdleMaterial;
            if (buttonCapTransform) buttonCapTransform.localPosition = initialCapLocalPos;
        }

        public void OnSelectEntered(SelectEnterEventArgs args)
        {
            lastEventReceived = "SelectEntered";
            if (buttonCapTransform && initialCapLocalPos != Vector3.zero)
                buttonCapTransform.localPosition = initialCapLocalPos + new Vector3(0f, -0.016f, 0f);
            ToggleLight();
        }

        public void OnSelectExited(SelectExitEventArgs args)
        {
            lastEventReceived = "SelectExited";
            if (buttonCapTransform && initialCapLocalPos != Vector3.zero)
                buttonCapTransform.localPosition = initialCapLocalPos;
        }

        public void OnActivated(ActivateEventArgs args)
        {
            lastEventReceived = "Activated";
            ToggleLight();
        }

        public void ToggleLight()
        {
            isLightOn = !isLightOn;
            ApplyLightState(isLightOn);
        }

        public void ApplyLightState(bool on)
        {
            isLightOn = on;
            if (targetSceneLight) targetSceneLight.enabled = on;
            if (lampBulbRenderer)
                lampBulbRenderer.sharedMaterial = on ? lampOnMaterial : lampOffMaterial;
            if (buttonCapRenderer)
                buttonCapRenderer.sharedMaterial = on ? (capActiveMaterial ? capActiveMaterial : capHoverMaterial) : capIdleMaterial;
        }
    }
}
