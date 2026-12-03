using System;
using System.Collections.Generic;
using Riftstorm.Core.Accounts;
using Riftstorm.Core.Characters;
using Unity.Netcode;

namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// Server: decides whether a connecting client may enter the game. A guest is checked here
    /// (when the account settings allow guests); a client with an account character waits until
    /// the account service answered, then starts with the identity and the saved state of that
    /// character. Free of the network manager so the rules run in tests.
    /// </summary>
    public sealed class ServerConnectionApproval
    {
        /// <summary>Refusal of a guest on a server that only lets account characters in.</summary>
        public const string GuestsRefusedMessage = "This server requires an account.";

        /// <summary>Reason a guest is disconnected with when the owner of its name logs in.</summary>
        public const string GuestNameReclaimedMessage = "That name belongs to an account character that just logged in.";

        private readonly ApprovedCharacters m_Approved;
        private readonly Func<IReadOnlyList<ulong>> m_ConnectedClientIds;
        private readonly int m_MaxPlayers;
        private readonly string m_ServerVersion;
        private readonly Func<double> m_Clock;
        private readonly Action<ulong, string> m_DisconnectClient;
        private readonly Action<string> m_Log;

        private int m_RunningJoins;

        /// <summary>Creates the approval of one server.</summary>
        /// <param name="approved">Characters of the approved clients; names are unique among them.</param>
        /// <param name="connectedClientIds">Ids of the connected clients.</param>
        /// <param name="maxPlayers">Most clients the server lets in.</param>
        /// <param name="serverVersion">Version of this build; a client of another version is refused.</param>
        /// <param name="clock">Current time in seconds; only differences matter.</param>
        /// <param name="disconnectClient">Disconnects a connected client with a reason.</param>
        /// <param name="log">Receives operator messages; never a token.</param>
        public ServerConnectionApproval(ApprovedCharacters approved, Func<IReadOnlyList<ulong>> connectedClientIds, int maxPlayers,
            string serverVersion, Func<double> clock, Action<ulong, string> disconnectClient, Action<string> log)
        {
            m_Approved = approved ?? throw new ArgumentNullException(nameof(approved));
            m_ConnectedClientIds = connectedClientIds ?? throw new ArgumentNullException(nameof(connectedClientIds));
            m_MaxPlayers = maxPlayers;
            m_ServerVersion = serverVersion;
            m_Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            m_DisconnectClient = disconnectClient ?? throw new ArgumentNullException(nameof(disconnectClient));
            m_Log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>
        /// The account connection of this server; <c>null</c> until the game assigned one, then
        /// account logins are refused as "service unavailable".
        /// </summary>
        public ServerAccounts Accounts { get; set; }

        /// <summary>
        /// Seconds the account service may take for a join; must stay below the time after which
        /// the network layer drops a client that is not approved yet. 0 uses the request timeout.
        /// </summary>
        public int JoinTimeoutSeconds { get; set; }

        /// <summary>Settings with the guest rule: those of <see cref="Accounts"/>, else the loaded ones.</summary>
        private AccountSettings Settings => Accounts != null ? Accounts.Settings : AccountSettings.Current;

        /// <summary>
        /// Decides about the connection request of <paramref name="clientId"/>. For an account
        /// login the response stays pending until the account service answered.
        /// </summary>
        /// <param name="clientId">Network id of the connecting client.</param>
        /// <param name="payload">Payload of the connection request (<see cref="ConnectionPayload"/>).</param>
        /// <param name="response">Response of the network layer to fill.</param>
        public void Check(ulong clientId, byte[] payload, NetworkManager.ConnectionApprovalResponse response)
        {
            bool decoded = ConnectionPayload.TryDecodeLogin(payload, out string clientVersion, out ConnectionLogin login);
            if (clientVersion == null)
            {
                Reject(response, ConnectionRejection.InvalidRequest);
                return;
            }

            // Client und Server stammen aus demselben Projekt; nur gleiche Builds sprechen dasselbe Protokoll.
            if (clientVersion != m_ServerVersion)
            {
                m_Log($"Client {clientId} rejected: its version differs from server version {m_ServerVersion}.");
                Reject(response, ConnectionRejection.VersionMismatch(m_ServerVersion));
                return;
            }
            if (!decoded)
            {
                Reject(response, ConnectionRejection.InvalidRequest);
                return;
            }
            if (m_ConnectedClientIds().Count + m_RunningJoins >= m_MaxPlayers)
            {
                Reject(response, ConnectionRejection.ServerFull);
                return;
            }

            if (login.IsAccount)
            {
                CheckAccount(clientId, login, response);
            }
            else
            {
                CheckGuest(clientId, login.Character, response);
            }
        }

        /// <summary>
        /// The client is gone: its name is free again, a snapshot it never started with is
        /// dropped and its account session ends (also while its join is still running).
        /// </summary>
        /// <param name="clientId">Network id of the client.</param>
        public void ClientDisconnected(ulong clientId)
        {
            m_Approved.Remove(clientId);
            PendingCharacterSnapshots.Remove(clientId);
            Accounts?.ClientDisconnected(clientId);
        }

        /// <summary>
        /// The server stopped: nobody is approved any more, waiting snapshots are dropped and the
        /// account connection saves who is still here and ends its sessions.
        /// </summary>
        public void ServerStopped()
        {
            m_Approved.Clear();
            PendingCharacterSnapshots.Clear();
            Accounts?.Stop();
        }

        private void CheckGuest(ulong clientId, in CharacterChoice character, NetworkManager.ConnectionApprovalResponse response)
        {
            if (!Settings.GuestLogins)
            {
                Reject(response, ConnectionRejection.Account(GuestsRefusedMessage));
                return;
            }
            CharacterChoiceError error = CharacterChoiceRules.Validate(character, CharacterOptions.Current);
            if (error != CharacterChoiceError.None)
            {
                Reject(response, ConnectionRejection.InvalidCharacter(CharacterChoiceRules.Message(error)));
                return;
            }

            double now = m_Clock();
            m_Approved.RemoveStale(m_ConnectedClientIds(), now);
            if (m_Approved.IsNameTaken(character.Name))
            {
                Reject(response, ConnectionRejection.InvalidCharacter(CharacterChoiceRules.NameInUseMessage));
                return;
            }
            m_Approved.Set(clientId, character, now);
            Approve(response);
        }

        private async void CheckAccount(ulong clientId, ConnectionLogin login, NetworkManager.ConnectionApprovalResponse response)
        {
            ServerAccounts accounts = Accounts;
            if (accounts == null)
            {
                Reject(response, ConnectionRejection.Account(AccountJoinMessages.For(AccountJoinRefusal.ServiceUnavailable)));
                return;
            }

            response.Pending = true;
            m_RunningJoins++;
            AccountJoinResult result;
            try
            {
                result = await accounts.JoinAsync(clientId, login.Token, login.CharacterId, CharacterOptions.Current, JoinTimeoutSeconds);
            }
            catch (Exception exception)
            {
                // Die Antwort muss enden: eine haengende Anfrage bliebe fuer immer in der Warteliste des Netzwerks.
                m_Log($"The account join of client {clientId} failed unexpectedly: {exception.GetType().Name}.");
                accounts.ClientDisconnected(clientId);
                result = AccountJoinResult.Refuse(AccountJoinRefusal.ServiceUnavailable);
            }
            m_RunningJoins--;

            Complete(clientId, result, response);
            response.Pending = false;
        }

        private void Complete(ulong clientId, AccountJoinResult result, NetworkManager.ConnectionApprovalResponse response)
        {
            if (result.Refusal == AccountJoinRefusal.ClientGone)
            {
                // Niemand hoert mehr zu; ohne Grund raeumt das Netzwerk die Anfrage nur ab.
                response.Approved = false;
                return;
            }
            if (!result.Approved)
            {
                Reject(response, ConnectionRejection.Account(AccountJoinMessages.For(result.Refusal)));
                return;
            }

            double now = m_Clock();
            m_Approved.RemoveStale(m_ConnectedClientIds(), now);
            // Kontonamen sind beim Kontodienst eindeutig: wer den Namen hier schon traegt, ist ein Gast.
            if (m_Approved.TryFindByName(result.Character.Name, out ulong guestClientId))
            {
                m_Log($"Guest client {guestClientId} is disconnected: its name '{result.Character.Name}' belongs to an account character that logged in.");
                m_Approved.Remove(guestClientId);
                m_DisconnectClient(guestClientId, GuestNameReclaimedMessage);
            }
            m_Approved.Set(clientId, result.Character, now);
            PendingCharacterSnapshots.Set(clientId, result.Snapshot);
            Approve(response);
        }

        private static void Approve(NetworkManager.ConnectionApprovalResponse response)
        {
            response.Approved = true;
            response.CreatePlayerObject = true;
        }

        private static void Reject(NetworkManager.ConnectionApprovalResponse response, string reason)
        {
            response.Approved = false;
            response.Reason = reason;
        }
    }
}
