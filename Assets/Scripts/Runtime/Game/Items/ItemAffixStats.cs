using System;
using UnityEngine;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Stat bonuses of the rolled affixes of an item instance. An affix value is scaled by its
    /// roll score: score 0 gives 50 %, score 100 gives 100 % of the catalog value, rounded.
    /// </summary>
    public static class ItemAffixStats
    {
        private const int StatSlotsPerAffix = 4;
        private const float MinScoreFactor = 0.5f;
        private const float ScoreRange = 200f;

        /// <summary>Catalog value of an affix stat scaled by the roll <paramref name="score"/> (0..100).</summary>
        public static int ScaledValue(float statValue, byte score)
        {
            return Mathf.RoundToInt(statValue * (MinScoreFactor + score / ScoreRange));
        }

        /// <summary>
        /// Reports every stat bonus of both affix slots (prefix and suffix) of <paramref name="instance"/>.
        /// </summary>
        /// <param name="instance">Item instance; an empty one reports nothing.</param>
        /// <param name="findAffix">Resolves an affix id; <c>null</c> results are skipped.</param>
        /// <param name="addStat">Receives stat type and scaled value of each bonus.</param>
        public static void Accumulate(in ItemInstance instance, Func<int, ItemAffix> findAffix, Action<int, int> addStat)
        {
            if (instance.IsEmpty)
            {
                return;
            }
            for (int affixSlot = 0; affixSlot < RarityRules.MaxAffixSlots; affixSlot++)
            {
                (ushort affixId, byte score) = instance.GetAffix(affixSlot);
                ItemAffix affix = affixId != 0 ? findAffix(affixId) : null;
                if (affix == null)
                {
                    continue;
                }
                for (int statSlot = 0; statSlot < StatSlotsPerAffix; statSlot++)
                {
                    (int statType, float statValue) = affix.GetStat(statSlot);
                    int scaled = statType > 0 ? ScaledValue(statValue, score) : 0;
                    if (scaled != 0)
                    {
                        addStat(statType, scaled);
                    }
                }
            }
        }

        /// <summary>Affix of the shipped catalog, or <c>null</c>.</summary>
        /// <param name="affixId">Entry of the affix.</param>
        public static ItemAffix FindInCatalog(int affixId)
        {
            return AffixCatalogLoader.TryGetAffix(affixId, out ItemAffix affix) ? affix : null;
        }
    }
}
