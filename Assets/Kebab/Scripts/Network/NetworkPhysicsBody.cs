using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace Brasa.Online
{
    /// <summary>
    /// Objecte fisic en xarxa. Nomes el propietari calcula la fisica; als altres visors es cinematic i segueix
    /// el que arriba per la xarxa. Si tothom el simules, cada visor el veuria caure en un lloc diferent.
    /// Cal que NetworkRigidbody tingui AutoUpdateKinematicState desactivat: aqui decidim nosaltres l'estat cinematic,
    /// perque XRGrabInteractable tambe el canvia mentre s'agafa i els dos es trepitjarien.
    /// </summary>
    [RequireComponent(typeof(NetworkObject), typeof(NetworkTransform), typeof(NetworkRigidbody))]
    public class NetworkPhysicsBody : NetworkBehaviour
    {
        protected Rigidbody Body { get; private set; }
        NetworkRigidbody networkBody;

        /// <summary>Cert si XRI el mou ara mateix en aquest visor (a la ma o al receptacle).</summary>
        protected virtual bool HeldLocally => false;

        protected virtual void Awake()
        {
            Body = GetComponent<Rigidbody>();
            networkBody = GetComponent<NetworkRigidbody>();
        }

        public override void OnNetworkSpawn() => ApplyPhysics();

        protected override void OnOwnershipChanged(ulong previous, ulong current)
        {
            base.OnOwnershipChanged(previous, current);
            ApplyPhysics();
        }

        protected void ApplyPhysics()
        {
            if (!IsSpawned) return;
            if (IsOwner && HeldLocally) return; // mentre esta agafat mana XRI

            networkBody.SetIsKinematic(!IsOwner);
            if (IsOwner) Body.useGravity = true;
        }
    }
}
