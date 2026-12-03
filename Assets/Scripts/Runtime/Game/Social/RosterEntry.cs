using System;
using Riftstorm.Gameplay.Pvp;
using Unity.Collections;
using Unity.Netcode;

namespace Riftstorm.Game.Social
{
    /// <summary>One player of the online roster as the server tells it to one client.</summary>
    public struct RosterEntry : INetworkSerializable
    {
        private const byte ModeMask = 0x03;
        private const byte GmFlag = 0x04;
        private const byte SelfFlag = 0x08;

        /// <summary>Character name.</summary>
        public FixedString32Bytes Name;

        /// <summary>Character level.</summary>
        public ushort Level;

        /// <summary>Id of the map the player stands on (<c>WorldMap.MapId</c>); 0 when he stands on none.</summary>
        public ushort MapId;

        /// <summary>PvP mode, GM flag and self flag packed into one byte; read them through the properties.</summary>
        public byte Flags;

        /// <summary>What observers see of the player's PvP state.</summary>
        public readonly PvpMode Mode => (PvpMode)(Flags & ModeMask);

        /// <summary>The player has an access level above an ordinary player; the level itself is not told.</summary>
        public readonly bool IsGm => (Flags & GmFlag) != 0;

        /// <summary>The entry is the player who asked.</summary>
        public readonly bool IsSelf => (Flags & SelfFlag) != 0;

        /// <summary>Creates an entry.</summary>
        /// <param name="name">Character name; cut to what the wire format holds.</param>
        /// <param name="level">Character level; clamped to the wire range.</param>
        /// <param name="mapId">Map id; anything outside the wire range counts as no map.</param>
        /// <param name="mode">PvP mode observers see.</param>
        /// <param name="isGm">The player has an access level above an ordinary player.</param>
        /// <param name="isSelf">The entry is the player who asked.</param>
        public static RosterEntry Create(string name, int level, int mapId, PvpMode mode, bool isGm, bool isSelf)
        {
            RosterEntry entry = default;
            entry.Name.CopyFromTruncated(name ?? string.Empty);
            entry.Level = (ushort)Math.Clamp(level, 0, ushort.MaxValue);
            entry.MapId = mapId > 0 && mapId <= ushort.MaxValue ? (ushort)mapId : (ushort)0;
            entry.Flags = (byte)(((byte)mode & ModeMask) | (isGm ? GmFlag : 0) | (isSelf ? SelfFlag : 0));
            return entry;
        }

        /// <inheritdoc/>
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref Level);
            serializer.SerializeValue(ref MapId);
            serializer.SerializeValue(ref Flags);
        }
    }

    /// <summary>
    /// The server's answer to a roster request: how many players are online and the first of them
    /// (the asking player first, then by name). <see cref="Total"/> can exceed the number of entries.
    /// </summary>
    public struct RosterMessage : INetworkSerializable
    {
        /// <summary>Players online on this server.</summary>
        public int Total;

        /// <summary>The listed players; never <c>null</c> after <see cref="OnlineRoster.Build"/> or a read.</summary>
        public RosterEntry[] Entries;

        /// <summary>Number of listed players.</summary>
        public readonly int Count => Entries != null ? Entries.Length : 0;

        /// <inheritdoc/>
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Total);
            int length = Count;
            serializer.SerializeValue(ref length);
            if (serializer.IsReader)
            {
                // Eine Laenge ausserhalb der Obergrenze kommt nicht von diesem Server.
                length = Math.Clamp(length, 0, OnlineRoster.MaxEntriesPerAnswer);
                Entries = length > 0 ? new RosterEntry[length] : Array.Empty<RosterEntry>();
            }
            for (int index = 0; index < length; index++)
            {
                Entries[index].NetworkSerialize(serializer);
            }
        }
    }
}
