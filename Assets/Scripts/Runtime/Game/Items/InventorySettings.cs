using System;
using Riftstorm.Core.Configuration;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Size of the inventory: the backpack every character has, the number of bag slots and the
    /// largest bag. Immutable; <c>StreamingAssets/items/_inventory.json</c> ships exactly the
    /// defaults in code.
    /// </summary>
    public sealed class InventorySettings
    {
        private const int MaxBackpackSlots = 100;
        private const int MaxBagSlotCount = 8;
        private const int LargestBagSize = 40;

        private static InventorySettings s_Current;

        /// <summary>Settings with the defaults in code; used when no file was loaded.</summary>
        public static InventorySettings Default { get; } = new(TuningJson.DefaultsOnly);

        /// <summary>Settings the item code reads; <c>null</c> selects the defaults. Tests assign their own.</summary>
        public static InventorySettings Current
        {
            get => s_Current ?? Default;
            set => s_Current = value;
        }

        /// <summary>Slots of the backpack, the part of the inventory that needs no bag.</summary>
        public int BackpackSlots { get; }

        /// <summary>Number of slots a character can equip bags in.</summary>
        public int BagSlotCount { get; }

        /// <summary>Most slots a single bag adds; larger templates count as this size.</summary>
        public int MaxBagSize { get; }

        /// <summary>Slots of the inventory with the largest bag in every bag slot; size of the replicated slot list.</summary>
        public int MaxSlots => BackpackSlots + (BagSlotCount * MaxBagSize);

        private InventorySettings(TuningJson json)
        {
            BackpackSlots = json.Int(TuningJson.RootGroup, "backpack_slots", 20, 1, MaxBackpackSlots);
            BagSlotCount = json.Int(TuningJson.RootGroup, "bag_slot_count", 4, 0, MaxBagSlotCount);
            MaxBagSize = json.Int(TuningJson.RootGroup, "max_bag_size", 24, 1, LargestBagSize);
            json.WarnUnknownKeys();
        }

        /// <summary>Settings from the text of the inventory file; problems keep the default of that key.</summary>
        /// <param name="json">Text of <c>_inventory.json</c>.</param>
        /// <param name="warn">Receives one message per problem; may be <c>null</c>.</param>
        public static InventorySettings FromJson(string json, Action<string> warn)
        {
            TuningJson document = TuningJson.Parse(json, warn);
            return document != null ? new InventorySettings(document) : Default;
        }

        /// <summary>Slots <paramref name="template"/> adds as an equipped bag; 0 when it is no bag.</summary>
        /// <param name="template">Item template; may be <c>null</c>.</param>
        public int BagSize(ItemTemplate template)
        {
            return template == null || !template.IsBag ? 0 : Math.Min(template.BagSlots, MaxBagSize);
        }
    }
}
