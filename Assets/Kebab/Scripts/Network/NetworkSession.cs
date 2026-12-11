using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Brasa.Online
{
    public enum SessionState { Offline, Connecting, Host, Client }

    /// <summary>
    /// Obre, uneix i tanca la partida. Es l'unic script que crida StartHost / StartClient / Shutdown:
    /// la UI i la resta de scripts nomes miren State i Message.
    /// Topologia client-servidor amb host: un dels jugadors es servidor i jugador alhora.
    /// </summary>
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public sealed class NetworkSession : MonoBehaviour
    {
        public const int MaxPlayers = 4;

        public static NetworkSession Instance { get; private set; }

        // Estatic perque el missatge ("s'ha perdut la connexio...") sobrevisqui a la recarrega de l'escena.
        static string lastMessage = "";

        [Tooltip("Port UDP. Ha de ser el mateix als dos aparells i estar permes al tallafoc del host.")]
        [SerializeField] ushort port = 7777;

        NetworkManager network;
        UnityTransport transport;
        IConnectionMethod connection;
        bool leaving;
        bool transportFailed;
        bool quitting;

        public SessionState State { get; private set; } = SessionState.Offline;
        public string Message => lastMessage;
        public ushort Port => port;
        public string Target { get; private set; } = "";
        public event Action Changed;

        public bool InSession => State == SessionState.Host || State == SessionState.Client;
        public int PlayerCount => State == SessionState.Host && network.IsListening ? network.ConnectedClientsIds.Count : 0;
        public ulong RoundTripMs => State == SessionState.Client && network.IsConnectedClient
            ? transport.GetCurrentRtt(NetworkManager.ServerClientId) : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            lastMessage = "";
        }

        void Awake()
        {
            Instance = this;
            network = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            connection = new DirectIpConnection(port);
        }

        void OnEnable()
        {
            network.ConnectionApprovalCallback = Approve;
            network.OnConnectionEvent += OnConnectionEvent;
            network.OnClientStopped += OnClientStopped;
            network.OnTransportFailure += OnTransportFailure;
        }

        void OnDisable()
        {
            // Deixem d'escoltar aqui i no a OnDestroy: NetworkManager.OnDestroy fa el seu Shutdown i, si encara
            // l'escoltessim, intentariem recarregar l'escena mentre es tanca el joc.
            network.ConnectionApprovalCallback = null;
            network.OnConnectionEvent -= OnConnectionEvent;
            network.OnClientStopped -= OnClientStopped;
            network.OnTransportFailure -= OnTransportFailure;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnApplicationQuit() => quitting = true;

        /// <summary>Punt d'entrada per a Relay: canvia com es connecta sense canviar res mes.</summary>
        public void UseConnectionMethod(IConnectionMethod method)
        {
            if (State == SessionState.Offline) connection = method;
        }

        public async void StartHost()
        {
            if (State != SessionState.Offline) return;
            SetState(SessionState.Connecting, "Obrint la partida…");
            string error = await Prepare(connection.PrepareHostAsync(transport));
            if (!this || State != SessionState.Connecting) return; // han premut Desconnectar mentre esperavem

            if (error == null && !network.StartHost())
                error = $"No s'ha pogut obrir el port UDP {port}. Hi ha una altra partida oberta?";
            if (error != null) SetState(SessionState.Offline, error);
            else SetState(SessionState.Host, "Partida oberta");
        }

        public async void StartClient(string target)
        {
            if (State != SessionState.Offline) return;
            Target = (target ?? "").Trim();
            SetState(SessionState.Connecting, "Connectant amb " + Target + "…");
            string error = await Prepare(connection.PrepareClientAsync(transport, Target));
            if (!this || State != SessionState.Connecting) return;

            if (error == null && !network.StartClient())
                error = "No s'ha pogut iniciar el client";
            if (error != null) SetState(SessionState.Offline, error);
            // Si tot va be passarem a Client quan el host ens accepti (OnConnectionEvent).
        }

        public void Leave()
        {
            if (State == SessionState.Offline) return;
            leaving = true;
            if (network.IsListening) network.Shutdown(); // acabara cridant OnClientStopped
            else Finish("Desconnectat");
        }

        static async Task<string> Prepare(Task<string> task)
        {
            try { return await task; }
            catch (Exception e)
            {
                Debug.LogException(e);
                return "Error de connexió: " + e.Message;
            }
        }

        // S'executa al servidor per a cada jugador que vol entrar (tambe per al mateix host).
        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool free = network.ConnectedClientsIds.Count < MaxPlayers;
            response.Approved = free;
            response.CreatePlayerObject = free;
            if (!free) response.Reason = "La partida és plena";
        }

        void OnConnectionEvent(NetworkManager manager, ConnectionEventData data)
        {
            if (data.EventType == ConnectionEvent.ClientConnected && !manager.IsServer && data.ClientId == manager.LocalClientId)
                SetState(SessionState.Client, "Connectat amb " + Target);
            else
                Changed?.Invoke(); // ha entrat o sortit algu: la UI actualitza el nombre de jugadors
        }

        void OnTransportFailure() => transportFailed = true;

        // NGO el crida sempre que s'acaba la sessio local: ho hem demanat, el host ha tancat o no s'ha pogut connectar.
        void OnClientStopped(bool wasHost)
        {
            // Si el host ens ha rebutjat, aqui hi ha el seu motiu ("La partida és plena"). Els textos tecnics d'NGO no els ensenyem.
            string reason = network.DisconnectReason ?? "";
            if (reason.StartsWith("[")) reason = "";

            if (leaving) Finish("Desconnectat");
            else if (transportFailed) Finish("Error de xarxa");
            else if (reason.Length > 0) Finish(reason);
            else if (State == SessionState.Connecting) Finish($"No s'ha pogut connectar amb {Target}:{port}");
            else Finish("S'ha perdut la connexió amb el host");
        }

        void Finish(string message)
        {
            bool wasPlaying = InSession;
            leaving = transportFailed = false;
            SetState(SessionState.Offline, message);

            // Si hem arribat a jugar, els objectes poden haver quedat moguts o sense fisica. Recarregar l'escena ho deixa tot
            // com al principi. NetworkManager viu a DontDestroyOnLoad: si no el destruim, la recarrega en crearia un de duplicat.
            if (wasPlaying && !quitting) ReloadScene(gameObject);
        }

        // Estatic perque continua quan aquest objecte ja no existeix. Esperem que s'hagi destruit de veritat abans de carregar:
        // si el NetworkManager nou naixes amb el vell encara viu, NetworkManager.Singleton acabaria sent null.
        static async void ReloadScene(GameObject oldManager)
        {
            int scene = SceneManager.GetActiveScene().buildIndex;
            Destroy(oldManager);
            while (oldManager) await Awaitable.NextFrameAsync();
            SceneManager.LoadScene(scene);
        }

        void SetState(SessionState state, string message)
        {
            State = state;
            lastMessage = message;
            Debug.Log($"BRASA_ONLINE: {state} · {message}");
            Changed?.Invoke();
        }
    }
}
