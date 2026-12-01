using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Brasa
{
    /// <summary>
    /// Comportament bàsic del tallador elèctric de kebab en VR:
    /// quan el jugador l'agafa pel mànec i prem el gallet (Activate), la fulla circular gira
    /// i el gatell vermell s'enfonsa lleugerament.
    /// </summary>
    public sealed class TalladorKebabVR : MonoBehaviour
    {
        [Header("Peces mòbils del tallador")]
        public Transform fullaCircular;
        public Transform gatell;

        [Header("Velocitat de gir (graus per segon)")]
        public float velocitatGir = 1800f;

        private XRGrabInteractable grabInteractable;
        private bool enMarxa;
        private Vector3 posicioInicialGatell;

        void Awake()
        {
            grabInteractable = GetComponent<XRGrabInteractable>();
            if (gatell) posicioInicialGatell = gatell.localPosition;
        }

        void OnEnable()
        {
            if (!grabInteractable) grabInteractable = GetComponent<XRGrabInteractable>();
            if (!grabInteractable) return;

            grabInteractable.activated.AddListener(EnPremreGatell);
            grabInteractable.deactivated.AddListener(EnDeixarGatell);
            grabInteractable.selectExited.AddListener(EnDeixarTallador);
        }

        void OnDisable()
        {
            if (!grabInteractable) return;

            grabInteractable.activated.RemoveListener(EnPremreGatell);
            grabInteractable.deactivated.RemoveListener(EnDeixarGatell);
            grabInteractable.selectExited.RemoveListener(EnDeixarTallador);
            AturarMotor();
        }

        void Update()
        {
            // Fa girar la fulla circular al voltant del seu eix Z mentre el motor està en marxa.
            if (enMarxa && fullaCircular)
            {
                fullaCircular.Rotate(0f, 0f, velocitatGir * Time.deltaTime, Space.Self);
            }
        }

        private void EnPremreGatell(ActivateEventArgs args)
        {
            enMarxa = true;
            if (gatell) gatell.localPosition = posicioInicialGatell + new Vector3(0f, 0f, -0.005f);
        }

        private void EnDeixarGatell(DeactivateEventArgs args)
        {
            AturarMotor();
        }

        private void EnDeixarTallador(SelectExitEventArgs args)
        {
            AturarMotor();
        }

        private void AturarMotor()
        {
            enMarxa = false;
            if (gatell) gatell.localPosition = posicioInicialGatell;
        }
    }
}
