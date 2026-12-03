using UnityEngine;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Texts and fill values the progression HUD shows (experience bar, character window, spellbook,
    /// level-up banner). Pure functions without Unity objects, so they can be tested directly.
    /// </summary>
    public static class ProgressionHudText
    {
        private const string Dash = "\u2014";

        /// <summary>Fill of the experience bar, 0..1. A level without a next one (highest level) is full.</summary>
        /// <param name="experience">Experience within the current level.</param>
        /// <param name="experienceToNextLevel">Experience the level needs; 0 at the highest level.</param>
        public static float ExperienceFill(int experience, int experienceToNextLevel)
        {
            if (experienceToNextLevel <= 0)
            {
                return 1f;
            }
            return Mathf.Clamp01(experience / (float)experienceToNextLevel);
        }

        /// <summary>Text on the experience bar, e.g. <c>Level 3  —  45 / 123 XP</c> or <c>Level 25 (max)</c>.</summary>
        /// <param name="level">Character level.</param>
        /// <param name="experience">Experience within the current level.</param>
        /// <param name="experienceToNextLevel">Experience the level needs; 0 at the highest level.</param>
        public static string ExperienceBar(int level, int experience, int experienceToNextLevel)
        {
            return experienceToNextLevel <= 0
                ? $"Level {level} (max)"
                : $"Level {level}  {Dash}  {experience} / {experienceToNextLevel} XP";
        }

        /// <summary>Experience line of the character window, e.g. <c>45 / 123 XP</c> or <c>Maximum level</c>.</summary>
        /// <param name="experience">Experience within the current level.</param>
        /// <param name="experienceToNextLevel">Experience the level needs; 0 at the highest level.</param>
        public static string Experience(int experience, int experienceToNextLevel)
        {
            return experienceToNextLevel <= 0 ? "Maximum level" : $"{experience} / {experienceToNextLevel} XP";
        }

        /// <summary>Rank title and level in one line, e.g. <c>Sergeant  —  Level 5</c>; without a title only the level.</summary>
        /// <param name="title">Rank title of the level; may be empty.</param>
        /// <param name="level">Character level.</param>
        public static string TitleAndLevel(string title, int level)
        {
            return string.IsNullOrEmpty(title) ? $"Level {level}" : $"{title}  {Dash}  Level {level}";
        }

        /// <summary>Level-up banner, e.g. <c>Level 3 — Lance Corporal</c>; without a title only the level.</summary>
        /// <param name="level">New level.</param>
        /// <param name="title">Rank title of the new level; may be empty.</param>
        public static string LevelUpBanner(int level, string title)
        {
            return string.IsNullOrEmpty(title) ? $"Level {level}" : $"Level {level} {Dash} {title}";
        }

        /// <summary>
        /// Rank caption of a known ability with its highest rank, e.g. <c>Rank 2/10</c>; only <c>Rank 1</c> for
        /// an ability that cannot be ranked up; empty for an unknown one.
        /// </summary>
        /// <param name="rank">Rank of the ability; 0 when it is not known.</param>
        /// <param name="highestRank">Highest rank the ability can reach; 1 or below for an ability without ranks.</param>
        public static string RankLabel(int rank, int highestRank)
        {
            if (rank <= 0)
            {
                return string.Empty;
            }
            return highestRank > 1 ? $"Rank {rank}/{highestRank}" : $"Rank {rank}";
        }

        /// <summary>
        /// Hint for unspent points next to the experience bar, e.g. <c>+5 [C]  +1 [P]</c>: the amount and
        /// the key of the window that spends it. Empty when nothing is unspent.
        /// </summary>
        /// <param name="statPoints">Unspent stat points.</param>
        /// <param name="skillPoints">Unspent skill and talent points.</param>
        /// <param name="statKey">Key that opens the character window.</param>
        /// <param name="skillKey">Key that opens the spellbook.</param>
        public static string UnspentPointsHint(int statPoints, int skillPoints, string statKey, string skillKey)
        {
            string stat = statPoints > 0 ? $"+{statPoints} [{statKey}]" : string.Empty;
            string skill = skillPoints > 0 ? $"+{skillPoints} [{skillKey}]" : string.Empty;
            return stat.Length > 0 && skill.Length > 0 ? $"{stat}  {skill}" : stat + skill;
        }

        /// <summary>Line with the unspent stat points, e.g. <c>Stat points: 5</c>.</summary>
        /// <param name="points">Unspent stat points.</param>
        public static string StatPoints(int points) => $"Stat points: {points}";

        /// <summary>Line with the unspent skill points, e.g. <c>Skill points: 1</c>.</summary>
        /// <param name="points">Unspent skill points.</param>
        public static string SkillPoints(int points) => $"Skill points: {points}";

        /// <summary>Line with both pools of the spellbook, e.g. <c>Skill points: 1   Talent points: 2</c>.</summary>
        /// <param name="skillPoints">Unspent skill points (abilities).</param>
        /// <param name="talentPoints">Unspent talent points (talents).</param>
        public static string SpellPoints(int skillPoints, int talentPoints)
        {
            return $"{SkillPoints(skillPoints)}   Talent points: {talentPoints}";
        }
    }
}
