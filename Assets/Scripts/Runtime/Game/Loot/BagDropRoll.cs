using System.Collections.Generic;

namespace Riftstorm.Game.Loot
{
    /// <summary>A bag NPCs can drop.</summary>
    public readonly struct BagDrop
    {
        /// <summary>Entry of the bag template.</summary>
        public int Item { get; }

        /// <summary>Required level of the bag; NPCs below it never drop it.</summary>
        public int RequiredLevel { get; }

        /// <summary>Slots the bag adds.</summary>
        public int Slots { get; }

        /// <summary>Creates the entry.</summary>
        public BagDrop(int item, int requiredLevel, int slots)
        {
            Item = item;
            RequiredLevel = requiredLevel;
            Slots = slots;
        }
    }

    /// <summary>
    /// Bag roll of a kill. Pure: one chance roll by rank; a hit yields the largest bag whose required
    /// level is not above the NPC level, or with <see cref="DropRules.BagSmallerChancePercent"/> the
    /// next smaller one.
    /// </summary>
    public static class BagDropRoll
    {
        private const int None = -1;

        /// <summary>Rolls the bag of one kill.</summary>
        /// <param name="npcLevel">Level of the killed NPC.</param>
        /// <param name="rank">Rank of the NPC.</param>
        /// <param name="bags">Bags that can drop.</param>
        /// <param name="rules">Drop rules.</param>
        /// <param name="random">Random numbers of this kill; untouched when no bag can drop at all.</param>
        /// <returns>Entry of the dropped bag; 0 when the kill drops none.</returns>
        public static int Roll(int npcLevel, LootRank rank, IReadOnlyList<BagDrop> bags, DropRules rules, DropRandom random)
        {
            if (bags.Count == 0 || !random.Chance(rules.BagChancePercent(rank)))
            {
                return 0;
            }
            int largest = LargestBelow(bags, npcLevel, int.MaxValue);
            if (largest == None)
            {
                return 0;
            }
            int smaller = LargestBelow(bags, npcLevel, bags[largest].Slots);
            bool takeSmaller = smaller != None && random.Chance(rules.BagSmallerChancePercent);
            return bags[takeSmaller ? smaller : largest].Item;
        }

        /// <summary>Index of the largest bag with fewer than <paramref name="slotLimit"/> slots that <paramref name="npcLevel"/> allows.</summary>
        private static int LargestBelow(IReadOnlyList<BagDrop> bags, int npcLevel, int slotLimit)
        {
            int best = None;
            for (int index = 0; index < bags.Count; index++)
            {
                BagDrop bag = bags[index];
                if (bag.RequiredLevel <= npcLevel && bag.Slots < slotLimit && (best == None || bag.Slots > bags[best].Slots))
                {
                    best = index;
                }
            }
            return best;
        }
    }
}
