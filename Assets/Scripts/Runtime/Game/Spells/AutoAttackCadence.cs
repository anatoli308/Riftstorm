using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Takt der Auto-Attacks (<see cref="SpellMechanicRules.IsAutoAttack"/>): sie laufen auf
    /// dem Swing-Timer des <see cref="CooldownManager"/> statt auf dem globalen Cooldown.
    /// Das Intervall liefert die Einheit (<see cref="IUnitStats.MeleeAttackIntervalMs"/>,
    /// <see cref="IUnitStats.RangedAttackIntervalMs"/>).
    /// </summary>
    public static class AutoAttackCadence
    {
        /// <summary>True, wenn der Auto-Attack ein Fernkampfschuss ist (<see cref="SpellEffect.RangedAtk"/>).</summary>
        public static bool IsRanged(SpellTemplate spell)
        {
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                if (spell.GetEffect(slot).Effect == SpellEffect.RangedAtk)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Zeit zwischen zwei Starts des Auto-Attacks <paramref name="spell"/> in Millisekunden.
        /// </summary>
        public static int IntervalMs(ICombatUnit caster, SpellTemplate spell)
        {
            IUnitStats stats = caster.Stats;
            if (stats == null)
            {
                return SwingTimerRules.FallbackIntervalMs;
            }
            return IsRanged(spell) ? stats.RangedAttackIntervalMs : stats.MeleeAttackIntervalMs;
        }

        /// <summary>
        /// Dauer des Swing-Timers ab dem Abschluss des Casts: das Intervall abzueglich der
        /// Cast-Zeit, damit zwischen zwei Starts genau das Intervall liegt.
        /// </summary>
        public static int SwingTimerMs(ICombatUnit caster, SpellTemplate spell)
        {
            int remaining = IntervalMs(caster, spell) - spell.CastTime;
            return remaining > 0 ? remaining : 0;
        }
    }
}
