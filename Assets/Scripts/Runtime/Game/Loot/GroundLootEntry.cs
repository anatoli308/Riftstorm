using System;
using Riftstorm.Game.Items;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// One pile of loot on the ground: a stack of one item or an amount of gold. Replicated to
    /// every client through the list of <see cref="GroundLoot"/>.
    /// </summary>
    public struct GroundLootEntry : INetworkSerializable, IEquatable<GroundLootEntry>
    {
        /// <summary>Value of <see cref="ReservedFor"/> when nobody owns the drop.</summary>
        public const ulong NoOwner = ulong.MaxValue;

        /// <summary>Id of the entry, unique while the server runs; never 0.</summary>
        public uint Id;

        /// <summary>World position on the XY plane.</summary>
        public Vector2 Position;

        /// <summary>The item; empty for gold.</summary>
        public ItemInstance Item;

        /// <summary>Number of items; 0 for gold.</summary>
        public int Count;

        /// <summary>Amount of gold; 0 for an item.</summary>
        public int Gold;

        /// <summary>Client id of the player the drop is reserved for, or <see cref="NoOwner"/>.</summary>
        public ulong ReservedFor;

        /// <summary>Server time (seconds) until which only <see cref="ReservedFor"/> may pick the drop up.</summary>
        public double ReservedUntil;

        /// <summary>Server time (seconds) at which the drop disappears.</summary>
        public double ExpiresAt;

        /// <summary>True when the entry is gold.</summary>
        public readonly bool IsGold => Gold > 0;

        /// <summary>True while only the owner may pick the drop up.</summary>
        /// <param name="serverTime">Current server time in seconds.</param>
        public readonly bool IsReserved(double serverTime) => ReservedFor != NoOwner && serverTime < ReservedUntil;

        /// <inheritdoc/>
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Id);
            serializer.SerializeValue(ref Position);
            Item.NetworkSerialize(serializer);
            serializer.SerializeValue(ref Count);
            serializer.SerializeValue(ref Gold);
            serializer.SerializeValue(ref ReservedFor);
            serializer.SerializeValue(ref ReservedUntil);
            serializer.SerializeValue(ref ExpiresAt);
        }

        /// <inheritdoc/>
        public readonly bool Equals(GroundLootEntry other)
        {
            return Id == other.Id
                && Position == other.Position
                && Item.Equals(other.Item)
                && Count == other.Count
                && Gold == other.Gold
                && ReservedFor == other.ReservedFor
                && ReservedUntil == other.ReservedUntil
                && ExpiresAt == other.ExpiresAt;
        }

        /// <inheritdoc/>
        public override readonly bool Equals(object obj) => obj is GroundLootEntry other && Equals(other);

        /// <inheritdoc/>
        public override readonly int GetHashCode() => (int)Id;
    }

    /// <summary>Outcome of a pickup request.</summary>
    public enum LootPickupResult
    {
        /// <summary>The requester may take the drop.</summary>
        Ok = 0,
        /// <summary>No entry with that id (already taken or expired).</summary>
        NotFound = 1,
        /// <summary>The requester is dead.</summary>
        Dead = 2,
        /// <summary>The requester stands beyond the pickup range.</summary>
        TooFar = 3,
        /// <summary>The drop is still reserved for another player.</summary>
        Reserved = 4,
        /// <summary>Nothing of the item fits into the inventory.</summary>
        InventoryFull = 5,
    }

    /// <summary>Pure rules of loot on the ground: reservation, pickup validation, expiry and the size cap.</summary>
    public static class GroundLootRules
    {
        /// <summary>Player message for a full inventory.</summary>
        public const string InventoryFullMessage = "Inventory is full.";

        /// <summary>Player message for a drop that belongs to someone else.</summary>
        public const string ReservedMessage = "That loot belongs to another player.";

        /// <summary>Player message for a drop beyond the pickup range.</summary>
        public const string TooFarMessage = "You are too far away.";

        /// <summary>True when <paramref name="clientId"/> may pick the entry up at <paramref name="serverTime"/>.</summary>
        public static bool MayPickUp(in GroundLootEntry entry, ulong clientId, double serverTime)
        {
            return !entry.IsReserved(serverTime) || entry.ReservedFor == clientId;
        }

        /// <summary>
        /// Validates a pickup request before the inventory is touched: the requester lives, stands
        /// within the pickup range and the drop is not reserved for someone else.
        /// </summary>
        /// <param name="entry">Requested entry.</param>
        /// <param name="requesterClientId">Client id of the requester.</param>
        /// <param name="requesterAlive">False when the requester is dead.</param>
        /// <param name="distanceCells">Distance between requester and drop in map cells.</param>
        /// <param name="serverTime">Current server time in seconds.</param>
        /// <param name="rules">Drop rules.</param>
        public static LootPickupResult CheckPickup(in GroundLootEntry entry, ulong requesterClientId, bool requesterAlive,
            float distanceCells, double serverTime, DropRules rules)
        {
            if (!requesterAlive)
            {
                return LootPickupResult.Dead;
            }
            if (distanceCells > rules.PickupRangeCells)
            {
                return LootPickupResult.TooFar;
            }
            return MayPickUp(entry, requesterClientId, serverTime) ? LootPickupResult.Ok : LootPickupResult.Reserved;
        }

        /// <summary>True when the entry's lifetime is over.</summary>
        public static bool IsExpired(in GroundLootEntry entry, double serverTime) => serverTime >= entry.ExpiresAt;

        /// <summary>Number of oldest entries to remove so that one more fits under the cap.</summary>
        /// <param name="currentCount">Entries on the ground.</param>
        /// <param name="rules">Drop rules.</param>
        public static int EntriesToEvict(int currentCount, DropRules rules)
        {
            return Math.Max(0, currentCount + 1 - rules.MaxItems);
        }

        /// <summary>
        /// <see cref="EntriesToEvict(int, DropRules)"/> for a drop that belongs to a group: the newest
        /// <paramref name="protectedNewest"/> entries are its own group and are never evicted, even if
        /// the group alone exceeds the cap.
        /// </summary>
        /// <param name="currentCount">Entries on the ground.</param>
        /// <param name="protectedNewest">Entries of the same group already on the ground.</param>
        /// <param name="rules">Drop rules.</param>
        public static int EntriesToEvict(int currentCount, int protectedNewest, DropRules rules)
        {
            return Math.Min(EntriesToEvict(currentCount, rules), Math.Max(0, currentCount - protectedNewest));
        }

        /// <summary>Entry for a new drop with its reservation and lifetime stamped from the rules.</summary>
        /// <param name="id">Id of the entry.</param>
        /// <param name="position">World position.</param>
        /// <param name="item">Item, or empty for gold.</param>
        /// <param name="count">Number of items.</param>
        /// <param name="gold">Amount of gold.</param>
        /// <param name="reservedFor">Owning client id or <see cref="GroundLootEntry.NoOwner"/>.</param>
        /// <param name="serverTime">Current server time in seconds.</param>
        /// <param name="rules">Drop rules.</param>
        public static GroundLootEntry CreateEntry(uint id, Vector2 position, ItemInstance item, int count, int gold,
            ulong reservedFor, double serverTime, DropRules rules)
        {
            return CreateEntry(id, position, item, count, gold, reservedFor, serverTime, rules.LifetimeSeconds,
                rules.OwnerReservedSeconds);
        }

        /// <summary>Entry for a new drop with its own lifetime and reservation time instead of the rules' values.</summary>
        /// <param name="id">Id of the entry.</param>
        /// <param name="position">World position.</param>
        /// <param name="item">Item, or empty for gold.</param>
        /// <param name="count">Number of items.</param>
        /// <param name="gold">Amount of gold.</param>
        /// <param name="reservedFor">Owning client id or <see cref="GroundLootEntry.NoOwner"/>.</param>
        /// <param name="serverTime">Current server time in seconds.</param>
        /// <param name="lifetimeSeconds">Seconds until the drop disappears.</param>
        /// <param name="reservedSeconds">Seconds only <paramref name="reservedFor"/> may pick the drop up.</param>
        public static GroundLootEntry CreateEntry(uint id, Vector2 position, ItemInstance item, int count, int gold,
            ulong reservedFor, double serverTime, double lifetimeSeconds, double reservedSeconds)
        {
            return new GroundLootEntry
            {
                Id = id,
                Position = position,
                Item = item,
                Count = count,
                Gold = gold,
                ReservedFor = reservedFor,
                ReservedUntil = reservedFor == GroundLootEntry.NoOwner ? serverTime : serverTime + reservedSeconds,
                ExpiresAt = serverTime + lifetimeSeconds,
            };
        }

        /// <summary>Text for the requester of a refused pickup; <c>null</c> when nothing should be shown.</summary>
        public static string Message(LootPickupResult result) => result switch
        {
            LootPickupResult.InventoryFull => InventoryFullMessage,
            LootPickupResult.Reserved => ReservedMessage,
            LootPickupResult.TooFar => TooFarMessage,
            _ => null,
        };

        /// <summary>
        /// Position for a drop: a random point within <paramref name="scatterCells"/> of the corpse
        /// that <paramref name="isFree"/> accepts; the corpse position after
        /// <paramref name="attempts"/> rejected points.
        /// </summary>
        public static Vector2 PickPosition(Vector2 corpse, float scatterCells, DropRandom random, Func<Vector2, Vector2, bool> isFree, int attempts)
        {
            for (int attempt = 0; attempt < attempts && scatterCells > 0f; attempt++)
            {
                float angle = (float)(random.NextUnit() * Math.PI * 2.0);
                float distance = scatterCells * Mathf.Sqrt((float)random.NextUnit());
                Vector2 candidate = corpse + World.CellMapSpace.EllipsePoint(distance, angle);
                if (isFree == null || isFree(corpse, candidate))
                {
                    return candidate;
                }
            }
            return corpse;
        }
    }
}
