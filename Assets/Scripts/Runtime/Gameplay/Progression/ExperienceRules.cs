using System;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>Experience a player gets for killing an NPC.</summary>
    public static class ExperienceRules
    {
        // Rundet Gleitkomma-Rauschen weg, bevor auf ganze Punkte gerundet wird (19.4999997 -> 19.5 -> 20).
        private const int NoiseDecimals = 3;

        /// <summary>
        /// Factor from the level difference <c>npcLevel - playerLevel</c>: 0 at or beyond the grey
        /// difference, reduced per level below the player, raised per level above up to the cap.
        /// </summary>
        /// <param name="rules">Progression rules.</param>
        /// <param name="npcLevel">Level of the killed NPC.</param>
        /// <param name="playerLevel">Level of the player.</param>
        public static double LevelMultiplier(ProgressionRules rules, int npcLevel, int playerLevel)
        {
            int difference = npcLevel - playerLevel;
            if (difference <= -rules.GreyLevelDifference)
            {
                return 0d;
            }
            if (difference < 0)
            {
                return Math.Max(rules.MinMultiplier, 1d + (double)rules.PenaltyPerLevelBelow * difference);
            }
            return Math.Min(rules.MaxBonusMultiplier, 1d + (double)rules.BonusPerLevelAbove * difference);
        }

        /// <summary>Factor from the rank of the NPC; a boss that is also an elite counts as boss.</summary>
        /// <param name="rules">Progression rules.</param>
        /// <param name="isElite">Whether the NPC is an elite.</param>
        /// <param name="isBoss">Whether the NPC is a boss.</param>
        public static double RankMultiplier(ProgressionRules rules, bool isElite, bool isBoss)
        {
            if (isBoss)
            {
                return rules.BossMultiplier;
            }
            return isElite ? rules.EliteMultiplier : 1d;
        }

        /// <summary>
        /// Experience of one recipient: <c>kill_exp(npc level) x rank x level multiplier / recipients</c>,
        /// rounded; at least 1 as long as the level multiplier is above 0.
        /// </summary>
        /// <param name="tables">Level table; the NPC level is clamped to it.</param>
        /// <param name="rules">Progression rules.</param>
        /// <param name="npcLevel">Level of the killed NPC.</param>
        /// <param name="isElite">Whether the NPC is an elite.</param>
        /// <param name="isBoss">Whether the NPC is a boss.</param>
        /// <param name="playerLevel">Level of the recipient.</param>
        /// <param name="recipientCount">Number of players that share the kill.</param>
        public static int KillExperience(
            ProgressionTables tables,
            ProgressionRules rules,
            int npcLevel,
            bool isElite,
            bool isBoss,
            int playerLevel,
            int recipientCount)
        {
            double levelMultiplier = LevelMultiplier(rules, npcLevel, playerLevel);
            if (levelMultiplier <= 0d)
            {
                return 0;
            }
            double share = tables.GetLevel(npcLevel).KillExperience
                * RankMultiplier(rules, isElite, isBoss)
                * levelMultiplier
                / Math.Max(1, recipientCount);
            double rounded = Math.Round(Math.Round(share, NoiseDecimals), MidpointRounding.AwayFromZero);
            return (int)Math.Clamp(rounded, 1d, int.MaxValue);
        }

        /// <summary>Kill experience raised by the ExperienceBonus stat: <c>experience x (1 + percent/100)</c>, rounded.</summary>
        /// <param name="experience">Experience of the kill.</param>
        /// <param name="bonusPercent">ExperienceBonus stat of the recipient; 0 or less changes nothing.</param>
        public static int WithBonus(int experience, int bonusPercent)
        {
            if (experience <= 0 || bonusPercent <= 0)
            {
                return experience;
            }
            double raised = experience * (1d + bonusPercent / 100d);
            return (int)Math.Clamp(Math.Round(Math.Round(raised, NoiseDecimals), MidpointRounding.AwayFromZero), 1d, int.MaxValue);
        }
    }

    /// <summary>Health and mana a unit regains per regeneration tick.</summary>
    public static class RegenerationRules
    {
        private const int NoiseDecimals = 3;

        /// <summary>
        /// Health a living player regains per tick. In combat <c>Regeneration / divisor</c>; out of
        /// combat a percentage of the maximum plus <c>Regeneration / divisor</c>. Rounded.
        /// </summary>
        /// <param name="rules">Progression rules.</param>
        /// <param name="inCombat">Whether the player is in combat.</param>
        /// <param name="maxHealth">Maximum health.</param>
        /// <param name="regeneration">Regeneration stat.</param>
        public static int PlayerHealthPerTick(ProgressionRules rules, bool inCombat, int maxHealth, int regeneration)
        {
            return inCombat
                ? RoundAmount(regeneration / (double)rules.InCombatHealthStatDivisor)
                : RoundAmount(maxHealth * (double)rules.OutOfCombatHealthPercent / 100d
                    + regeneration / (double)rules.OutOfCombatStatDivisor);
        }

        /// <summary>Mana a living player regains per tick; as health, with the Meditate stat.</summary>
        /// <param name="rules">Progression rules.</param>
        /// <param name="inCombat">Whether the player is in combat.</param>
        /// <param name="maxMana">Maximum mana.</param>
        /// <param name="meditate">Meditate stat.</param>
        public static int PlayerManaPerTick(ProgressionRules rules, bool inCombat, int maxMana, int meditate)
        {
            return inCombat
                ? RoundAmount(meditate / (double)rules.InCombatManaStatDivisor)
                : RoundAmount(maxMana * (double)rules.OutOfCombatManaPercent / 100d
                    + meditate / (double)rules.OutOfCombatStatDivisor);
        }

        /// <summary>Mana a living NPC regains per tick: a percentage of the maximum in combat, nothing otherwise.</summary>
        /// <param name="rules">Progression rules.</param>
        /// <param name="inCombat">Whether the NPC is in combat.</param>
        /// <param name="maxMana">Maximum mana.</param>
        public static int NpcManaPerTick(ProgressionRules rules, bool inCombat, int maxMana)
        {
            return inCombat ? RoundAmount(maxMana * (double)rules.NpcInCombatManaPercent / 100d) : 0;
        }

        private static int RoundAmount(double amount)
        {
            double rounded = Math.Round(Math.Round(amount, NoiseDecimals), MidpointRounding.AwayFromZero);
            return (int)Math.Clamp(rounded, 0d, int.MaxValue);
        }
    }
}
