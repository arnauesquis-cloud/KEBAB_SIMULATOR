using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevice = UnityEngine.XR.InputDevice;

namespace Brasa
{
    /// <summary>
    /// Moviment VR d'apuntar i teletransportar-se amb UNA SOLA MÀ (per defecte la mà esquerra)
    /// per a Meta Quest / OpenXR, deixant l'altra mà lliure per agafar objectes i tallar kebab.
    /// </summary>
    public sealed class PointTeleportLocomotion : MonoBehaviour
    {
        public enum TeleportHand
        {
            LeftHand = 0,
            RightHand = 1
        }

        [Header("Referències del Rig VR")]
        public XROrigin origin;
        public Transform leftController;
        public Transform rightController;

        [Header("Mà de teletransport (només 1 mà)")]
        // Només aquesta mà pot apuntar i teletransportar-se; l'altra mà no activa mai el teletransport.
        public TeleportHand teleportHand = TeleportHand.LeftHand;

        [Header("Materials visuals de l'arc i la diana")]
        public Material validArcMaterial;
        public Material invalidArcMaterial;

        [Header("Configuració de l'arc i col·lisions")]
        public float arcSpeed = 6.8f;
        public float arcGravity = 9.81f;
        public int arcSteps = 36;
        public float arcStepTime = 0.035f;
        public float clearanceRadius = 0.24f;

        [Header("Límits d'escena")]
        // Actiu a l'escena del restaurant per no entrar al WC/magatzem tancats; desactivat a l'escena Testing.
        public bool restrictToRestaurantBounds = true;

        private LineRenderer arcRenderer;
        private Transform reticleTransform;

        private XRBaseInteractor leftInteractor;
        private XRBaseInteractor rightInteractor;

        private InputAction leftTriggerAction;
        private InputAction rightTriggerAction;
        private InputAction leftStickAction;
        private InputAction rightStickAction;

        private bool isAiming;
        private bool hasValidTarget;
        private Vector3 currentTargetPoint;
        private Vector3[] arcPoints;

        private static readonly Vector2 LeftPlantPos = new(-5.35f, -4.6f);
        private static readonly Vector2 RightPlantPos = new(5.25f, -4.5f);

        void Awake()
        {
            ResolveReferences();
            arcPoints = new Vector3[arcSteps + 1];
            SetupInputActions();
            CreateVisuals();
            SetVisualsVisible(false);
        }

        void OnEnable()
        {
            leftTriggerAction?.Enable();
            rightTriggerAction?.Enable();
            leftStickAction?.Enable();
            rightStickAction?.Enable();
        }

        void OnDisable()
        {
            leftTriggerAction?.Disable();
            rightTriggerAction?.Disable();
            leftStickAction?.Disable();
            rightStickAction?.Disable();
            isAiming = false;
            hasValidTarget = false;
            SetVisualsVisible(false);
        }

        void OnDestroy()
        {
            leftTriggerAction?.Dispose();
            rightTriggerAction?.Dispose();
            leftStickAction?.Dispose();
            rightStickAction?.Dispose();
        }

        // Busca automàticament l'XROrigin, les mans i els interactors XR si no estan assignats.
        private void ResolveReferences()
        {
            if (!origin) origin = GetComponent<XROrigin>();
            if (!origin) origin = FindFirstObjectByType<XROrigin>();
            if (!origin) return;

            if (!leftController)
                leftController = origin.transform.Find("Camera Offset/LeftHand");
            if (!rightController)
                rightController = origin.transform.Find("Camera Offset/RightHand");

            if (leftController) leftInteractor = leftController.GetComponent<XRBaseInteractor>();
            if (rightController) rightInteractor = rightController.GetComponent<XRBaseInteractor>();
        }

