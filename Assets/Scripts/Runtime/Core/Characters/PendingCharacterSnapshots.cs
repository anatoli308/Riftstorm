using System.Collections.Generic;
using UnityEngine;

namespace Riftstorm.Core.Characters
{
    /// <summary>
    /// Server: snapshots of approved clients that have not spawned yet, by client id. Whoever
    /// loads a character (login) puts its snapshot here before the player object spawns; the
    /// start flow takes it. A client without an entry starts as a fresh character.
    /// </summary>
    public static class PendingCharacterSnapshots
    {
        private static readonly Dictionary<ulong, CharacterSnapshot> s_Pending = new();

        /// <summary>Number of waiting snapshots.</summary>
        public static int Count => s_Pending.Count;

        /// <summary>Stores the snapshot the player of <paramref name="clientId"/> starts with; <c>null</c> removes it.</summary>
        /// <param name="clientId">Id of the approved client.</param>
        /// <param name="snapshot">Snapshot read by <see cref="CharacterSnapshotCodec.TryFromJson"/>.</param>
        public static void Set(ulong clientId, CharacterSnapshot snapshot)
        {
            if (snapshot == null)
            {
                s_Pending.Remove(clientId);
                return;
            }
            s_Pending[clientId] = snapshot;
        }

        /// <summary>Hands out the snapshot of <paramref name="clientId"/> once and forgets it.</summary>
        /// <param name="clientId">Id of the client whose player spawned.</param>
        /// <param name="snapshot">The snapshot, or <c>null</c> without one.</param>
        public static bool TryTake(ulong clientId, out CharacterSnapshot snapshot)
        {
            return s_Pending.Remove(clientId, out snapshot);
        }

        /// <summary>Forgets the snapshot of a client that left before its player spawned.</summary>
        /// <param name="clientId">Id of the client.</param>
        public static void Remove(ulong clientId)
        {
            s_Pending.Remove(clientId);
        }

        /// <summary>Forgets every waiting snapshot (server stopped).</summary>
        public static void Clear()
        {
            s_Pending.Clear();
        }

        // Client ids start anew with every server start; without a domain reload old entries would survive.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad()
        {
            s_Pending.Clear();
        }
    }
}
