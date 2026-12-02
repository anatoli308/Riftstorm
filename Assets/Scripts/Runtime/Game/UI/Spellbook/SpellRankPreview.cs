using System;
using System.Globalization;
using Riftstorm.Game.Spells;

namespace Riftstorm.Game.UI.Spellbook
{
    /// <summary>What the next rank of an ability changes, for the spellbook tooltip.</summary>
    public static class SpellRankPreview
    {
        private const float MillisecondsPerSecond = 1000f;

        /// <summary>
        /// Line such as <c>Next rank: 205 (now 200)</c>: the first effect value that changes with the
        /// rank, otherwise the duration (<c>Next rank: 1.2 sec (now 1 sec)</c>). Effect values are the
        /// plain results of the scale formula, before attributes and variance. Empty when the next
        /// rank changes neither.
        /// </summary>
        /// <param name="spell">Ability; may be <c>null</c>.</param>
        /// <param name="context">Formula context of the caster, with the current rank.</param>
        public static string NextRankLine(SpellTemplate spell, in SpellFormulaContext context)
        {
            if (spell == null)
            {
                return string.Empty;
            }
            SpellFormulaContext next = new(
                context.Clvl, context.Splvl + 1, context.Value, context.Str, context.Int, context.Wil, context.Cur);

            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                if (!effect.IsActive)
                {
                    continue;
                }
                int current = SpellEffectValueRules.Evaluate(effect, context);
                int raised = SpellEffectValueRules.Evaluate(effect, next);
                if (current != raised)
                {
                    return $"Next rank: {Math.Abs(raised)} (now {Math.Abs(current)})";
                }
            }

            if (string.IsNullOrEmpty(spell.DurationFormula))
            {
                return string.Empty;
            }
            int baseDuration = Math.Max(0, spell.Duration);
            int currentDuration = SpellFormulaEvaluator.Evaluate(spell.DurationFormula, context.WithValue(baseDuration));
            int raisedDuration = SpellFormulaEvaluator.Evaluate(spell.DurationFormula, next.WithValue(baseDuration));
            return currentDuration != raisedDuration
                ? $"Next rank: {Seconds(raisedDuration)} (now {Seconds(currentDuration)})"
                : string.Empty;
        }

        /// <summary>Milliseconds as seconds with at most one decimal, e.g. <c>1.2 sec</c>.</summary>
        private static string Seconds(int milliseconds)
        {
            return (milliseconds / MillisecondsPerSecond).ToString("0.#", CultureInfo.InvariantCulture) + " sec";
        }
    }
}
