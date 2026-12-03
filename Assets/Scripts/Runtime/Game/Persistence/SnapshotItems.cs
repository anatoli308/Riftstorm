using System;
using System.Collections.Generic;
using Riftstorm.Core.Characters;
using Riftstorm.Game.Items;

namespace Riftstorm.Game.Persistence
{
    /// <summary>
    /// Mapping between an <see cref="ItemInstance"/> and the <see cref="SnapshotItem"/> of a saved
    /// character. Pure: the caller supplies the template and affix lookups.
    /// </summary>
    public static class SnapshotItems
    {
        private const int MaxAffixScore = 100;

        /// <summary>The saved form of <paramref name="instance"/>.</summary>
        /// <param name="instance">Item instance; must not be empty.</param>
        public static SnapshotItem FromInstance(in ItemInstance instance)
        {
            SnapshotItem item = new()
            {
                Template = instance.TemplateId,
                Rarity = (int)instance.Rarity,
                Enchant = instance.EnchantLevel,
            };
            for (int slot = 0; slot < RarityRules.MaxAffixSlots; slot++)
            {
                (int id, byte score) = instance.GetAffix(slot);
                if (id != 0)
                {
                    item.Affixes ??= new List<SnapshotAffix>();
                    item.Affixes.Add(new SnapshotAffix { Slot = slot, Id = id, Score = score });
                }
            }
            if (instance.Gem0Id != 0 || instance.Gem1Id != 0 || instance.Gem2Id != 0 || instance.Gem3Id != 0)
            {
                item.Gems = new int[] { instance.Gem0Id, instance.Gem1Id, instance.Gem2Id, instance.Gem3Id };
            }
            return item;
        }

        /// <summary>
        /// Builds the instance of a saved item. Fails when its template no longer exists; affixes
        /// that no longer exist or sit in an invalid slot are dropped one by one.
        /// </summary>
        /// <param name="item">Saved item; may be <c>null</c>.</param>
        /// <param name="findTemplate">Resolves an item entry; <c>null</c> for an unknown one.</param>
        /// <param name="affixExists">True for an affix entry of the catalog; <c>null</c> accepts every affix.</param>
        /// <param name="result">Receives the dropped item and dropped affixes.</param>
        /// <param name="instance">The instance on success.</param>
        /// <param name="template">Template of the instance on success.</param>
        public static bool TryToInstance(SnapshotItem item, Func<int, ItemTemplate> findTemplate, Func<int, bool> affixExists,
            SnapshotApplyResult result, out ItemInstance instance, out ItemTemplate template)
        {
            instance = ItemInstance.Empty;
            template = item != null && item.Template > 0 ? findTemplate(item.Template) : null;
            if (template == null)
            {
                result.Dropped($"Item {item?.Template ?? 0} no longer exists and was dropped.");
                return false;
            }
            instance = ItemInstance.FromTemplate(item.Template);
            instance.Rarity = (ItemRarity)Math.Clamp(item.Rarity, (int)ItemRarity.Common, (int)ItemRarity.Legendary);
            instance.EnchantLevel = (byte)Math.Clamp(item.Enchant, 0, byte.MaxValue);
            RestoreAffixes(item, affixExists, result, ref instance);
            RestoreGems(item, ref instance);
            return true;
        }

        private static void RestoreAffixes(SnapshotItem item, Func<int, bool> affixExists, SnapshotApplyResult result,
            ref ItemInstance instance)
        {
            for (int index = 0; item.Affixes != null && index < item.Affixes.Count; index++)
            {
                SnapshotAffix affix = item.Affixes[index];
                if (affix == null || affix.Id <= 0)
                {
                    continue;
                }
                bool validSlot = affix.Slot >= 0 && affix.Slot < RarityRules.MaxAffixSlots;
                if (!validSlot || (affixExists != null && !affixExists(affix.Id)))
                {
                    result.Warn($"Affix {affix.Id} of item {item.Template} is no longer valid and was dropped.");
                    continue;
                }
                instance.SetAffix(affix.Slot, affix.Id, (byte)Math.Clamp(affix.Score, 0, MaxAffixScore));
            }
        }

        private static void RestoreGems(SnapshotItem item, ref ItemInstance instance)
        {
            if (item.Gems == null)
            {
                return;
            }
            instance.Gem0Id = GemAt(item.Gems, 0);
            instance.Gem1Id = GemAt(item.Gems, 1);
            instance.Gem2Id = GemAt(item.Gems, 2);
            instance.Gem3Id = GemAt(item.Gems, 3);
        }

        private static ushort GemAt(int[] gems, int socket)
        {
            return socket < gems.Length ? (ushort)Math.Clamp(gems[socket], 0, ushort.MaxValue) : (ushort)0;
        }
    }
}
