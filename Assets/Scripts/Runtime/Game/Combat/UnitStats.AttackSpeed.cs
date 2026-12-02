using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Combat
{
    public sealed partial class UnitStats
    {
        /// <inheritdoc/>
        public int MeleeAttackIntervalMs => GetAttackIntervalMs(ranged: false);

        /// <inheritdoc/>
        public int RangedAttackIntervalMs => GetAttackIntervalMs(ranged: true);

        /// <summary>
        /// Effektives Auto-Attack-Intervall aus der Waffe der passenden Art, dem Cooldown-Stat
        /// (Ausruestung und Auren), den Tempo-Auren und dem AttackSpeed-Stat; beide Tempo-Quellen
        /// bilden zusammen einen Faktor. Auf dem Server autoritativ, auf dem
        /// Client aus den replizierten Auren rekonstruiert. NPCs takten ihre Angriffe selbst
        /// und erhalten hier nur den Fallback.
        /// </summary>
        private int GetAttackIntervalMs(bool ranged)
        {
            StatId stat = ranged ? StatId.RangedCooldown : StatId.MeleeCooldown;
            GetStatAuraModifiers(stat, out int flat, out int pct);
            int speedPct = GetAuraPctMod(ranged ? AuraType.ModifyRangedSpeedPct : AuraType.ModifyMeleeSpeedPct)
                + GetEffectiveStat(StatId.AttackSpeed);
            return SwingTimerRules.ComputeIntervalMs(
                SwingTimerRules.BaseIntervalMs(GetAutoAttackWeapon(ranged)),
                GetUnmodifiedStat(stat) + flat,
                pct,
                speedPct);
        }

        /// <summary>Waffe, deren Intervall fuer die Angriffsart gilt; <c>null</c> ohne passende Waffe.</summary>
        private WeaponDefinition GetAutoAttackWeapon(bool ranged)
        {
            if (m_PlayerCombat == null)
            {
                return null;
            }
            if (ranged)
            {
                return m_PlayerCombat.CurrentRangedWeapon;
            }
            WeaponDefinition weapon = m_PlayerCombat.CurrentWeapon;
            return weapon != null && !weapon.IsRanged ? weapon : null;
        }
    }
}
