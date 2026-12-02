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

        /// <summary>Class and level in one line, e.g. <c>Paladin  —  Level 3</c>; without a class only the level.</summary>
        /// <param name="className">Display name of the class; may be empty.</param>
        /// <param name="level">Character level.</param>
        public static string ClassAndLevel(string className, int level)
        {
            return string.IsNullOrEmpty(className) ? $"Level {level}" : $"{className}  {Dash}  Level {level}";
        }

        /// <summary>Class and rank title for the player frame, e.g. <c>Paladin, Sergeant</c>; empty parts are left out.</summary>
        /// <param name="className">Display name of the class; may be empty.</param>
        /// <param name="title">Rank title of the level; may be empty.</param>
        public static string ClassAndTitle(string className, string title)
        {
            if (string.IsNullOrEmpty(title))
            {
                return className ?? string.Empty;
            }
            return string.IsNullOrEmpty(className) ? title : $"{className}, {title}";
        }

        /// <summary>Level-up banner, e.g. <c>Level 3 — Lance Corporal</c>; without a title only the level.</summary>
        /// <param name="level">New level.</param>
        /// <param name="title">Rank title of the new level; may be empty.</param>
        public static string LevelUpBanner(int level, string title)
        {
            return string.IsNullOrEmpty(title) ? $"Level {level}" : $"Level {level} {Dash} {title}";
        }

        /// <summary>Rank caption of a known ability, e.g. <c>Rank 2</c>; empty for an unknown one.</summary>
        /// <param name="rank">Rank of the ability; 0 when it is not known.</param>
        public static string RankLabel(int rank)
        {
            return rank > 0 ? $"Rank {rank}" : string.Empty;
        }

        /// <summary>
        /// Hint for unspent points next to the experience bar, e.g. <c>+5 [C]  +1 [P]</c>: the amount and
        /// the key of the window that spends it. Empty when nothing is unspent.
        /// </summary>
        /// <param name="statPoints">Unspent stat points.</param>
        /// <param name="skillPoints">Unspent skill points.</param>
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
    }
}
