using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Brasa
{
    /// <summary>
    /// Controla el canvi d'aparenca del Cub 3 (XRGrabInteractable) quan l'usuari hi fa Hover,
    /// el Selecciona/Agafa (Select) o l'Activa (Activate), abans de llancar-lo fisicament.
    /// </summary>
    public sealed class VisualThrowCubeFeedback : MonoBehaviour
    {
        public MeshRenderer cubeRenderer;
        public Material idleMaterial;
        public Material hoverMaterial;
        public Material selectedMaterial;
        public Material activatedMaterial;

        private XRGrabInteractable grabInteractable;

        void Awake()
        {
            if (!cubeRenderer) cubeRenderer = GetComponent<MeshRenderer>();
            grabInteractable = GetComponent<XRGrabInteractable>();
        }

        void OnEnable()
        {
            if (!grabInteractable) grabInteractable = GetComponent<XRGrabInteractable>();
            if (!grabInteractable) return;

            grabInteractable.hoverEntered.AddListener(OnHoverEntered);
            grabInteractable.hoverExited.AddListener(OnHoverExited);
            grabInteractable.selectEntered.AddListener(OnSelectEntered);
            grabInteractable.selectExited.AddListener(OnSelectExited);
            grabInteractable.activated.AddListener(OnActivated);
            grabInteractable.deactivated.AddListener(OnDeactivated);
        }

        void OnDisable()
        {
            if (!grabInteractable) return;
            grabInteractable.hoverEntered.RemoveListener(OnHoverEntered);
            grabInteractable.hoverExited.RemoveListener(OnHoverExited);
            grabInteractable.selectEntered.RemoveListener(OnSelectEntered);
            grabInteractable.selectExited.RemoveListener(OnSelectExited);
            grabInteractable.activated.RemoveListener(OnActivated);
            grabInteractable.deactivated.RemoveListener(OnDeactivated);
        }

        void OnHoverEntered(HoverEnterEventArgs args)
        {
            if (!grabInteractable.isSelected) ApplyStateMaterial(hoverMaterial);
        }

        void OnHoverExited(HoverExitEventArgs args)
        {
            if (!grabInteractable.isSelected) ApplyStateMaterial(idleMaterial);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            ApplyStateMaterial(selectedMaterial);
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            ApplyStateMaterial(grabInteractable.isHovered ? hoverMaterial : idleMaterial);
        }

        void OnActivated(ActivateEventArgs args)
        {
            ApplyStateMaterial(activatedMaterial ? activatedMaterial : selectedMaterial);
        }

        void OnDeactivated(DeactivateEventArgs args)
        {
            ApplyStateMaterial(grabInteractable.isSelected ? selectedMaterial : idleMaterial);
        }

        public void ApplyStateMaterial(Material mat)
        {
            if (cubeRenderer && mat) cubeRenderer.sharedMaterial = mat;
        }
    }
}
