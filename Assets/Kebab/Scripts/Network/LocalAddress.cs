using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Brasa.Online
{
    /// <summary>Troba la IP d'aquest aparell a la WiFi, que es la que ha d'escriure el company.</summary>
    public static class LocalAddress
    {
        public const string Unknown = "desconeguda";

        public static string Find()
        {
            return FromRoute() ?? FromInterfaces() ?? Unknown;
        }

        // Fer Connect d'un socket UDP no envia cap paquet: nomes demana al sistema quina targeta faria servir per sortir.
        // Aixi evitem triar per error la targeta d'una maquina virtual. 192.0.2.1 es una IP reservada per a exemples.
        static string FromRoute()
        {
            try
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.Connect(IPAddress.Parse("192.0.2.1"), 9);
                var ip = (socket.LocalEndPoint as IPEndPoint)?.Address;
                return Usable(ip) ? ip.ToString() : null;
            }
            catch (Exception)
            {
                return null; // Sense ruta de sortida (WiFi sense internet): provem l'altre metode.
            }
        }

        static string FromInterfaces()
        {
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var info in nic.GetIPProperties().UnicastAddresses)
                        if (Usable(info.Address)) return info.Address.ToString();
                }
            }
            catch (Exception)
            {
                // Algunes versions d'Android no deixen llistar les targetes de xarxa.
            }
            return null;
        }

        static bool Usable(IPAddress ip)
        {
            return ip != null && ip.AddressFamily == AddressFamily.InterNetwork
                   && !IPAddress.IsLoopback(ip) && !ip.Equals(IPAddress.Any)
                   && !ip.ToString().StartsWith("169.254."); // 169.254.x.x = el router no ens ha donat IP
        }
    }
}
