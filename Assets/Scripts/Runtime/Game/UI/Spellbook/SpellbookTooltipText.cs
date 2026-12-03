using Riftstorm.Game.Combat;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.UI.Spellbook
{
    /// <summary>
    /// Tooltip texts of a spellbook entry: the usual spell tooltip of the current rank, extended by
    /// the learn state, what the next rank changes, and why learning or ranking up is refused.
    /// </summary>
    internal static class SpellbookTooltipText
    {
        private const string NotLearned = "Not learned";
        private const string Separator = " \u2022 ";
        private const string RefusedColor = "#FF5050";
        private const string AvailableColor = "#C7A633";

        /// <summary>Meta line: learn state or rank, then range, cost, cast time and cooldown.</summary>
        /// <param name="spell">Ability of the entry.</param>
        /// <param name="caster">Local player; may be <c>null</c>.</param>
        /// <param name="progression">Progression of the local player; may be <c>null</c>.</param>
        public static string Meta(SpellTemplate spell, ICombatUnit caster, PlayerProgression progression)
        {
            string meta = TooltipPanel.BuildSpellMeta(spell, caster);
            if (!HasData(progression))
            {
                return meta;
            }
            int rank = progression.GetSpellRank(spell.Entry);
            string state = rank > 0
                ? ProgressionHudText.RankLabel(rank, progression.GetMaxSpellRank(spell.Entry))
                : NotLearned;
            return state + Separator + meta;
        }

        /// <summary>Description with the numbers of the current rank, the changes of the next rank and the action line.</summary>
        /// <param name="spell">Ability of the entry.</param>
        /// <param name="caster">Local player; may be <c>null</c>.</param>
        /// <param name="progression">Progression of the local player; may be <c>null</c>.</param>
        public static string Description(SpellTemplate spell, ICombatUnit caster, PlayerProgression progression)
        {
            string description = TooltipPanel.GetSpellDescription(spell, caster);
            if (!HasData(progression))
            {
                return description;
            }
            bool isKnown = progression.IsSpellKnown(spell.Entry);
            if (isKnown && !SpellLearnRules.HasRanks(spell))
            {
                return description;
            }
            ProgressionResult result = isKnown
                ? progression.CheckRaiseSpellRank(spell.Entry)
                : progression.CheckLearnSpell(spell.Entry);

            if (isKnown && caster != null)
            {
                description = AppendLine(description, SpellRankPreview.NextRankLines(
                    spell, caster, progression.GetSpellRank(spell.Entry), progression.GetMaxSpellRank(spell.Entry)));
            }
            return AppendLine(description, ActionLine(isKnown, result, SpellLearnRules.PoolOf(spell)));
        }

        /// <summary>True once the known abilities and points of the player are available on this peer.</summary>
        private static bool HasData(PlayerProgression progression)
        {
            return progression != null && progression.HasOwnerData;
        }

        /// <summary>Refusal reason in red, or the cost of the available action in gold.</summary>
        private static string ActionLine(bool isKnown, ProgressionResult result, SpellPointPool pool)
        {
            if (result != ProgressionResult.Ok)
            {
                return $"<color={RefusedColor}>{ProgressionResultStrings.Get(result)}</color>";
            }
            string cost = SpellbookSections.CostLine(isKnown, pool, CharacterProgress.SkillPointCost);
            return $"<color={AvailableColor}>{cost}</color>";
        }

        /// <summary>Appends <paramref name="line"/> as its own paragraph; an empty line changes nothing.</summary>
        private static string AppendLine(string text, string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return text;
            }
            return string.IsNullOrEmpty(text) ? line : text + "\n\n" + line;
        }
    }
}
