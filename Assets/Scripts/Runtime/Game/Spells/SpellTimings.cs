using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Cast time and cooldown of a spell for one caster. The only place that combines the spell
    /// data with the rank of the spell (<see cref="SpellRankScaling"/>) and the CastSpeed and
    /// CooldownReduction stats (<see cref="SpeedRules"/>): server validation, the cast the server
    /// announces to the owner (cast bar, movement hold), the cooldown display and the tooltip all read it.
    /// </summary>
    public static class SpellTimings
    {
        /// <summary>
        /// Cast time of <paramref name="spell"/> for <paramref name="caster"/> at the caster's rank in
        /// milliseconds; 0 for an instant spell. Auto-attacks keep their wind-up: their pace is the swing timer.
        /// </summary>
        /// <param name="spell">Spell to cast.</param>
        /// <param name="caster">Casting unit; <c>null</c> gives the time of the data.</param>
        public static int CastTimeMs(SpellTemplate spell, ICombatUnit caster)
        {
            return spell == null ? 0 : CastTimeMs(spell, caster, SpellRankRules.RankOf(caster, spell.Entry));
        }

        /// <summary>Cast time like <see cref="CastTimeMs(SpellTemplate, ICombatUnit)"/>, at an explicit rank.</summary>
        /// <param name="spell">Spell to cast.</param>
        /// <param name="caster">Casting unit; <c>null</c> ignores the stats.</param>
        /// <param name="rank">Rank of the spell to evaluate.</param>
        public static int CastTimeMs(SpellTemplate spell, ICombatUnit caster, int rank)
        {
            if (spell == null || spell.CastTime <= 0)
            {
                return 0;
            }
            if (SpellMechanicRules.IsAutoAttack(spell))
            {
                return spell.CastTime;
            }
            int ranked = SpellRankScaling.Scale(spell, RankProperty.CastTime, rank, spell.CastTime);
            IUnitStats stats = caster?.Stats;
            return stats == null ? ranked : SpeedRules.CastTimeMs(ranked, stats.CastSpeed);
        }

        /// <summary>
        /// Cooldown of <paramref name="spell"/> for <paramref name="caster"/> at the caster's rank in
        /// milliseconds; 0 for a spell without cooldown. The global cooldown and the swing timer are not affected.
        /// </summary>
        /// <param name="spell">Spell that was cast.</param>
        /// <param name="caster">Casting unit; <c>null</c> gives the cooldown of the data.</param>
        public static int CooldownMs(SpellTemplate spell, ICombatUnit caster)
        {
            return spell == null ? 0 : CooldownMs(spell, caster, SpellRankRules.RankOf(caster, spell.Entry));
        }

        /// <summary>Cooldown like <see cref="CooldownMs(SpellTemplate, ICombatUnit)"/>, at an explicit rank.</summary>
        /// <param name="spell">Spell that was cast.</param>
        /// <param name="caster">Casting unit; <c>null</c> ignores the stats.</param>
        /// <param name="rank">Rank of the spell to evaluate.</param>
        public static int CooldownMs(SpellTemplate spell, ICombatUnit caster, int rank)
        {
            int ranked = RankedCooldownMs(spell, rank);
            IUnitStats stats = caster?.Stats;
            return stats == null ? ranked : SpeedRules.CooldownMs(ranked, stats.CooldownReduction);
        }

        /// <summary>
        /// Cooldown of <paramref name="spell"/> at <paramref name="rank"/> before the CooldownReduction
        /// stat, for callers that read the stat once for many spells.
        /// </summary>
        /// <param name="spell">Spell that was cast.</param>
        /// <param name="rank">Rank of the spell to evaluate.</param>
        public static int RankedCooldownMs(SpellTemplate spell, int rank)
        {
            if (spell == null || spell.Cooldown <= 0)
            {
                return 0;
            }
            return SpellRankScaling.Scale(spell, RankProperty.Cooldown, rank, spell.Cooldown);
        }
    }
}
