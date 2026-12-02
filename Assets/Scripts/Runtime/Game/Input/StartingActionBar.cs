using System;
using System.Collections.Generic;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// Action bar of a character that has no saved loadout yet: the melee and the ranged
    /// auto-attack, then the starting abilities of a new character. Also names the local storage
    /// key of a character's loadout.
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
        /// <param name="start">What a new character starts with.</param>
        /// <param name="alwaysKnownSpells">Spells every character knows; apart from the two auto-attacks they stay off the bar.</param>
        /// <param name="slotCount">Number of slots to fill at most.</param>
        public static int[] Build(CharacterStart start, IReadOnlyList<int> alwaysKnownSpells, int slotCount)
        {
            int[] bar = new int[slotCount];
            int next = 0;
            Add(bar, ref next, MeleeAttackSpell);
            Add(bar, ref next, RangedAttackSpell);
            for (int index = 0; index < start.StartingSpells.Count; index++)
            {
                int spell = start.StartingSpells[index];
                if (!Contains(alwaysKnownSpells, spell))
                {
                    Add(bar, ref next, spell);
                }
            }
            return bar;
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