        // Configura les accions d'entrada per llegir el gallet i el joystick.
        private void SetupInputActions()
        {
            leftTriggerAction = new InputAction("LeftTeleportTrigger", InputActionType.Value);
            leftTriggerAction.AddBinding("<XRController>{LeftHand}/trigger");
            leftTriggerAction.AddBinding("<XRController>{LeftHand}/triggerPressed");

            rightTriggerAction = new InputAction("RightTeleportTrigger", InputActionType.Value);
            rightTriggerAction.AddBinding("<XRController>{RightHand}/trigger");
            rightTriggerAction.AddBinding("<XRController>{RightHand}/triggerPressed");

            leftStickAction = new InputAction("LeftTeleportStick", InputActionType.Value);
            leftStickAction.AddBinding("<XRController>{LeftHand}/thumbstick");
            leftStickAction.AddBinding("<XRController>{LeftHand}/primary2DAxis");

            rightStickAction = new InputAction("RightTeleportStick", InputActionType.Value);
            rightStickAction.AddBinding("<XRController>{RightHand}/thumbstick");
            rightStickAction.AddBinding("<XRController>{RightHand}/primary2DAxis");
        }

        // Crea la línia parabòlica (LineRenderer) i la diana circular que es veu a terra.
        private void CreateVisuals()
        {
            if (arcRenderer && reticleTransform) return;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!unlitShader) unlitShader = Shader.Find("Sprites/Default");

            if (!validArcMaterial)
            {
                validArcMaterial = new Material(unlitShader) { name = "TeleportValidRuntime" };
                validArcMaterial.color = new Color(0.87f, 0.66f, 0.25f, 1f);
            }
            if (!invalidArcMaterial)
            {
                invalidArcMaterial = new Material(unlitShader) { name = "TeleportInvalidRuntime" };
                invalidArcMaterial.color = new Color(0.72f, 0.25f, 0.24f, 1f);
            }

            var arcObject = new GameObject("TeleportArc");
            arcObject.transform.SetParent(transform, false);
            arcRenderer = arcObject.AddComponent<LineRenderer>();
            arcRenderer.useWorldSpace = true;
            arcRenderer.widthMultiplier = 0.018f;
            arcRenderer.numCapVertices = 4;
            arcRenderer.numCornerVertices = 4;
            arcRenderer.shadowCastingMode = ShadowCastingMode.Off;
            arcRenderer.receiveShadows = false;
            arcRenderer.lightProbeUsage = LightProbeUsage.Off;
            arcRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            arcRenderer.sharedMaterial = validArcMaterial;

            var reticleRoot = new GameObject("TeleportReticle");
            reticleTransform = reticleRoot.transform;
            reticleTransform.SetParent(transform, false);

            var outerDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            outerDisc.name = "ReticleOuter";
            DestroyImmediate(outerDisc.GetComponent<Collider>());
            outerDisc.transform.SetParent(reticleTransform, false);
            outerDisc.transform.localPosition = new Vector3(0f, 0.006f, 0f);
            outerDisc.transform.localScale = new Vector3(0.46f, 0.004f, 0.46f);
            var outerRenderer = outerDisc.GetComponent<MeshRenderer>();
            outerRenderer.shadowCastingMode = ShadowCastingMode.Off;
            outerRenderer.receiveShadows = false;
            outerRenderer.sharedMaterial = validArcMaterial;

            var innerDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            innerDisc.name = "ReticleInner";
            DestroyImmediate(innerDisc.GetComponent<Collider>());
            innerDisc.transform.SetParent(reticleTransform, false);
            innerDisc.transform.localPosition = new Vector3(0f, 0.011f, 0f);
            innerDisc.transform.localScale = new Vector3(0.16f, 0.004f, 0.16f);
            var innerRenderer = innerDisc.GetComponent<MeshRenderer>();
            innerRenderer.shadowCastingMode = ShadowCastingMode.Off;
            innerRenderer.receiveShadows = false;
            innerRenderer.sharedMaterial = validArcMaterial;
        }

