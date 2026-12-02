using UnityEngine;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Rules of the speed stats: cast speed on cast times, cooldown reduction on spell cooldowns and
    /// the MoveSpeed stat on movement. Pure; bounds come from <see cref="StatTuning"/>.
    /// </summary>
    public static class SpeedRules
    {
        private const float PercentToFactor = 0.01f;
        private const int PercentMax = 100;
        // Ein Spell mit Zauberzeit wird durch Cast-Tempo nie zum Instant.
        private const int MinCastTimeMs = 1;

        /// <summary>
        /// Cast time with cast speed: <c>base / (1 + percent/100)</c>, rounded, never below
        /// <see cref="StatTuning.MinHastedCastTimeMs"/> unless the base is shorter. An instant spell stays instant.
        /// </summary>
        /// <param name="baseCastTimeMs">Cast time of the spell in milliseconds.</param>
        /// <param name="castSpeedPercent">CastSpeed stat; 0 or less changes nothing.</param>
        public static int CastTimeMs(int baseCastTimeMs, int castSpeedPercent)
        {
            if (baseCastTimeMs <= 0)
            {
                return 0;
            }
            if (castSpeedPercent <= 0)
            {
                return baseCastTimeMs;
            }
            int hasted = Mathf.RoundToInt(baseCastTimeMs / (1f + (castSpeedPercent * PercentToFactor)));
            int floor = Mathf.Clamp(CombatTuning.Current.Stats.MinHastedCastTimeMs, MinCastTimeMs, baseCastTimeMs);
            return Mathf.Max(floor, hasted);
        }

        /// <summary>
        /// Spell cooldown with cooldown reduction: <c>base * (1 - percent/100)</c>, rounded; the
        /// percentage is capped by <see cref="StatTuning.MaxCooldownReductionPercent"/>.
        /// </summary>
        /// <param name="baseCooldownMs">Cooldown of the spell in milliseconds.</param>
        /// <param name="reductionPercent">CooldownReduction stat; 0 or less changes nothing.</param>
        public static int CooldownMs(int baseCooldownMs, int reductionPercent)
        {
            if (baseCooldownMs <= 0)
            {
                return 0;
            }
            int percent = Mathf.Clamp(reductionPercent, 0, CombatTuning.Current.Stats.MaxCooldownReductionPercent);
            return Mathf.RoundToInt(baseCooldownMs * ((PercentMax - percent) * PercentToFactor));
        }

        /// <summary>
        /// Movement speed factor of the MoveSpeed stat: <c>1 + percent/100</c>, the percentage capped
        /// by <see cref="StatTuning.MaxMoveSpeedBonusPercent"/>. Multiplied with the aura factor.
        /// </summary>
        /// <param name="moveSpeedPercent">MoveSpeed stat; 0 or less gives 1.</param>
        public static float MoveSpeedFactor(int moveSpeedPercent)
        {
            int percent = Mathf.Clamp(moveSpeedPercent, 0, CombatTuning.Current.Stats.MaxMoveSpeedBonusPercent);
            return 1f + (percent * PercentToFactor);
        }
    }
}
