using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Brasa
{
    /// <summary>
    /// Acciona la fulla i talla una ració quan toca un rostidor amb el motor encès.
    /// </summary>
    public sealed class TalladorKebabVR : MonoBehaviour
    {
        [Header("Peces mòbils del tallador")]
        public Transform fullaCircular;
        public Transform gatell;
        public Transform caraDeTall;
        public DonerMeatStation[] rostidors;

        [Header("Velocitat de gir (graus per segon)")]
        public float velocitatGir = 1800f;

        private XRGrabInteractable grabInteractable;
        private bool enMarxa;
        private Vector3 posicioInicialGatell;
        private HapticImpulsePlayer haptics;
        private DonerMeatStation rostidorEnContacte;
        private float tempsDeContacte;
        private const float TempsPerTallar = 0.18f;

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

        void FixedUpdate()
        {
            if (!enMarxa || !caraDeTall || rostidors == null)
                return;

            foreach (var rostidor in rostidors)
            {
                if (!rostidor || !rostidor.CanCutAt(caraDeTall))
                    continue;

                if (rostidor != rostidorEnContacte)
                {
                    rostidorEnContacte = rostidor;
                    tempsDeContacte = 0f;
                }

                tempsDeContacte += Time.fixedDeltaTime;
                if (tempsDeContacte >= TempsPerTallar)
                {
                    rostidor.DropPortion();
                    tempsDeContacte = 0f;
                    if (haptics) haptics.SendHapticImpulse(0.42f, 0.10f);
                }
                return;
            }

            rostidorEnContacte = null;
            tempsDeContacte = 0f;
        }

        private void EnPremreGatell(ActivateEventArgs args)
        {
            if (args.interactorObject is not IXRSelectInteractor interactor || !grabInteractable.IsSelected(interactor))
                return;

            enMarxa = true;
            haptics = args.interactorObject.transform.GetComponentInParent<HapticImpulsePlayer>();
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
            haptics = null;
            rostidorEnContacte = null;
            tempsDeContacte = 0f;
            if (gatell) gatell.localPosition = posicioInicialGatell;
        }
    }
}
