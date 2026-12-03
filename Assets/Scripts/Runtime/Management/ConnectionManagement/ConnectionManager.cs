using System;
using System.Collections.Generic;
using Riftstorm.Core.Accounts;
using Riftstorm.Core.Characters;
using Tolik.Riftstorm.Runtime.Core;
using Unity.Netcode;
using UnityEngine;

namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// State machine wrapper around <see cref="Unity.Netcode.NetworkManager"/>. Forwards
    /// NetworkManager callbacks to the current ConnectionState and exposes intent-style
    /// entry points (StartClient / StartServer).
    /// </summary>
    public class ConnectionManager : StateMachine<ConnectionState, ConnectionManager>
    {
        [SerializeField]
        NetworkManager m_NetworkManager;
        public NetworkManager NetworkManager => m_NetworkManager;

        [SerializeField, Tooltip("Max number of players the server will accept.")]
        int m_MaxPlayers = 15;
        public int MaxPlayers => m_MaxPlayers;

        /// <summary>
        /// How the client passed into StartClient wants to enter the game (guest character or
        /// account character); sent to the server with the connection request.
        /// </summary>
        public ConnectionLogin PendingLogin { get; internal set; } = ConnectionLogin.Guest(CharacterChoice.Default);

        /// <summary>Server: characters of the approved clients; names are unique among them.</summary>
        internal ApprovedCharacters ApprovedCharacters { get; } = new();

        /// <summary>Server: decides about connection requests; exists once <c>Awake</c> ran.</summary>
        internal ServerConnectionApproval Approval { get; private set; }

        /// <summary>Server: the account connection the game assigned; <c>null</c> without one.</summary>
        public ServerAccounts ServerAccounts => Approval?.Accounts;

        /// <summary>
        /// Server: makes <paramref name="accounts"/> the account connection that joins clients
        /// with account characters. Without one such clients are refused.
        /// </summary>
        /// <param name="accounts">Account connection of this server process; <c>null</c> removes it.</param>
        public void UseServerAccounts(ServerAccounts accounts)
        {
            if (Approval != null)
            {
                Approval.Accounts = accounts;
            }
        }

        /// <summary>Server: the character the approval stored for <paramref name="clientId"/>.</summary>
        public bool TryGetApprovedCharacter(ulong clientId, out CharacterChoice character)
            => ApprovedCharacters.TryGet(clientId, out character);

        /// <summary>Server: the account session of <paramref name="clientId"/>; false for a guest.</summary>
        public bool TryGetAccountSession(ulong clientId, out AccountSession session)
        {
            session = null;
            return ServerAccounts != null && ServerAccounts.Sessions.TryGet(clientId, out session);
        }

        internal readonly OfflineState m_Offline = new();
        internal readonly ClientConnectingState m_ClientConnecting = new();
        internal readonly ClientConnectedState m_ClientConnected = new();
        internal readonly StartingServerState m_StartingServer = new();
        internal readonly ServerListeningState m_ServerListening = new();

        void Awake()
        {
            DontDestroyOnLoad(gameObject);

            if (m_NetworkManager == null)
            {
                m_NetworkManager = NetworkManager.Singleton;
            }

            if (m_NetworkManager == null)
            {
                Debug.LogError("[ConnectionManager] No NetworkManager assigned and none in the scene.");
                return;
            }

            Approval = new ServerConnectionApproval(
                ApprovedCharacters,
                () => m_NetworkManager.ConnectedClientsIds,
                m_MaxPlayers,
                Application.version,
                () => Time.realtimeSinceStartupAsDouble,
                (clientId, reason) => m_NetworkManager.DisconnectClient(clientId, reason),
                message => Debug.Log($"[ConnectionApproval] {message}"));

            List<ConnectionState> states = new()
            {
                m_Offline, m_ClientConnecting, m_ClientConnected, m_StartingServer, m_ServerListening
            };
            InitializeStates(states, m_Offline);

            m_NetworkManager.OnConnectionEvent += OnConnectionEvent;
            m_NetworkManager.OnServerStarted += OnServerStarted;
            m_NetworkManager.ConnectionApprovalCallback += ApprovalCheck;
            m_NetworkManager.OnTransportFailure += OnTransportFailure;
            m_NetworkManager.OnServerStopped += OnServerStopped;
        }

        void OnDestroy()
        {
            if (m_NetworkManager == null)
            {
                return;
            }

            m_NetworkManager.OnConnectionEvent -= OnConnectionEvent;
            m_NetworkManager.OnServerStarted -= OnServerStarted;
            m_NetworkManager.ConnectionApprovalCallback -= ApprovalCheck;
            m_NetworkManager.OnTransportFailure -= OnTransportFailure;
            m_NetworkManager.OnServerStopped -= OnServerStopped;
        }

        void OnConnectionEvent(NetworkManager nm, ConnectionEventData data)
        {
            switch (data.EventType)
            {
                case Unity.Netcode.ConnectionEvent.ClientConnected:
                    m_CurrentState.OnClientConnected(data.ClientId);
                    break;
                case Unity.Netcode.ConnectionEvent.ClientDisconnected:
                    m_CurrentState.OnClientDisconnect(data.ClientId);
                    break;
                case Unity.Netcode.ConnectionEvent.PeerConnected:
                case Unity.Netcode.ConnectionEvent.PeerDisconnected:
                    // Peer events are informational; nothing to react to for now.
                    break;
                default:
                    Debug.LogWarning($"[ConnectionManager] Unhandled ConnectionEvent {data.EventType}.");
                    throw new ArgumentOutOfRangeException(nameof(data.EventType), data.EventType, "Unhandled ConnectionEvent.");
            }
        }

        void OnServerStarted() => m_CurrentState.OnServerStarted();

        void ApprovalCheck(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
            => m_CurrentState.ApprovalCheck(request, response);

        void OnTransportFailure() => m_CurrentState.OnTransportFailure();

        void OnServerStopped(bool _) => m_CurrentState.OnServerStopped();

        // --- Public intent API ---

        /// <summary>Connects to a server as the guest <paramref name="character"/>; the caller validated it already.</summary>
        public void StartClient(string ipAddress, ushort port, CharacterChoice character)
            => m_CurrentState.StartClient(ipAddress, port, ConnectionLogin.Guest(character));

        /// <summary>Connects to a server with a character of the logged-in account.</summary>
        /// <param name="ipAddress">Address of the game server.</param>
        /// <param name="port">Port of the game server.</param>
        /// <param name="token">Login token of the account service.</param>
        /// <param name="characterId">Id of the character from the account's character list.</param>
        public void StartClient(string ipAddress, ushort port, string token, long characterId)
            => m_CurrentState.StartClient(ipAddress, port, ConnectionLogin.Account(token, characterId));

        public void StartServer(string listenAddress, ushort port)
            => m_CurrentState.StartServer(listenAddress, port);

        public void RequestShutdown()
            => m_CurrentState.OnUserRequestedShutdown();

        public void CancelClientConnectionAttempt()
            => m_CurrentState.OnCancelClientConnectionAttempt();
    }
}
