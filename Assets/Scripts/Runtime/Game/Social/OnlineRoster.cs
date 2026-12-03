using System;
using System.Collections.Generic;
using Riftstorm.Gameplay.Access;
using Riftstorm.Gameplay.Pvp;

namespace Riftstorm.Game.Social
{
    /// <summary>What the server knows about one connected player when it builds a roster.</summary>
    public struct RosterPlayer
    {
        /// <summary>Client the player belongs to.</summary>
        public ulong ClientId;

        /// <summary>Character name.</summary>
        public string Name;

        /// <summary>Character level.</summary>
        public int Level;

        /// <summary>Id of the map the player stands on; 0 when he stands on none.</summary>
        public int MapId;

        /// <summary>PvP mode observers see.</summary>
        public PvpMode Mode;

        /// <summary>Access level of the player.</summary>
        public GmLevel Access;
    }

    /// <summary>
    /// Builds the online roster the server sends to one client. Pure: the caller collects the
    /// players (<see cref="ServerRoster"/>).
    /// </summary>
    public static class OnlineRoster
    {
        /// <summary>
        /// Most entries of one answer. An entry is at most 38 bytes on the wire, so a full answer
        /// stays below the transport's 6144 byte payload limit.
        /// </summary>
        public const int MaxEntriesPerAnswer = 128;

        /// <summary>
        /// The roster for <paramref name="requester"/>: he comes first, the others follow by name
        /// (letter case ignored); at most <paramref name="maxEntries"/> are listed and the total
        /// counts everybody.
        /// </summary>
        /// <param name="players">Every connected player; the list is sorted in place.</param>
        /// <param name="requester">Client that asked.</param>
        /// <param name="maxEntries">Most entries to list; values above <see cref="MaxEntriesPerAnswer"/> count as that.</param>
        public static RosterMessage Build(List<RosterPlayer> players, ulong requester, int maxEntries = MaxEntriesPerAnswer)
        {
            players.Sort((a, b) => Compare(a, b, requester));
            int count = Math.Clamp(Math.Min(maxEntries, MaxEntriesPerAnswer), 0, players.Count);
            RosterEntry[] entries = count > 0 ? new RosterEntry[count] : Array.Empty<RosterEntry>();
            for (int index = 0; index < count; index++)
            {
                RosterPlayer player = players[index];
                entries[index] = RosterEntry.Create(player.Name, player.Level, player.MapId, player.Mode,
                    player.Access >= GmLevel.Moderator, player.ClientId == requester);
            }
            return new RosterMessage { Total = players.Count, Entries = entries };
        }

        private static int Compare(RosterPlayer a, RosterPlayer b, ulong requester)
        {
            bool aSelf = a.ClientId == requester;
            bool bSelf = b.ClientId == requester;
            if (aSelf != bSelf)
            {
                return aSelf ? -1 : 1;
            }
            int byName = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            return byName != 0 ? byName : a.ClientId.CompareTo(b.ClientId);
        }
    }

    /// <summary>Server: lets one client have at most one roster answer per interval.</summary>
    public sealed class RosterRequestGate
    {
        /// <summary>Shortest time between two answers to the same client.</summary>
        public const double MinIntervalSeconds = 1.0;

        private double m_NextAllowedTime = double.NegativeInfinity;

        /// <summary>True when a request arriving at <paramref name="now"/> gets an answer; that answer starts the next interval.</summary>
        /// <param name="now">Server clock in seconds.</param>
        public bool TryPass(double now)
        {
            if (now < m_NextAllowedTime)
            {
                return false;
            }
            m_NextAllowedTime = now + MinIntervalSeconds;
            return true;
        }
    }
}
