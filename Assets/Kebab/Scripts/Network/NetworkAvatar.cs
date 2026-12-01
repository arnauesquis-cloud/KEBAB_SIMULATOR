using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace Brasa.Online
{
    /// <summary>
    /// Cos visible d'un jugador: cap i dues mans. Cada jugador copia la posicio del seu visor i comandaments al seu
    /// propi avatar; els NetworkTransform (autoritat del propietari) l'envien als altres.
    /// El XR Origin no es sincronitza: la locomocio es local i sense latencia, i nomes viatja el resultat.
    /// </summary>
    public sealed class NetworkAvatar : NetworkBehaviour
    {
        // Per sobre d'aquesta distancia en un sol frame es un teletransport: no s'ha d'interpolar, o els altres
        // veurien l'avatar travessar l'escena volant.
        const float TeleportDistance = 0.5f;

        // Un comandament sense seguiment es queda exactament a l'origen del rig (al terra).
        const float UntrackedDistance = 0.001f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color[] PlayerColors =
        {
            new Color(.87f, .66f, .25f), new Color(.20f, .60f, .72f), new Color(.72f, .30f, .28f), new Color(.45f, .65f, .32f)
        };

        public NetworkTransform head;
        public NetworkTransform leftHand;
        public NetworkTransform rightHand;
        [Tooltip("Peces que prenen el color del jugador.")]
        public Renderer[] tinted;

        // L'escriu el propietari: bit 0 = ma esquerra seguida, bit 1 = ma dreta seguida.
        readonly NetworkVariable<byte> trackedHands = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        Transform headSource;
        Transform leftSource;
        Transform rightSource;
        Vector3 lastHeadPosition;
        bool firstFrame = true;

        public override void OnNetworkSpawn()
        {
            Tint();
            if (IsOwner)
            {
                // No veiem el nostre avatar: el cap ens taparia la camera per dins i les mans ja les dibuixa el rig local.
                foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                FindRig();
            }
            else
            {
                trackedHands.OnValueChanged += OnTrackedHandsChanged;
                ShowHands(trackedHands.Value);
            }
        }

        public override void OnNetworkDespawn()
        {
            trackedHands.OnValueChanged -= OnTrackedHandsChanged;
        }

        void FindRig()
        {
            var rig = FindFirstObjectByType<XROrigin>();
            if (!rig)
            {
                Debug.LogError("NetworkAvatar: no hi ha cap XR Origin a l'escena");
                return;
            }
            var offset = rig.CameraFloorOffsetObject.transform;
            headSource = rig.Camera.transform;
            leftSource = offset.Find("LeftHand");
            rightSource = offset.Find("RightHand");
        }

        // LateUpdate: el TrackedPoseDriver i la locomocio ja han mogut el rig en aquest frame.
        void LateUpdate()
        {
            if (!IsSpawned || !IsOwner || !headSource) return;

            bool teleported = firstFrame || (headSource.position - lastHeadPosition).sqrMagnitude > TeleportDistance * TeleportDistance;
            firstFrame = false;
            lastHeadPosition = headSource.position;

            Follow(head, headSource, teleported);
            Follow(leftHand, leftSource, teleported);
            Follow(rightHand, rightSource, teleported);

            byte mask = (byte)((IsTracked(leftSource) ? 1 : 0) | (IsTracked(rightSource) ? 2 : 0));
            if (trackedHands.Value != mask) trackedHands.Value = mask;
        }

        static void Follow(NetworkTransform part, Transform source, bool teleported)
        {
            if (!source) return;
            if (teleported) part.Teleport(source.position, source.rotation, part.transform.localScale);
            else part.transform.SetPositionAndRotation(source.position, source.rotation);
        }

        static bool IsTracked(Transform hand)
        {
            return hand && hand.localPosition.sqrMagnitude > UntrackedDistance * UntrackedDistance;
        }

        void OnTrackedHandsChanged(byte previous, byte current) => ShowHands(current);

        void ShowHands(byte mask)
        {
            SetVisible(leftHand, (mask & 1) != 0);
            SetVisible(rightHand, (mask & 2) != 0);
        }

        // Amaguem els renderers i no el GameObject: NGO no admet NetworkBehaviours en objectes desactivats.
        static void SetVisible(NetworkTransform part, bool visible)
        {
            foreach (var r in part.GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
        }

        // MaterialPropertyBlock i no material.color: no crea una copia del material per a cada jugador.
        void Tint()
        {
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, PlayerColors[(int)(OwnerClientId % (ulong)PlayerColors.Length)]);
            foreach (var r in tinted) r.SetPropertyBlock(block);
        }
    }
}
