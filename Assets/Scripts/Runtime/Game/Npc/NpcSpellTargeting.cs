using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Game.World;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Target rules for NPC spell slots (<see cref="NpcSpellTargetType"/>). The caller supplies the
    /// candidate units; ranges are map cells between the feet.
    /// </summary>
    public static class NpcSpellTargeting
    {
        /// <summary>Search range in cells for a spell that carries no range of its own.</summary>
        public static float FallbackRangeCells => NpcTuning.Current.SpellFallbackRangeCells;

        /// <summary>Range in cells within which a slot of <paramref name="spell"/> looks for its target.</summary>
        /// <param name="spell">Spell of the slot.</param>
        /// <param name="caster">Casting NPC; its rank scales the range like the server validation does.</param>
        public static float RangeCells(SpellTemplate spell, ICombatUnit caster)
        {
            float cells = SpellUtils.RangeCells(spell, caster);
            return cells > 0f ? cells : FallbackRangeCells;
        }

        /// <summary>
        /// Target type a slot really uses. A type the spell cannot serve falls back: a friendly
        /// pick for a spell that only hits enemies becomes the victim, an enemy pick for a spell
        /// that only helps allies becomes the default.
        /// </summary>
        /// <param name="configured">Type from the template slot.</param>
        /// <param name="canTargetFriendly">Whether the spell can affect allies.</param>
        /// <param name="canTargetHostile">Whether the spell can affect enemies.</param>
        public static NpcSpellTargetType Effective(NpcSpellTargetType configured, bool canTargetFriendly, bool canTargetHostile)
        {
            bool friendlyPick = configured == NpcSpellTargetType.RandomFriendly
                || configured == NpcSpellTargetType.MissingMostHpFriendly;
            bool hostilePick = configured == NpcSpellTargetType.Victim || configured == NpcSpellTargetType.RandomHated;
            if (friendlyPick && !canTargetFriendly)
            {
                return NpcSpellTargetType.Victim;
            }
            if (hostilePick && canTargetFriendly && !canTargetHostile)
            {
                return NpcSpellTargetType.Default;
            }
            return configured;
        }

        /// <summary>
        /// Target of a slot without target type: a spell that only helps allies goes to the caster,
        /// everything else to the victim. A heal is not cast on a caster at full health.
        /// </summary>
        /// <returns>The target, or <c>null</c> when the slot should not cast.</returns>
        public static ICombatUnit PickDefault(ICombatUnit caster, ICombatUnit victim, bool friendlyOnly, bool heals)
        {
            if (!friendlyOnly)
            {
                return victim;
            }
            return heals && !IsMissingHealth(caster) ? null : caster;
        }

        /// <summary>Random living candidate within range, or <c>null</c> when there is none.</summary>
        /// <param name="candidates">Units to choose from; dead or missing entries are skipped.</param>
        /// <param name="origin">Position of the caster.</param>
        /// <param name="rangeCells">Largest distance to the caster in cells.</param>
        /// <param name="randomIndex">Random source: an index from 0 (inclusive) to its argument (exclusive).</param>
        public static ICombatUnit PickRandom(IReadOnlyList<ICombatUnit> candidates, Vector3 origin, float rangeCells,
            Func<int, int> randomIndex)
        {
            int eligible = 0;
            for (int index = 0; index < candidates.Count; index++)
            {
                if (IsEligible(candidates[index], origin, rangeCells)) { eligible++; }
            }
            if (eligible == 0)
            {
                return null;
            }
            int pick = Mathf.Clamp(randomIndex(eligible), 0, eligible - 1);
            for (int index = 0; index < candidates.Count; index++)
            {
                if (IsEligible(candidates[index], origin, rangeCells) && pick-- == 0)
                {
                    return candidates[index];
                }
            }
            return null;
        }

        /// <summary>
        /// Living candidate within range that misses the largest share of its health, or
        /// <c>null</c> when nobody misses any.
        /// </summary>
        public static ICombatUnit PickMostInjured(IReadOnlyList<ICombatUnit> candidates, Vector3 origin, float rangeCells)
        {
            ICombatUnit best = null;
            float bestMissing = 0f;
            for (int index = 0; index < candidates.Count; index++)
            {
                ICombatUnit candidate = candidates[index];
                if (!IsEligible(candidate, origin, rangeCells) || candidate.MaxHealth <= 0)
                {
                    continue;
                }
                float missing = 1f - (float)candidate.Health / candidate.MaxHealth;
                if (missing > bestMissing)
                {
                    bestMissing = missing;
                    best = candidate;
                }
            }
            return best;
        }

        /// <summary>True when a living unit is below its maximum health.</summary>
        public static bool IsMissingHealth(ICombatUnit unit)
        {
            return unit != null && !unit.IsDead && unit.Health < unit.MaxHealth;
        }

        private static bool IsEligible(ICombatUnit candidate, Vector3 origin, float rangeCells)
        {
            return candidate != null && !candidate.IsDead
                && CellMapSpace.CellDistance(candidate.Position - origin) <= rangeCells;
        }
    }
}
