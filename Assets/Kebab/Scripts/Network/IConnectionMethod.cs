using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;

namespace Brasa.Online
{
    /// <summary>
    /// Com s'arriba a l'altre jugador. NetworkSession nomes coneix aquesta interficie, de manera que afegir
    /// Relay mes endavant sera escriure una classe nova (RelayConnection) sense tocar ni la UI ni la sessio.
    /// Els metodes son asincrons perque Relay haura d'esperar resposta d'un servei; amb IP directa acaben al moment.
    /// Retornen null si tot va be, o el text de l'error per ensenyar-lo al panell.
    /// </summary>
    public interface IConnectionMethod
    {
        Task<string> PrepareHostAsync(UnityTransport transport);

        /// <param name="target">IP en connexio directa; seria el codi de sala amb Relay.</param>
        Task<string> PrepareClientAsync(UnityTransport transport, string target);
    }
}
