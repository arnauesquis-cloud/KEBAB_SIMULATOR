using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevice = UnityEngine.XR.InputDevice;

namespace Brasa
{
    /// <summary>
    /// Gestiona el canvi dins del joc entre Mode Mando (Controlador Quest 3) i Mode Ma (Ma VR 3D).
    /// - En Mode Mando: es mostren els mandos Quest 3 ben orientats i el raig de teletransport (RightHand).
    /// - En Mode Ma: es mostren les mans 3D animades (tanquen els dits amb el Grip/Trigger) i s'activa
    ///   XRDirectInteractor per agafar objectes del mapa amb les mans.
    /// Es pot canviar en qualsevol moment prement el boto A/X (primaryButton) del mando, la tecla H,
    /// o el boto fisic/virtual dins del joc.
    /// </summary>
    public sealed class HandControllerModeSwitcher : MonoBehaviour
    {
        public enum VisualMode
        {
            Controller = 0,
            Hand = 1
        }

        [Header("Estat actual")]
        public VisualMode currentMode = VisualMode.Controller;

        [Header("Referencies de les mans")]
        public TrackedControllerVisual leftHandVisual;
        public TrackedControllerVisual rightHandVisual;
        public XRDirectInteractor leftDirectInteractor;
        public XRDirectInteractor rightDirectInteractor;
        public XRRayInteractor rightTeleportRay;

        [Header("Indicador del boto dins del joc (opcional)")]
        public MeshRenderer toggleButtonRenderer;
        public Material controllerModeMat;
        public Material handModeMat;
        public Text modeLabelText;

        private InputAction toggleLeftPrimary;
        private InputAction toggleRightPrimary;
        private InputAction keyboardToggle;
        private bool prevLeftPrimary;
        private bool prevRightPrimary;

        void Awake()
        {
            ResolveReferences();
            SetupInputs();
            ApplyMode(currentMode);
        }

        void OnEnable()
        {
            toggleLeftPrimary?.Enable();
            toggleRightPrimary?.Enable();
            keyboardToggle?.Enable();
            ApplyMode(currentMode);
        }

        void OnDisable()
        {
            toggleLeftPrimary?.Disable();
            toggleRightPrimary?.Disable();
            keyboardToggle?.Disable();
        }

        void OnDestroy()
        {
            toggleLeftPrimary?.Dispose();
            toggleRightPrimary?.Dispose();
            keyboardToggle?.Dispose();
        }

        void ResolveReferences()
        {
            var leftT = transform.Find("Camera Offset/LeftHand");
            var rightT = transform.Find("Camera Offset/RightHand");

            if (leftT)
            {
                if (!leftHandVisual) leftHandVisual = leftT.GetComponent<TrackedControllerVisual>();
                if (!leftDirectInteractor) leftDirectInteractor = leftT.GetComponent<XRDirectInteractor>();
            }
            if (rightT)
            {
                if (!rightHandVisual) rightHandVisual = rightT.GetComponent<TrackedControllerVisual>();
                if (!rightDirectInteractor) rightDirectInteractor = rightT.GetComponent<XRDirectInteractor>();
                if (!rightTeleportRay)
                {
                    var tpObj = rightT.Find("Teleport Ray Interactor");
                    if (tpObj) rightTeleportRay = tpObj.GetComponent<XRRayInteractor>();
                }
            }
        }

        void SetupInputs()
        {
            // Boto B (RightHand) i boto Y (LeftHand) = secondaryButton a Meta Quest / OpenXR
            toggleLeftPrimary = new InputAction("ToggleModeLeftB_Y", InputActionType.Button);
            toggleLeftPrimary.AddBinding("<XRController>{LeftHand}/secondaryButton");
            toggleLeftPrimary.performed += _ => ToggleMode();

            toggleRightPrimary = new InputAction("ToggleModeRightB_Y", InputActionType.Button);
            toggleRightPrimary.AddBinding("<XRController>{RightHand}/secondaryButton");
            toggleRightPrimary.performed += _ => ToggleMode();

            keyboardToggle = new InputAction("ToggleModeKey", InputActionType.Button);
            keyboardToggle.AddBinding("<Keyboard>/h");
            keyboardToggle.performed += _ => ToggleMode();
        }

        void Update()
        {
            // Fallback directe via UnityEngine.XR.InputDevices (boto B / Y = secondaryButton)
            CheckDeviceSecondaryButton(XRNode.LeftHand, ref prevLeftPrimary);
            CheckDeviceSecondaryButton(XRNode.RightHand, ref prevRightPrimary);
        }

        void CheckDeviceSecondaryButton(XRNode node, ref bool prevPressed)
        {
            InputDevice dev = InputDevices.GetDeviceAtXRNode(node);
            bool pressed = dev.isValid && dev.TryGetFeatureValue(CommonUsages.secondaryButton, out bool val) && val;
            if (pressed && !prevPressed)
            {
                ToggleMode();
            }
            prevPressed = pressed;
        }

        public void ToggleMode()
        {
            ApplyMode(currentMode == VisualMode.Controller ? VisualMode.Hand : VisualMode.Controller);
        }

        public void SetModeController() => ApplyMode(VisualMode.Controller);
        public void SetModeHand() => ApplyMode(VisualMode.Hand);

        public void ApplyMode(VisualMode mode)
        {
            currentMode = mode;
            bool isHand = (mode == VisualMode.Hand);

            if (leftHandVisual) leftHandVisual.SetHandMode(isHand);
            if (rightHandVisual) rightHandVisual.SetHandMode(isHand);

            // En Mode Ma activem XRDirectInteractor per agafar objectes del mapa amb les mans
            if (leftDirectInteractor) leftDirectInteractor.enabled = isHand;
            if (rightDirectInteractor) rightDirectInteractor.enabled = isHand;

            // El teletransport (nomes RightHand) s'activa en Mode Mando per evitar conflictes en agafar objectes
            if (rightTeleportRay)
            {
                rightTeleportRay.enabled = !isHand;
                var lr = rightTeleportRay.GetComponent<LineRenderer>();
                if (lr) lr.enabled = !isHand;
            }

            // Actualitza el boto fisic/UI dins de l'escena si existeix
            if (toggleButtonRenderer)
            {
                var mat = isHand ? handModeMat : controllerModeMat;
                if (mat) toggleButtonRenderer.sharedMaterial = mat;
            }
            if (modeLabelText)
            {
                modeLabelText.text = isHand
                    ? "MODE ACTUAL: MÀ VR\n(Agafar objectes del mapa)\nPrem per passar a MANDO"
                    : "MODE ACTUAL: MANDO\n(Teletransport)\nPrem per passar a MÀ VR";
            }
        }
    }
}
