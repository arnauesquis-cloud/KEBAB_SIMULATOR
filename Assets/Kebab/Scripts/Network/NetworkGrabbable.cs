using Unity.Netcode;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Brasa.Online
{
    /// <summary>
    /// Fa que un XRGrabInteractable es pugui agafar i passar entre jugadors.
    ///
    /// 1. En agafar-lo, el visor el mou a l'instant i demana permis al servidor.
    /// 2. El servidor apunta qui el te (holder) i li dona la propietat. Guanya la primera peticio que li arriba.
    /// 3. Al segon se li deixa anar. Mentre algu el te, els altres no el poden seleccionar (no es pot robar).
    /// 4. En deixar-lo anar, l'ultim que l'ha tingut en conserva la propietat i en calcula la fisica, aixi el llancament
    ///    surt amb la velocitat real de la seva ma i sense esperar el servidor.
    ///
    /// Es un IXRSelectFilter: XRI li pregunta cada frame si la seleccio es valida.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class NetworkGrabbable : NetworkPhysicsBody, IXRSelectFilter
    {
        const ulong Nobody = ulong.MaxValue;

        [Tooltip("Objectes que passen al mateix propietari en agafar aquest (les bitlles amb el Cub 03): la col·lisio es calcula en un sol visor.")]
        public NetworkObject[] linkedBodies = new NetworkObject[0];

        // Nomes l'escriu el servidor, que es qui decideix els empats.
        readonly NetworkVariable<ulong> holder = new NetworkVariable<ulong>(Nobody);

        XRGrabInteractable grab;

        public bool IsHeldByAnyone => holder.Value != Nobody;

        protected override bool HeldLocally => grab.isSelected;

        protected override void Awake()
        {
            base.Awake();
            grab = GetComponent<XRGrabInteractable>();
        }

        void OnEnable()
        {
            grab.selectFilters.Add(this);
            grab.selectEntered.AddListener(OnSelectEntered);
            grab.selectExited.AddListener(OnSelectExited);
        }

        void OnDisable()
        {
            grab.selectFilters.Remove(this);
            grab.selectEntered.RemoveListener(OnSelectEntered);
            grab.selectExited.RemoveListener(OnSelectExited);
        }

        public override void OnNetworkSpawn()
        {
            // Si algu el tenia a la ma abans de connectar-se, el servidor no ho sap: comencem de zero.
            CancelSelection();
            base.OnNetworkSpawn();
            if (IsServer) NetworkManager.OnConnectionEvent += OnConnectionEvent;
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager) NetworkManager.OnConnectionEvent -= OnConnectionEvent;
            CancelSelection();
            base.OnNetworkDespawn();
        }

        // ---------------------------------------------------------------- XRI

        public bool canProcess => isActiveAndEnabled;

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            if (!IsSpawned) return true; // sense partida funciona com a l'escena normal

            bool freeOrMine = holder.Value == Nobody || holder.Value == NetworkManager.LocalClientId;
            // El receptacle existeix a tots els visors. Si tots hi encaixessin la peca, la mourien tots alhora:
            // nomes actua el del propietari i els altres veuen el resultat per la xarxa.
            if (interactor is XRSocketInteractor) return IsOwner && freeOrMine;
            return freeOrMine;
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (!IsSpawned || args.interactorObject is XRSocketInteractor) return;
            if (HandCount() == 1) RequestGrabRpc(); // la segona ma (objectes a dues mans) ja no ha de demanar res
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (!IsSpawned) return;
            if (!(args.interactorObject is XRSocketInteractor) && HandCount() == 0) ReleaseRpc();

            // XRI acaba de restaurar l'estat cinematic que hi havia en agafar-lo. Si llavors encara no en erem propietaris,
            // era cinematic i l'objecte es quedaria flotant. Aixo passa abans que XRI apliqui la velocitat de llancament (LateUpdate).
            ApplyPhysics();
        }

        int HandCount()
        {
            int count = 0;
            foreach (var interactor in grab.interactorsSelecting)
                if (!(interactor is XRSocketInteractor)) count++;
            return count;
        }

        void CancelSelection()
        {
            if (grab.isSelected && grab.interactionManager)
                grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
        }

        // ---------------------------------------------------------------- xarxa

        protected override void OnOwnershipChanged(ulong previous, ulong current)
        {
            // Si l'hem perdut (algu l'ha tret del receptacle, per exemple), deixem de moure'l abans de passar-lo a cinematic.
            if (previous == NetworkManager.LocalClientId && current != NetworkManager.LocalClientId) CancelSelection();
            base.OnOwnershipChanged(previous, current);
        }

        [Rpc(SendTo.Server)]
        void RequestGrabRpc(RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (holder.Value != Nobody && holder.Value != sender)
            {
                DenyGrabRpc(RpcTarget.Single(sender, RpcTargetUse.Temp));
                return;
            }
            holder.Value = sender;
            Give(NetworkObject, sender);
            foreach (var body in linkedBodies) Give(body, sender);
        }

        [Rpc(SendTo.Server)]
        void ReleaseRpc(RpcParams rpc = default)
        {
            if (holder.Value == rpc.Receive.SenderClientId) holder.Value = Nobody;
        }

        // Cal avisar explicitament: si qui el te el deixa anar de seguida, holder podria tornar a Nobody abans que aquest visor ho vegi.
        [Rpc(SendTo.SpecifiedInParams)]
        void DenyGrabRpc(RpcParams rpc) => CancelSelection();

        static void Give(NetworkObject target, ulong client)
        {
            if (target && target.IsSpawned && target.OwnerClientId != client) target.ChangeOwnership(client);
        }

        // Si qui el te es desconnecta, queda lliure. La propietat torna sola al servidor gracies a DontDestroyWithOwner.
        void OnConnectionEvent(NetworkManager manager, ConnectionEventData data)
        {
            if (data.EventType == ConnectionEvent.ClientDisconnected && holder.Value == data.ClientId) holder.Value = Nobody;
        }
    }
}
