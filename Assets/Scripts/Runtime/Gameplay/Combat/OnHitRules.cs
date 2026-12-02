using UnityEngine;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Rules of the stats that react to a landed hit: life steal and mana steal of the attacker and
    /// thorns of the victim. Pure.
    /// </summary>
    public static class OnHitRules
    {
        private const int PercentMax = 100;

        /// <summary>
        /// Amount a steal stat returns for a direct physical hit: <paramref name="stealPercent"/>
        /// percent of the damage dealt, rounded down.
        /// </summary>
        /// <param name="damageDealt">Health the hit removed.</param>
        /// <param name="stealPercent">LifeSteal or ManaSteal stat, counted up to 100.</param>
        public static int StealAmount(int damageDealt, int stealPercent)
        {
            if (damageDealt <= 0 || stealPercent <= 0)
            {
                return 0;
            }
            return (int)((long)damageDealt * Mathf.Min(PercentMax, stealPercent) / PercentMax);
        }

        /// <summary>
        /// Damage the Thorns stat returns to a melee attacker: the flat stat value, reduced by the
        /// attacker's armour like any physical hit of the thorns owner; no roll, no crit.
        /// </summary>
        /// <param name="thorns">Thorns stat of the victim.</param>
        /// <param name="attacker">Unit that landed the melee hit.</param>
        /// <param name="ownerLevel">Level of the unit whose thorns deal the damage.</param>
        public static int ThornsDamage(int thorns, IUnitStats attacker, int ownerLevel)
        {
            if (thorns <= 0 || attacker == null)
            {
                return 0;
            }
            return Mathf.Max(0, CombatFormulas.ApplyArmorReduction(thorns, attacker.Armor, ownerLevel));
        }
    }
}
