using Unity.Netcode;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace Brasa.Online
{
    /// <summary>
    /// En connectar-se, col·loca el jugador local al seu punt perque no apareguin tots al mateix lloc.
    /// Nomes mou el rig d'aquest visor: la posicio dels altres arriba pel seu avatar.
    /// </summary>
    public sealed class LocalSpawnPoint : MonoBehaviour
    {
        public Transform[] points;

        NetworkSession session;
        bool placed;

        void Start()
        {
            session = NetworkSession.Instance;
            if (session) session.Changed += OnSessionChanged;
        }

        void OnDestroy()
        {
            if (session) session.Changed -= OnSessionChanged;
        }

        // El host (id 0) sempre al primer punt. Els ids dels clients no es reutilitzen en reconnectar (1, 2, 3…),
        // per aixo donem voltes nomes entre els punts que queden i mai sobre el del host.
        static int IndexFor(ulong clientId, int count)
        {
            return clientId == 0 || count == 1 ? 0 : 1 + (int)((clientId - 1) % (ulong)(count - 1));
        }

        void OnSessionChanged()
        {
            if (!session.InSession) { placed = false; return; }
            if (placed || points == null || points.Length == 0) return;
            placed = true;

            var point = points[IndexFor(NetworkManager.Singleton.LocalClientId, points.Length)];
            var rig = FindFirstObjectByType<XROrigin>();
            // Fem servir el teletransport d'XRI i no transform.position perque el rig te CharacterController,
            // que pot tornar el jugador al lloc anterior.
            var provider = rig ? rig.GetComponentInChildren<TeleportationProvider>() : null;
            if (!provider) return;
            provider.QueueTeleportRequest(new TeleportRequest
            {
                destinationPosition = point.position,
                destinationRotation = point.rotation,
                matchOrientation = MatchOrientation.TargetUpAndForward
            });
        }
    }
}
