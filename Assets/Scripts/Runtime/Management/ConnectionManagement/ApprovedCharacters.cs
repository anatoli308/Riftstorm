using System.Collections.Generic;
using Riftstorm.Core.Characters;

namespace Tolik.Riftstorm.Runtime.ConnectionManagement
{
    /// <summary>
    /// Server: the characters of the clients whose connection was approved, by client id. Keeps
    /// names unique among them and hands the choice to the player spawn.
    /// </summary>
    public sealed class ApprovedCharacters
    {
        /// <summary>Seconds an approved client may take to appear in the connected list before its entry counts as stale.</summary>
        public const double ConnectGraceSeconds = 30d;

        private readonly Dictionary<ulong, Entry> m_Entries = new();
        private readonly List<ulong> m_Stale = new();

        /// <summary>Number of stored characters.</summary>
        public int Count => m_Entries.Count;

        /// <summary>True when a stored character carries <paramref name="name"/> (letter case is ignored).</summary>
        public bool IsNameTaken(string name)
        {
            return TryFindByName(name, out _);
        }

        /// <summary>The client whose stored character carries <paramref name="name"/> (letter case is ignored).</summary>
        /// <param name="name">Character name.</param>
        /// <param name="clientId">Id of that client; 0 without one.</param>
        public bool TryFindByName(string name, out ulong clientId)
        {
            foreach (KeyValuePair<ulong, Entry> pair in m_Entries)
            {
                if (CharacterChoiceRules.IsSameName(pair.Value.Character.Name, name))
                {
                    clientId = pair.Key;
                    return true;
                }
            }
            clientId = 0UL;
            return false;
        }

        /// <summary>Stores the character of an approved client.</summary>
        /// <param name="clientId">Id of the client.</param>
        /// <param name="character">Validated character.</param>
        /// <param name="now">Time of the approval in seconds.</param>
        public void Set(ulong clientId, in CharacterChoice character, double now)
        {
            m_Entries[clientId] = new Entry(character, now);
        }

        /// <summary>Character of <paramref name="clientId"/>, when one was approved.</summary>
        public bool TryGet(ulong clientId, out CharacterChoice character)
        {
            bool found = m_Entries.TryGetValue(clientId, out Entry entry);
            character = entry.Character;
            return found;
        }

        /// <summary>Forgets the character of a client that left.</summary>
        public void Remove(ulong clientId)
        {
            m_Entries.Remove(clientId);
        }

        /// <summary>Forgets every character (server stopped).</summary>
        public void Clear()
        {
            m_Entries.Clear();
        }

        /// <summary>
        /// Forgets clients that are not connected and were approved more than
        /// <see cref="ConnectGraceSeconds"/> ago, so a connection that died between approval and
        /// spawn does not keep its name forever.
        /// </summary>
        /// <param name="connectedClientIds">Ids of the connected clients.</param>
        /// <param name="now">Current time in seconds, same clock as <see cref="Set"/>.</param>
        public void RemoveStale(IReadOnlyList<ulong> connectedClientIds, double now)
        {
            m_Stale.Clear();
            foreach (KeyValuePair<ulong, Entry> pair in m_Entries)
            {
                if (now - pair.Value.ApprovedAt > ConnectGraceSeconds && !Contains(connectedClientIds, pair.Key))
                {
                    m_Stale.Add(pair.Key);
                }
            }
            for (int index = 0; index < m_Stale.Count; index++)
            {
                m_Entries.Remove(m_Stale[index]);
            }
        }

        private static bool Contains(IReadOnlyList<ulong> ids, ulong id)
        {
            for (int index = 0; index < ids.Count; index++)
            {
                if (ids[index] == id)
                {
                    return true;
                }
            }
            return false;
        }

        private readonly struct Entry
        {
            public readonly CharacterChoice Character;
            public readonly double ApprovedAt;

            public Entry(in CharacterChoice character, double approvedAt)
            {
                Character = character;
                ApprovedAt = approvedAt;
            }
        }
    }
}
