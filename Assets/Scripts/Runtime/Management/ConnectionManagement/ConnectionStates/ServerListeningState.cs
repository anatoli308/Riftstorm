using Riftstorm.Core.Characters;
using UnityEngine;

namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// The server is up and accepting clients. Clients connecting / disconnecting are tracked
    /// here so higher-level systems can react via the connection event stream.
    /// </summary>
    public class ServerListeningState : ConnectionState
    {
        public override void Enter()
        {
            Debug.Log("[ServerListeningState] Server is listening.");
            Manager.EventManager.Broadcast(new ConnectionEvent(ConnectStatus.Success));
        }

        public override void ApprovalCheck(Unity.Netcode.NetworkManager.ConnectionApprovalRequest request, Unity.Netcode.NetworkManager.ConnectionApprovalResponse response)
        {
            bool decoded = ConnectionPayload.TryDecode(request.Payload, out string clientVersion, out CharacterChoice character);
            if (clientVersion == null)
            {
                Reject(response, ConnectionRejection.InvalidRequest);
                return;
            }

            // Client und Server stammen aus demselben Projekt; nur gleiche Builds sprechen dasselbe Protokoll.
            if (clientVersion != Application.version)
            {
                Debug.Log($"[ServerListeningState] Client {request.ClientNetworkId} rejected: its version differs from server version {Application.version}.");
                Reject(response, ConnectionRejection.VersionMismatch(Application.version));
                return;
            }
            if (!decoded)
            {
                Reject(response, ConnectionRejection.InvalidRequest);
                return;
            }

            int currentPlayerCount = Manager.NetworkManager.ConnectedClientsIds.Count;
            if (currentPlayerCount >= Manager.MaxPlayers)
            {
                Reject(response, ConnectionRejection.ServerFull);
                return;
            }

            CharacterChoiceError error = CharacterChoiceRules.Validate(character, CharacterOptions.Current);
            if (error != CharacterChoiceError.None)
            {
                Reject(response, ConnectionRejection.InvalidCharacter(CharacterChoiceRules.Message(error)));
                return;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            Manager.ApprovedCharacters.RemoveStale(Manager.NetworkManager.ConnectedClientsIds, now);
            if (Manager.ApprovedCharacters.IsNameTaken(character.Name))
            {
                Reject(response, ConnectionRejection.InvalidCharacter(CharacterChoiceRules.NameInUseMessage));
                return;
            }
            Manager.ApprovedCharacters.Set(request.ClientNetworkId, character, now);

            response.Approved = true;
            response.CreatePlayerObject = true;
        }

        private static void Reject(Unity.Netcode.NetworkManager.ConnectionApprovalResponse response, string reason)
        {
            response.Approved = false;
            response.Reason = reason;
        }

        public override void OnClientConnected(ulong clientId)
        {
            Debug.Log($"[ServerListeningState] Client {clientId} connected. Total={Manager.NetworkManager.ConnectedClientsIds.Count}");
        }

        public override void OnClientDisconnect(ulong clientId)
        {
            Manager.ApprovedCharacters.Remove(clientId);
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
