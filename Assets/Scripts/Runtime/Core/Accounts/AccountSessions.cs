using System.Collections.Generic;

namespace Riftstorm.Core.Accounts
{
    /// <summary>Server: what the server knows about one connected account character.</summary>
    public sealed class AccountSession
    {
        /// <summary>Creates the record of a client whose join the account service accepted.</summary>
        /// <param name="clientId">Network id of the client.</param>
        /// <param name="accountId">Id of the account.</param>
        /// <param name="characterId">Id of the character.</param>
        /// <param name="characterName">Name of the character.</param>
        /// <param name="gmLevel">Access level of the account, 0..3.</param>
        /// <param name="level">Level the account service stored.</param>
        public AccountSession(ulong clientId, long accountId, long characterId, string characterName, int gmLevel, int level)
        {
            ClientId = clientId;
            AccountId = accountId;
            CharacterId = characterId;
            CharacterName = characterName;
            GmLevel = gmLevel;
            Level = level;
            MapName = string.Empty;
        }

        /// <summary>Network id of the client.</summary>
        public ulong ClientId { get; }

        /// <summary>Id of the account.</summary>
        public long AccountId { get; }

        /// <summary>Id of the character.</summary>
        public long CharacterId { get; }

        /// <summary>Name of the character.</summary>
        public string CharacterName { get; }

        /// <summary>Access level of the account, 0..3.</summary>
        public int GmLevel { get; }

        /// <summary>Level last seen, for the presence list.</summary>
        public int Level { get; internal set; }

        /// <summary>Map last seen, for the presence list; empty when unknown.</summary>
        public string MapName { get; internal set; }

        /// <summary>True once the player object ran its start flow.</summary>
        public bool HasStarted { get; internal set; }

        /// <summary>
        /// True when the state of the player may be stored. False before the start and for a
        /// player that started fresh although a saved state exists (it must not be overwritten).
        /// </summary>
        public bool MaySave { get; internal set; }

        /// <summary>True once the last save and the leave notice of this character are queued.</summary>
        public bool LeaveQueued { get; internal set; }

        /// <summary>Time of the next automatic save, on the clock of <see cref="ServerAccounts"/>.</summary>
        public double NextSaveAt { get; internal set; }
    }

    /// <summary>
    /// Server: the account characters at this server by client id, plus the joins that still wait
    /// for the account service. A character can be here only once.
    /// </summary>
    public sealed class AccountSessions
    {
        private readonly Dictionary<ulong, AccountSession> m_Sessions = new();
        private readonly Dictionary<ulong, long> m_Joining = new();

        /// <summary>Number of joined characters.</summary>
        public int Count => m_Sessions.Count;

        /// <summary>The joined characters; do not add or remove while enumerating.</summary>
        public Dictionary<ulong, AccountSession>.ValueCollection All => m_Sessions.Values;

        /// <summary>True when <paramref name="characterId"/> is joined here or is joining.</summary>
        public bool IsCharacterBusy(long characterId)
        {
            foreach (AccountSession session in m_Sessions.Values)
            {
                if (session.CharacterId == characterId)
                {
                    return true;
                }
            }
            foreach (long joining in m_Joining.Values)
            {
                if (joining == characterId)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Notes that <paramref name="clientId"/> asks the account service for
        /// <paramref name="characterId"/>. Refused when the client already joined or joins, or when
        /// the character is busy.
        /// </summary>
        public bool TryBeginJoin(ulong clientId, long characterId)
        {
            if (m_Sessions.ContainsKey(clientId) || m_Joining.ContainsKey(clientId) || IsCharacterBusy(characterId))
            {
                return false;
            }
            m_Joining[clientId] = characterId;
            return true;
        }

        /// <summary>True while the join of <paramref name="clientId"/> waits for the account service.</summary>
        public bool IsJoining(ulong clientId) => m_Joining.ContainsKey(clientId);

        /// <summary>Turns the waiting join of the session's client into a session; false when that join no longer waits.</summary>
        /// <param name="session">Record built from the account service's answer.</param>
        public bool TryCompleteJoin(AccountSession session)
        {
            if (!m_Joining.TryGetValue(session.ClientId, out long characterId) || characterId != session.CharacterId)
            {
                return false;
            }
            m_Joining.Remove(session.ClientId);
            m_Sessions[session.ClientId] = session;
            return true;
        }

        /// <summary>Forgets the waiting join of <paramref name="clientId"/>.</summary>
        public void CancelJoin(ulong clientId)
        {
            m_Joining.Remove(clientId);
        }

        /// <summary>The session of <paramref name="clientId"/>, when it joined with an account character.</summary>
        public bool TryGet(ulong clientId, out AccountSession session)
        {
            return m_Sessions.TryGetValue(clientId, out session);
        }

        /// <summary>
        /// Forgets everything about <paramref name="clientId"/>: its session and a waiting join.
        /// </summary>
        /// <param name="clientId">Client that left.</param>
        /// <param name="session">Its session, or <c>null</c> without one.</param>
        /// <returns>True when a session existed.</returns>
        public bool Remove(ulong clientId, out AccountSession session)
        {
            m_Joining.Remove(clientId);
            return m_Sessions.Remove(clientId, out session);
        }

        /// <summary>Forgets every session and waiting join.</summary>
        public void Clear()
        {
            m_Sessions.Clear();
            m_Joining.Clear();
        }
    }
}
