using UnityEngine;
using UnityEngine.UI;

namespace Brasa.Online
{
    /// <summary>
    /// Panell World Space per obrir o unir-se a la partida. Nomes parla amb NetworkSession.
    /// Porta teclat numeric propi perque dins del visor no hi ha teclat fisic.
    /// </summary>
    public sealed class NetworkMenuUI : MonoBehaviour
    {
        const string SavedAddressKey = "brasa.online.lastAddress";
        const int MaxAddressLength = 15; // 255.255.255.255
        const float RefreshSeconds = 0.5f;

        [Tooltip("IP del host que surt escrita la primera vegada. Despres es recorda l'ultima que ha funcionat.")]
        public string defaultHostAddress = "192.168.1.10";

        public Button hostButton;
        public Button joinButton;
        public Button leaveButton;
        public Text statusText;
        public Text addressText;
        public Button[] keyButtons;
        [Tooltip("Que escriu cada tecla, en el mateix ordre que keyButtons. DEL esborra.")]
        public string[] keyValues;

        string address;
        string localAddress = LocalAddress.Unknown;
        float nextRefresh;
        SessionState shownState;

        void Start()
        {
            address = PlayerPrefs.GetString(SavedAddressKey, defaultHostAddress);
            localAddress = LocalAddress.Find();
            hostButton.onClick.AddListener(OnHost);
            joinButton.onClick.AddListener(OnJoin);
            leaveButton.onClick.AddListener(OnLeave);
            for (int i = 0; i < keyButtons.Length; i++)
            {
                string value = keyValues[i]; // copia local: si no, totes les tecles escriurien l'ultim valor
                keyButtons[i].onClick.AddListener(() => PressKey(value));
            }
            Refresh();
        }

        void Update()
        {
            // Mig segon es suficient per al nombre de jugadors i el ping; canviar textos cada frame reconstruiria el Canvas.
            if (Time.unscaledTime >= nextRefresh) Refresh();
        }

        void OnHost()
        {
            localAddress = LocalAddress.Find(); // la WiFi pot haver canviat des que s'ha obert l'escena
            if (NetworkSession.Instance) NetworkSession.Instance.StartHost();
            Refresh();
        }

        void OnJoin()
        {
            if (NetworkSession.Instance) NetworkSession.Instance.StartClient(address);
            Refresh();
        }

        void OnLeave()
        {
            if (NetworkSession.Instance) NetworkSession.Instance.Leave();
            Refresh();
        }

        public void PressKey(string value)
        {
            if (value == "DEL")
                address = address.Length > 0 ? address.Substring(0, address.Length - 1) : "";
            else if (address.Length < MaxAddressLength)
                address += value;
            Refresh();
        }

        void Refresh()
        {
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            var session = NetworkSession.Instance;
            if (!session) return;

            if (session.State == SessionState.Client && shownState != SessionState.Client)
            {
                PlayerPrefs.SetString(SavedAddressKey, session.Target);
                PlayerPrefs.Save();
            }
            shownState = session.State;

            bool offline = session.State == SessionState.Offline;
            hostButton.interactable = offline;
            joinButton.interactable = offline && DirectIpConnection.IsIPv4(address);
            leaveButton.interactable = !offline;
            foreach (var key in keyButtons) key.interactable = offline;

            addressText.text = address.Length > 0 ? address : "IP del host";
            statusText.text = Describe(session);
        }

        string Describe(NetworkSession session)
        {
            switch (session.State)
            {
                case SessionState.Connecting:
                    return session.Message;
                case SessionState.Host:
                    return $"HOST ACTIU\nLa meva IP: {localAddress}\nPort UDP: {session.Port}\nJugadors: {session.PlayerCount}/{NetworkSession.MaxPlayers}";
                case SessionState.Client:
                    return $"CONNECTAT\nHost: {session.Target}:{session.Port}\nPing: {session.RoundTripMs} ms";
                default:
                    return $"DESCONNECTAT\nLa meva IP: {localAddress}\n{session.Message}";
            }
        }
    }
}
