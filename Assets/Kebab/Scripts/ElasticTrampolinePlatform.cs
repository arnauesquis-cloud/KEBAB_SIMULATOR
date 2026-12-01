using Unity.XR.CoreUtils;
using UnityEngine;

namespace Brasa
{
    /// <summary>
    /// Trampoli / plataforma elastica per a l'escena Testing de locomocio VR.
    /// S'activa quan el jugador (XROrigin / CharacterController) o un Rigidbody hi entra en contacte,
    /// comprimint la superficie elastica i impulsant el jugador cap amunt.
    /// </summary>
    public sealed class ElasticTrampolinePlatform : MonoBehaviour
    {
        [Header("Parametres d'impuls elastic")]
        public float launchVerticalSpeed = 6.2f;
        public Vector3 horizontalLaunchVelocity = new Vector3(0f, 0f, 1.35f);
        public float gravity = 9.81f;
        public float cooldown = 0.65f;

        [Header("Referencies visuals")]
        public Transform elasticPadVisual;

        private XROrigin activeOrigin;
        private CharacterController activeController;
        private Vector3 currentVelocity;
        private bool isPlayerAirborne;
        private float lastBounceTime = -10f;
        private Vector3 initialPadLocalPos;
        private Vector3 initialPadLocalScale;
        private float springAnimTimer;

        void Awake()
        {
            if (elasticPadVisual)
            {
                initialPadLocalPos = elasticPadVisual.localPosition;
                initialPadLocalScale = elasticPadVisual.localScale;
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (Time.time - lastBounceTime < cooldown) return;

            var origin = other.GetComponentInParent<XROrigin>();
            if (origin)
            {
                TriggerPlayerBounce(origin);
                return;
            }

            if (other.attachedRigidbody && !other.attachedRigidbody.isKinematic)
            {
                Vector3 vel = other.attachedRigidbody.linearVelocity;
                vel.y = launchVerticalSpeed;
                other.attachedRigidbody.linearVelocity = vel + transform.TransformDirection(horizontalLaunchVelocity * 0.4f);
                springAnimTimer = 0.45f;
                lastBounceTime = Time.time;
            }
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var origin = hit.controller.GetComponentInParent<XROrigin>();
            if (origin && Time.time - lastBounceTime >= cooldown)
            {
                TriggerPlayerBounce(origin);
            }
        }

        public void TriggerPlayerBounce(XROrigin origin)
        {
            if (!origin) return;
            activeOrigin = origin;
            activeController = origin.GetComponent<CharacterController>();
            currentVelocity = transform.TransformDirection(horizontalLaunchVelocity) + Vector3.up * launchVerticalSpeed;
            isPlayerAirborne = true;
            springAnimTimer = 0.45f;
            lastBounceTime = Time.time;
        }

        void Update()
        {
            // Detection per proximitat al coixi elastic si el CharacterController hi passa per sobre
            if (!isPlayerAirborne && Time.time - lastBounceTime >= cooldown)
            {
                if (!activeOrigin) activeOrigin = FindFirstObjectByType<XROrigin>();
                if (activeOrigin)
                {
                    Vector3 playerPos = activeOrigin.Camera
                        ? new Vector3(activeOrigin.Camera.transform.position.x, activeOrigin.transform.position.y, activeOrigin.Camera.transform.position.z)
                        : activeOrigin.transform.position;
                    Vector3 padCenter = transform.position + Vector3.up * 0.25f;
                    float horizDist = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(padCenter.x, padCenter.z));
                    if (horizDist < 0.72f && Mathf.Abs(playerPos.y - transform.position.y) < 0.45f)
                    {
                        TriggerPlayerBounce(activeOrigin);
                    }
                }
            }

            if (isPlayerAirborne && activeOrigin)
            {
                StepAirborneMotion(Time.deltaTime);
            }

            if (elasticPadVisual && springAnimTimer > 0f)
            {
                springAnimTimer = Mathf.Max(0f, springAnimTimer - Time.deltaTime);
                float phase = (0.45f - springAnimTimer) / 0.45f;
                float wave = Mathf.Sin(phase * Mathf.PI * 3.5f) * Mathf.Exp(-phase * 3.2f);
                elasticPadVisual.localPosition = initialPadLocalPos + new Vector3(0f, wave * 0.09f, 0f);
                elasticPadVisual.localScale = new Vector3(
                    initialPadLocalScale.x * (1f - wave * 0.08f),
                    initialPadLocalScale.y * (1f + wave * 0.25f),
                    initialPadLocalScale.z * (1f - wave * 0.08f));
            }
        }

        public void StepAirborneMotion(float dt)
        {
            if (!isPlayerAirborne || !activeOrigin) return;

            Vector3 displacement = currentVelocity * dt;
            currentVelocity += Vector3.down * (gravity * dt);

            if (activeController && activeController.enabled)
            {
                CollisionFlags flags = activeController.Move(displacement);
                if ((flags & CollisionFlags.Below) != 0 && currentVelocity.y <= 0f)
                {
                    isPlayerAirborne = false;
                    currentVelocity = Vector3.zero;
                }
            }
            else
            {
                activeOrigin.transform.position += displacement;
                if (activeOrigin.transform.position.y <= 0f && currentVelocity.y < 0f)
                {
                    Vector3 p = activeOrigin.transform.position;
                    p.y = 0f;
                    activeOrigin.transform.position = p;
                    isPlayerAirborne = false;
                    currentVelocity = Vector3.zero;
                }
            }
        }
    }
}
