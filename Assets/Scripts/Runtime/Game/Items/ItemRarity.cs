namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Rarity-Stufen fuer gerollte Item-Instanzen, abgeleitet aus der
    /// Template-Qualitaet (<see cref="ItemQuality.ToRarity"/>). Wie viele
    /// Affixe eine Stufe rollt, steht in <see cref="RarityTiers"/>
    /// (<c>items/_rarity.json</c>); <see cref="RarityRules.GemCount"/> nennt die
    /// Gem-Slots.
    /// <para>
    /// Reihenfolge ist stabil; numerische Werte gehen ueber die
    /// <c>NetworkList&lt;ItemInstance&gt;</c>-Serialisierung als
    /// <see cref="byte"/> auf Draht, daher nicht umnummerieren.
    /// </para>
    /// </summary>
    public enum ItemRarity : byte
    {
        /// <summary>Qualitaet 1 und 2 (Junk, Normal).</summary>
        Common = 0,
        /// <summary>Qualitaet 3.</summary>
        Magic = 1,
        /// <summary>Qualitaet 4.</summary>
        Rare = 2,
        /// <summary>Qualitaet 5.</summary>
        Epic = 3,
        /// <summary>Qualitaet 6.</summary>
        Legendary = 4,
    }

    /// <summary>
    /// Feste Slot-Grenzen einer <see cref="ItemInstance"/>: Affix-Slots 0..2 sind
    /// Prefixe, 3..5 Suffixe.
    /// </summary>
    public static class RarityRules
    {
        /// <summary>Anzahl Prefix-Slots einer Instanz.</summary>
        public const int MaxPrefixSlots = 3;

        /// <summary>Anzahl Suffix-Slots einer Instanz.</summary>
        public const int MaxSuffixSlots = 3;

        /// <summary>Index des ersten Suffix-Slots.</summary>
        public const int FirstSuffixSlot = MaxPrefixSlots;

        /// <summary>Maximale Anzahl Affix-Slots ueber alle Rarities — fixe Groesse in <see cref="ItemInstance"/>.</summary>
        public const int MaxAffixSlots = MaxPrefixSlots + MaxSuffixSlots;

        /// <summary>Maximale Anzahl Gem-Sockets ueber alle Rarities — fixe Array-Groesse in <see cref="ItemInstance"/>.</summary>
        public const int MaxGemSlots = 4;

        /// <summary>True, wenn <paramref name="slotIndex"/> ein Prefix-Slot ist.</summary>
        /// <param name="slotIndex">Affix-Slot 0..5.</param>
        public static bool IsPrefixSlot(int slotIndex) => slotIndex >= 0 && slotIndex < FirstSuffixSlot;

        /// <summary>Anzahl Gem-Sockets, die fuer die angegebene Rarity verfuegbar sind.</summary>
        public static int GemCount(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Common => 0,
            ItemRarity.Magic => 0,
            ItemRarity.Rare => 0,
            ItemRarity.Epic => 2,
            ItemRarity.Legendary => 4,
            _ => 0,
        };
    }
}
