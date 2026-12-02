using System;
using System.Threading;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Quality of an item template as the one rarity concept of the game: the template's
    /// <c>quality</c> decides the colour and how many affixes an instance rolls.
    /// 1 junk (grey), 2 common (white), 3 uncommon (green), 4 rare (blue), 5 epic (gold),
    /// 6 legendary (purple).
    /// </summary>
    public static class ItemQuality
    {
        /// <summary>Quality of junk items.</summary>
        public const int Junk = 1;

        /// <summary>Quality of common items.</summary>
        public const int Common = 2;

        /// <summary>Quality of uncommon items.</summary>
        public const int Uncommon = 3;

        /// <summary>Quality of rare items.</summary>
        public const int Rare = 4;

        /// <summary>Quality of epic items.</summary>
        public const int Epic = 5;

        /// <summary>Quality of legendary items.</summary>
        public const int Legendary = 6;

        /// <summary>Instance rarity that belongs to a template quality.</summary>
        /// <param name="quality">Value of <see cref="ItemTemplate.Quality"/>.</param>
        public static ItemRarity ToRarity(int quality)
        {
            if (quality >= Legendary) { return ItemRarity.Legendary; }
            return quality switch
            {
                Epic => ItemRarity.Epic,
                Rare => ItemRarity.Rare,
                Uncommon => ItemRarity.Magic,
                _ => ItemRarity.Common,
            };
        }

        /// <summary>Number of affixes an item of <paramref name="quality"/> rolls: up to 2 none, 3 one, 4 and above two.</summary>
        /// <param name="quality">Value of <see cref="ItemTemplate.Quality"/>.</param>
        public static int AffixCount(int quality) => RarityRules.AffixCount(ToRarity(quality));

        /// <summary>Rarity of the template <paramref name="templateId"/>; common when it is unknown.</summary>
        /// <param name="templateId">Entry of the item template.</param>
        public static ItemRarity RarityOfTemplate(int templateId)
        {
            ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(templateId);
            return template != null ? ToRarity(template.Quality) : ItemRarity.Common;
        }
    }

    /// <summary>
    /// Server: creates item instances whose rarity follows the template quality. Equippable items
    /// roll their affixes through <see cref="ItemRoller"/>; everything else carries none.
    /// </summary>
    public static class ItemFactory
    {
        private static long s_Sequence = DateTime.UtcNow.Ticks;

        /// <summary>Instance of <paramref name="templateId"/> for a deterministic <paramref name="seed"/>.</summary>
        /// <param name="templateId">Entry of the item template.</param>
        /// <param name="seed">Seed of the affix roll, e.g. from <see cref="ItemRoller.MakeSeed"/>.</param>
        public static ItemInstance Create(int templateId, ulong seed)
        {
            ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(templateId);
            if (template == null)
            {
                return ItemInstance.Empty;
            }
            ItemRarity rarity = ItemQuality.ToRarity(template.Quality);
            if (template.IsEquippable)
            {
                return ItemRoller.Roll(templateId, rarity, seed);
            }
            ItemInstance instance = ItemInstance.FromTemplate(templateId);
            instance.Rarity = rarity;
            return instance;
        }

        /// <summary>Instance of <paramref name="templateId"/> with a seed nobody else got from this server.</summary>
        /// <param name="templateId">Entry of the item template.</param>
        public static ItemInstance CreateNew(int templateId)
        {
            ulong sequence = (ulong)Interlocked.Increment(ref s_Sequence);
            return Create(templateId, ItemRoller.MakeSeed(sequence, (ulong)templateId, 0UL));
        }
    }
}
