using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.Items
{
    /// <summary>Outcome of checking whether a character may equip or use an item.</summary>
    public enum ItemRequirementResult
    {
        /// <summary>The character meets the requirements.</summary>
        Ok = 0,
        /// <summary>The character's level is below <see cref="ItemTemplate.RequiredLevel"/>.</summary>
        LevelTooLow = 1,
        /// <summary>The item belongs to another class (<see cref="ItemTemplate.RequiredClass"/>).</summary>
        WrongClass = 2,
    }

    /// <summary>
    /// Requirements of an item template on the character that equips or uses it.
    /// <c>required_class</c> is a class id (1..4), 0 = every class; the shipped data sets it only
    /// on the class tomes.
    /// </summary>
    public static class ItemRequirementRules
    {
        /// <summary>Checks level and class of a character against <paramref name="template"/>.</summary>
        /// <param name="template">Item template.</param>
        /// <param name="characterLevel">Level of the character.</param>
        /// <param name="characterClassId">Class id of the character; 0 when unknown (no class check).</param>
        public static ItemRequirementResult Check(ItemTemplate template, int characterLevel, int characterClassId)
        {
            if (template == null)
            {
                return ItemRequirementResult.Ok;
            }
            if (template.RequiredLevel > characterLevel)
            {
                return ItemRequirementResult.LevelTooLow;
            }
            if (template.RequiredClass > 0 && characterClassId > 0 && template.RequiredClass != characterClassId)
            {
                return ItemRequirementResult.WrongClass;
            }
            return ItemRequirementResult.Ok;
        }

        /// <summary>Message for the player; empty for <see cref="ItemRequirementResult.Ok"/>.</summary>
        /// <param name="result">Outcome of <see cref="Check"/>.</param>
        /// <param name="template">Template that was checked.</param>
        public static string Message(ItemRequirementResult result, ItemTemplate template)
        {
            switch (result)
            {
                case ItemRequirementResult.LevelTooLow:
                    return $"Requires level {template.RequiredLevel}.";
                case ItemRequirementResult.WrongClass:
                    ClassArchetype archetype = ProgressionTables.Current.FindClass(template.RequiredClass);
                    return archetype != null ? $"Requires class {archetype.Name}." : "Requires another class.";
                default:
                    return string.Empty;
            }
        }
    }

    /// <summary>Rules of putting an item into an equipment slot.</summary>
    public static class EquipRules
    {
        /// <summary>Message when combat cannot use an item in its slot (unknown model, blocked off-hand).</summary>
        public const string CannotUseMessage = "You cannot equip that.";

        /// <summary>Message when a two-handed weapon cannot stash off-hand and ranged weapon.</summary>
        public const string NoRoomMessage = "Inventory is full.";

        /// <summary>True when an item of <paramref name="type"/> belongs into <paramref name="slot"/>; rings fit both ring slots.</summary>
        /// <param name="slot">Equipment slot of the character.</param>
        /// <param name="type">Equip type of the item template.</param>
        public static bool SlotAccepts(EquipSlot slot, EquipType type)
        {
            if (type == EquipType.None || slot == EquipSlot.None)
            {
                return false;
            }
            return type.ToEquipSlot() == slot || (type == EquipType.Ring && slot == EquipSlot.Ring2);
        }

        /// <summary>
        /// True when everything a two-handed weapon pushes out of the hands fits into the inventory.
        /// All or nothing: the caller equips only when this holds.
        /// </summary>
        /// <param name="itemsToStash">Occupied slots among off-hand and ranged.</param>
        /// <param name="emptyInventorySlots">Empty inventory slots before the equip.</param>
        /// <param name="sourceSlotBecomesFree">True when the weapon's own inventory slot stays empty (no main hand to swap back).</param>
        public static bool TwoHandedStashFits(int itemsToStash, int emptyInventorySlots, bool sourceSlotBecomesFree)
        {
            int room = emptyInventorySlots + (sourceSlotBecomesFree ? 1 : 0);
            return itemsToStash <= room;
        }
    }
}
