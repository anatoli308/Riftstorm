using Riftstorm.Core.Characters;
using Riftstorm.Core.Web;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// Idle state. Accepts requests to start either a client or a server.
    /// </summary>
    public class OfflineState : ConnectionState
    {
        public override void StartClient(string ipAddress, ushort port, CharacterChoice character)
        {
            UnityTransport transport = Manager.NetworkManager.GetComponent<UnityTransport>();
            if (transport == null)
            {
                Debug.LogError("[OfflineState] UnityTransport component is missing on the NetworkManager GameObject.");
                Manager.EventManager.Broadcast(new ConnectionEvent(ConnectStatus.StartClientFailed));
                return;
            }

            // A page served over HTTPS may only open wss connections. The browser does the
            // TLS handshake against the reverse proxy and needs the host name to verify it.
            bool secure = HostedPage.TryGetGameEndpoint(out _, out _);
            transport.UseEncryption = secure;
            if (secure)
            {
                transport.SetClientSecrets(ipAddress);
            }
            transport.SetConnectionData(ipAddress, port);
            transport.ConnectionData.WebSocketPath = secure ? HostedPage.WebSocketPath : "/";
            Manager.PendingCharacter = character;
            Manager.ChangeState(Manager.m_ClientConnecting);
        }

        public override void StartServer(string listenAddress, ushort port)
        {
            UnityTransport transport = Manager.NetworkManager.GetComponent<UnityTransport>();
            if (transport == null)
            {
                Debug.LogError("[OfflineState] UnityTransport component is missing on the NetworkManager GameObject.");
                Manager.EventManager.Broadcast(new ConnectionEvent(ConnectStatus.StartServerFailed));
                return;
            }

            transport.SetConnectionData(listenAddress, port, listenAddress);
            Manager.ChangeState(Manager.m_StartingServer);
        }
    }
}
