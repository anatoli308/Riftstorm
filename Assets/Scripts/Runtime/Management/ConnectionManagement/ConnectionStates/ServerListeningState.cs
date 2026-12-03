using UnityEngine;

namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// The server is up and accepting clients. Clients connecting / disconnecting are tracked
    /// here so higher-level systems can react via the connection event stream. The decision
    /// about a connection request is made by <see cref="ServerConnectionApproval"/>.
    /// </summary>
    public class ServerListeningState : ConnectionState
    {
        // Abstand zur Frist, nach der NGO einen noch nicht genehmigten Client trennt.
        private const int JoinTimeoutMarginSeconds = 2;

        public override void Enter()
        {
            int approvalTimeout = Manager.NetworkManager.NetworkConfig.ClientConnectionBufferTimeout;
            Manager.Approval.JoinTimeoutSeconds = Mathf.Max(1, approvalTimeout - JoinTimeoutMarginSeconds);
            Debug.Log("[ServerListeningState] Server is listening.");
            Manager.EventManager.Broadcast(new ConnectionEvent(ConnectStatus.Success));
        }

        /// <summary>Every way out of this state ends the server: approvals, snapshots and account sessions end with it.</summary>
        public override void Exit()
        {
            Manager.Approval.ServerStopped();
        }

        public override void ApprovalCheck(Unity.Netcode.NetworkManager.ConnectionApprovalRequest request, Unity.Netcode.NetworkManager.ConnectionApprovalResponse response)
        {
            Manager.Approval.Check(request.ClientNetworkId, request.Payload, response);
        }

        public override void OnClientConnected(ulong clientId)
        {
            Debug.Log($"[ServerListeningState] Client {clientId} connected. Total={Manager.NetworkManager.ConnectedClientsIds.Count}");
        }

        public override void OnClientDisconnect(ulong clientId)
        {
            Manager.Approval.ClientDisconnected(clientId);
            Debug.Log($"[ServerListeningState] Client {clientId} disconnected. Total={Manager.NetworkManager.ConnectedClientsIds.Count}");
        }

        public override void OnServerStopped()
        {
            Manager.EventManager.Broadcast(new ConnectionEvent(ConnectStatus.ServerEndedSession));
            Manager.ChangeState(Manager.m_Offline);
        }

        public override void OnTransportFailure()
        {
            Manager.EventManager.Broadcast(new ConnectionEvent(ConnectStatus.GenericDisconnect));
            Manager.ChangeState(Manager.m_Offline);
        }

        public override void OnUserRequestedShutdown()
        {
            Manager.NetworkManager.Shutdown();
            Manager.EventManager.Broadcast(new ConnectionEvent(ConnectStatus.UserRequestedDisconnect));
            Manager.ChangeState(Manager.m_Offline);
        }
    }
}
