using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;

namespace Brasa.Online
{
    /// <summary>Connexio directa per IP i port UDP dins de la mateixa xarxa local.</summary>
    public sealed class DirectIpConnection : IConnectionMethod
    {
        // 0.0.0.0 = escoltar a totes les targetes de xarxa. Amb 127.0.0.1 nomes ens veuria el nostre propi PC.
        public const string AnyAddress = "0.0.0.0";

        readonly ushort port;
        readonly string listenAddress;

        public DirectIpConnection(ushort port, string listenAddress = AnyAddress)
        {
            this.port = port;
            this.listenAddress = listenAddress;
        }

        public Task<string> PrepareHostAsync(UnityTransport transport)
        {
            ApplyTimeouts(transport);
            // true = ignora els arguments -ip/-port de UnityTransport: mana el que diu el panell.
            transport.SetConnectionData(true, "127.0.0.1", port, listenAddress);
            return Task.FromResult<string>(null);
        }

        public Task<string> PrepareClientAsync(UnityTransport transport, string target)
        {
            if (!IsIPv4(target))
                return Task.FromResult("IP no vàlida: " + target);
            ApplyTimeouts(transport);
            transport.SetConnectionData(true, target, port);
            return Task.FromResult<string>(null);
        }

        static void ApplyTimeouts(UnityTransport transport)
        {
            // Els valors per defecte (60 intents d'1 s i 30 s de tall) son massa llargs dins del visor:
            // el jugador creuria que el joc s'ha penjat. 10 s per connectar i 15 s per donar per perduda la connexio.
            transport.ConnectTimeoutMS = 1000;
            transport.MaxConnectAttempts = 10;
            transport.DisconnectTimeoutMS = 15000;
        }

        public static bool IsIPv4(string text)
        {
            // IPAddress.TryParse accepta "1" o "10.1" com a IP; exigim els 4 blocs.
            return !string.IsNullOrEmpty(text)
                   && text.Split('.').Length == 4
                   && IPAddress.TryParse(text, out var ip)
                   && ip.AddressFamily == AddressFamily.InterNetwork;
        }
    }
}
