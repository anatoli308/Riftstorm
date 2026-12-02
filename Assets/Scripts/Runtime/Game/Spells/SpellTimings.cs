using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Cast time and cooldown of a spell for one caster. The only place that combines the spell
    /// data with the CastSpeed and CooldownReduction stats (<see cref="SpeedRules"/>): server
    /// validation, the cast the server announces to the owner (cast bar, movement hold) and the
    /// tooltip all read it.
    /// </summary>
    public static class SpellTimings
    {
        /// <summary>
        /// Cast time of <paramref name="spell"/> for <paramref name="caster"/> in milliseconds;
        /// 0 for an instant spell. Auto-attacks keep their wind-up: their pace is the swing timer.
        /// </summary>
        /// <param name="spell">Spell to cast.</param>
        /// <param name="caster">Casting unit; <c>null</c> gives the time of the data.</param>
        public static int CastTimeMs(SpellTemplate spell, ICombatUnit caster)
        {
            if (spell == null || spell.CastTime <= 0)
            {
                return 0;
            }
            IUnitStats stats = caster?.Stats;
            if (stats == null || SpellMechanicRules.IsAutoAttack(spell))
            {
                return spell.CastTime;
            }
            return SpeedRules.CastTimeMs(spell.CastTime, stats.CastSpeed);
        }

        /// <summary>
        /// Cooldown of <paramref name="spell"/> for <paramref name="caster"/> in milliseconds; 0 for a
        /// spell without cooldown. The global cooldown and the swing timer are not affected.
        /// </summary>
        /// <param name="spell">Spell that was cast.</param>
        /// <param name="caster">Casting unit; <c>null</c> gives the cooldown of the data.</param>
        public static int CooldownMs(SpellTemplate spell, ICombatUnit caster)
        {
            if (spell == null || spell.Cooldown <= 0)
            {
                return 0;
            }
            IUnitStats stats = caster?.Stats;
            return stats == null ? spell.Cooldown : SpeedRules.CooldownMs(spell.Cooldown, stats.CooldownReduction);
        }
    }
}
