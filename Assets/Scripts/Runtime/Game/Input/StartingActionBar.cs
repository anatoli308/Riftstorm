using System;
using System.Collections.Generic;
using Riftstorm.Game.Items;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// Action bar of a character that has no saved loadout yet: the melee auto-attack, the ranged
    /// auto-attack when the class starts with a ranged weapon, then the abilities of the class.
    /// Also names the local storage key of a character's loadout.
    /// </summary>
    public static class StartingActionBar
    {
        /// <summary>Spell entry of the melee auto-attack.</summary>
        public const int MeleeAttackSpell = 81;

        /// <summary>Spell entry of the ranged auto-attack.</summary>
        public const int RangedAttackSpell = 82;

        private const string LoadoutKeyPrefix = "Riftstorm.ActionBar.Loadout.";

        /// <summary>PlayerPrefs key of the loadout of the character <paramref name="characterName"/>; letter case is ignored.</summary>
        public static string LoadoutKey(string characterName)
        {
            return LoadoutKeyPrefix + (characterName ?? string.Empty).ToLowerInvariant();
        }

        /// <summary>Builds the bar; slots beyond the abilities stay empty (0).</summary>
        /// <param name="archetype">Class of the character; <c>null</c> gives only the melee auto-attack.</param>
        /// <param name="alwaysKnownSpells">Spells every character knows; they are not class abilities and stay off the bar.</param>
        /// <param name="findTemplate">Resolves an item entry of the starting items.</param>
        /// <param name="slotCount">Number of slots to fill at most.</param>
        public static int[] Build(ClassArchetype archetype, IReadOnlyList<int> alwaysKnownSpells,
            Func<int, ItemTemplate> findTemplate, int slotCount)
        {
            int[] bar = new int[slotCount];
            int next = 0;
            Add(bar, ref next, MeleeAttackSpell);
            if (archetype == null)
            {
                return bar;
            }
            if (StartsWithRangedWeapon(archetype, findTemplate))
            {
                Add(bar, ref next, RangedAttackSpell);
            }
            for (int index = 0; index < archetype.StartingSpells.Count; index++)
            {
                int spell = archetype.StartingSpells[index];
                if (!Contains(alwaysKnownSpells, spell))
                {
                    Add(bar, ref next, spell);
                }
            }
            return bar;
        }

        /// <summary>True when a starting item of the class goes into the ranged slot.</summary>
        public static bool StartsWithRangedWeapon(ClassArchetype archetype, Func<int, ItemTemplate> findTemplate)
        {
            for (int index = 0; index < archetype.StartingItems.Count; index++)
            {
                ItemTemplate template = findTemplate(archetype.StartingItems[index].Item);
                if (template != null && template.EquipType.ToEquipSlot() == EquipSlot.Ranged)
                {
                    return true;
                }
            }
            return false;
        }

        private static void Add(int[] bar, ref int next, int spell)
        {
            if (next < bar.Length && spell > 0 && Array.IndexOf(bar, spell, 0, next) < 0)
            {
                bar[next++] = spell;
            }
        }

        private static bool Contains(IReadOnlyList<int> spells, int spell)
        {
            if (spells == null)
            {
                return false;
            }
            for (int index = 0; index < spells.Count; index++)
            {
                if (spells[index] == spell)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
