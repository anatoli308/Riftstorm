using UnityEngine;

namespace Riftstorm.Game.Loot
{
    /// <summary>
    /// A group of drops that land together around one point with their own lifetime and
    /// reservation (the belongings of a player who died in hardcore PvP). The registry counts
    /// the entries it placed, so that a large group never evicts its own drops under the size cap.
    /// </summary>
    public struct LootBatch
    {
        /// <summary>World position the drops scatter around.</summary>
        public readonly Vector2 Origin;

        /// <summary>Scatter radius in map cells.</summary>
        public readonly float ScatterCells;

        /// <summary>Seconds until the drops disappear.</summary>
        public readonly float LifetimeSeconds;

        /// <summary>Seconds only <see cref="ReservedFor"/> may pick the drops up.</summary>
        public readonly float ReservedSeconds;

        /// <summary>Owning client id or <see cref="GroundLootEntry.NoOwner"/>.</summary>
        public readonly ulong ReservedFor;

        /// <summary>Entries of this group already on the ground.</summary>
        public int Placed { get; internal set; }

        /// <summary>Creates an empty group.</summary>
        /// <param name="origin">World position the drops scatter around.</param>
        /// <param name="scatterCells">Scatter radius in map cells.</param>
        /// <param name="lifetimeSeconds">Seconds until the drops disappear.</param>
        /// <param name="reservedSeconds">Seconds only <paramref name="reservedFor"/> may pick the drops up.</param>
        /// <param name="reservedFor">Owning client id or <see cref="GroundLootEntry.NoOwner"/>.</param>
        public LootBatch(Vector2 origin, float scatterCells, float lifetimeSeconds, float reservedSeconds, ulong reservedFor)
        {
            Origin = origin;
            ScatterCells = scatterCells;
            LifetimeSeconds = lifetimeSeconds;
            ReservedSeconds = reservedSeconds;
            ReservedFor = reservedFor;
            Placed = 0;
        }
    }
}