        void Update()
        {
            if (!origin) return;

            // Només llegeix l'entrada de l'única mà assignada al teletransport (per defecte LeftHand).
            int handIndex = teleportHand == TeleportHand.LeftHand ? 0 : 1;
            Transform handTransform = handIndex == 0 ? leftController : rightController;
            if (!handTransform)
            {
                isAiming = false;
                hasValidTarget = false;
                SetVisualsVisible(false);
                return;
            }

            GetHandInput(handIndex, out bool pressed, out bool released, out bool cancelled);

            if (!isAiming)
            {
                if (pressed) isAiming = true;
            }

            if (!isAiming)
            {
                SetVisualsVisible(false);
                return;
            }

            if (cancelled)
            {
                isAiming = false;
                hasValidTarget = false;
                SetVisualsVisible(false);
                return;
            }

            UpdateAimArc(handTransform);

            // En deixar anar el botó sobre un punt vàlid, executa el teletransport.
            if (released)
            {
                if (hasValidTarget)
                {
                    TeleportTo(currentTargetPoint);
                }
                isAiming = false;
                hasValidTarget = false;
                SetVisualsVisible(false);
            }
        }

        // Llegeix joystick i gallet de la mà de teletransport; evita usar el gallet si està agafant un objecte.
        private void GetHandInput(int handIndex, out bool pressed, out bool released, out bool cancelled)
        {
            XRNode node = handIndex == 0 ? XRNode.LeftHand : XRNode.RightHand;
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);

            float triggerVal = 0f;
            Vector2 stickVal = Vector2.zero;

