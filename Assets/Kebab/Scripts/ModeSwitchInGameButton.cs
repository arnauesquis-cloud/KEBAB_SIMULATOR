using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Brasa
{
    /// <summary>
    /// Boto dins del joc (accessible tant per XRSimpleInteractable com per boto UI World Space)
    /// que commuta entre Mode Mando i Mode Ma VR a l'escena actual.
    /// </summary>
    public sealed class ModeSwitchInGameButton : MonoBehaviour
    {
        public HandControllerModeSwitcher switcher;
        public Button uiButton;

        private XRSimpleInteractable simpleInteractable;

        void Awake()
        {
            if (!switcher) switcher = FindFirstObjectByType<HandControllerModeSwitcher>();
            simpleInteractable = GetComponent<XRSimpleInteractable>();
        }

        void OnEnable()
        {
            if (!switcher) switcher = FindFirstObjectByType<HandControllerModeSwitcher>();
            if (!simpleInteractable) simpleInteractable = GetComponent<XRSimpleInteractable>();

            if (simpleInteractable)
            {
                simpleInteractable.selectEntered.AddListener(OnXRSelected);
                simpleInteractable.activated.AddListener(OnXRActivated);
            }
            if (uiButton)
            {
                uiButton.onClick.RemoveListener(TriggerSwitch);
                uiButton.onClick.AddListener(TriggerSwitch);
            }
        }

        void OnDisable()
        {
            if (simpleInteractable)
            {
                simpleInteractable.selectEntered.RemoveListener(OnXRSelected);
                simpleInteractable.activated.RemoveListener(OnXRActivated);
            }
            if (uiButton)
            {
                uiButton.onClick.RemoveListener(TriggerSwitch);
            }
        }

        void OnXRSelected(SelectEnterEventArgs args) => TriggerSwitch();
        void OnXRActivated(ActivateEventArgs args) => TriggerSwitch();

        public void TriggerSwitch()
        {
            if (!switcher) switcher = FindFirstObjectByType<HandControllerModeSwitcher>();
            if (switcher) switcher.ToggleMode();
        }
    }
}