            if (device.isValid)
            {
                if (device.TryGetFeatureValue(CommonUsages.trigger, out float devTrigger))
                    triggerVal = Mathf.Max(triggerVal, devTrigger);
                if (device.TryGetFeatureValue(CommonUsages.triggerButton, out bool devTriggerBtn) && devTriggerBtn)
                    triggerVal = Mathf.Max(triggerVal, 1f);
                if (device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 devStick))
                    stickVal = devStick;
            }

            InputAction trigAct = handIndex == 0 ? leftTriggerAction : rightTriggerAction;
            InputAction stickAct = handIndex == 0 ? leftStickAction : rightStickAction;

            if (trigAct != null)
                triggerVal = Mathf.Max(triggerVal, trigAct.ReadValue<float>());

            if (stickAct != null)
            {
                Vector2 actStick = stickAct.ReadValue<Vector2>();
                if (actStick.sqrMagnitude > stickVal.sqrMagnitude)
                    stickVal = actStick;
            }

            // Si la mà té un objecte agafat o a prop per agafar, el gallet no dispara el teleport (el joystick sí).
            XRBaseInteractor handInteractor = handIndex == 0 ? leftInteractor : rightInteractor;
            if (handInteractor && (handInteractor.hasSelection || handInteractor.hasHover))
            {
                triggerVal = 0f;
            }

            cancelled = stickVal.y < -0.55f;
            pressed = !cancelled && (triggerVal > 0.55f || stickVal.y > 0.55f);
            released = !cancelled && (triggerVal < 0.25f && stickVal.y < 0.25f);
        }

        // Calcula l'arc parabòlic punt per punt i comprova si xoca contra terra transitable.
        private void UpdateAimArc(Transform hand)
        {
            if (arcPoints == null || arcPoints.Length != arcSteps + 1)
                arcPoints = new Vector3[arcSteps + 1];

            Vector3 startPos = hand.position + hand.forward * 0.04f;
            Vector3 velocity = hand.forward * arcSpeed;
            Vector3 gravity = new Vector3(0f, -arcGravity, 0f);

            arcPoints[0] = startPos;
            int pointCount = 1;
            hasValidTarget = false;

            Vector3 prevPoint = startPos;
            for (int i = 1; i <= arcSteps; i++)
            {
                float t = i * arcStepTime;
                Vector3 nextPoint = startPos + velocity * t + 0.5f * gravity * (t * t);

                if (Physics.Linecast(prevPoint, nextPoint, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
                {
                    arcPoints[pointCount++] = hit.point;
                    if (IsValidTeleportPoint(hit))
                    {
                        hasValidTarget = true;
                        currentTargetPoint = new Vector3(hit.point.x, hit.point.y, hit.point.z);
                    }
                    break;
                }

                arcPoints[pointCount++] = nextPoint;
                prevPoint = nextPoint;
            }

            if (arcRenderer)
            {
                arcRenderer.enabled = true;
                arcRenderer.positionCount = pointCount;
                for (int i = 0; i < pointCount; i++)
                {
                    arcRenderer.SetPosition(i, arcPoints[i]);
                }
                arcRenderer.sharedMaterial = hasValidTarget ? validArcMaterial : invalidArcMaterial;
            }

            if (reticleTransform)
            {
                reticleTransform.gameObject.SetActive(hasValidTarget);
                if (hasValidTarget)
                {
                    reticleTransform.position = currentTargetPoint;
                }
            }
        }

        // Comprova que el punt on cau l'arc és terra pla i hi cap el jugador sense xocar amb obstacles.
        private bool IsValidTeleportPoint(RaycastHit hit)
        {
            if (hit.normal.y < 0.75f) return false;
            if (Mathf.Abs(hit.point.y) > 0.08f) return false;

            Vector3 pt = new Vector3(hit.point.x, hit.point.y, hit.point.z);

            if (restrictToRestaurantBounds)
            {
                if (pt.x < -5.65f || pt.x > 5.65f || pt.z < -4.95f || pt.z > 4.95f)
                    return false;

                // Evita entrar al WC i magatzem tancats.
                if (pt.x < -0.70f && pt.z > 3.20f)
                    return false;

                // Evita teletransportar-se dins dels tests de plantes de les cantonades.
                Vector2 pt2D = new Vector2(pt.x, pt.z);
                if (Vector2.Distance(pt2D, LeftPlantPos) < 0.45f || Vector2.Distance(pt2D, RightPlantPos) < 0.45f)
                    return false;
            }

            // Comprova amb una càpsula vertical que no hi ha parets, taules ni cadires al punt de destí.
            Vector3 capsuleBottom = pt + Vector3.up * (clearanceRadius + 0.08f);
            Vector3 capsuleTop = pt + Vector3.up * 1.65f;
            if (Physics.CheckCapsule(capsuleBottom, capsuleTop, clearanceRadius, ~0, QueryTriggerInteraction.Ignore))
                return false;

            return true;
        }

        // Mou l'XROrigin fins al punt de terra escollit mantenint la posició real del cap.
        public void TeleportTo(Vector3 targetFloorPoint)
        {
            if (!origin) ResolveReferences();
            if (!origin) return;

            Vector3 camPos = origin.Camera ? origin.Camera.transform.position : origin.transform.position;
            Vector3 deltaXZ = new Vector3(targetFloorPoint.x - camPos.x, 0f, targetFloorPoint.z - camPos.z);

            origin.transform.position = new Vector3(
                origin.transform.position.x + deltaXZ.x,
                targetFloorPoint.y,
                origin.transform.position.z + deltaXZ.z
            );
        }

        // Mètode d'ajuda per a l'escena Testing: dibuixa l'arc des d'una mà i retorna si el destí és vàlid.
        public bool ProvarArcTeleport(Transform hand, bool executarTeleport, out Vector3 targetPoint)
        {
            ResolveReferences();
            CreateVisuals();
            UpdateAimArc(hand);
            targetPoint = currentTargetPoint;

            if (executarTeleport && hasValidTarget)
            {
                TeleportTo(currentTargetPoint);
                SetVisualsVisible(false);
            }
            return hasValidTarget;
        }

        public void AmagarVisualsTeleport()
        {
            SetVisualsVisible(false);
        }

        private void SetVisualsVisible(bool visible)
        {
            if (arcRenderer) arcRenderer.enabled = visible;
            if (reticleTransform) reticleTransform.gameObject.SetActive(visible && hasValidTarget);
        }
    }
}
