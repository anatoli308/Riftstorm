using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Data check over the shipped spell files: every formula of a learnable ability with ranks keeps
    /// working on every rank the ability can reach, e.g. <c>105-(splvl*5)</c> must not reach zero
    /// when a maximum rank is raised.
    /// </summary>
    public sealed class SpellRankDataTests
    {
        // Stats of a developed character; no shipped formula is 0 with them at rank 1 by accident.
        private const int StatValue = 60;

        private ProgressionTables m_Tables;
        private ProgressionRules m_Rules;

        [OneTimeSetUp]
        public void LoadShippedData()
        {
            SpellCatalogLoader.ResetCacheForTesting();
            m_Tables = ProgressionTables.FromJson(ReadShipped(ProgressionLoader.LevelsFileName), Assert.Fail);
            m_Rules = ProgressionRules.FromJson(ReadShipped(ProgressionLoader.RulesFileName), Assert.Fail);
        }

        [Test]
        public void EveryFormulaOfARankedAbility_StaysNonZeroAndKeepsItsSignUpToTheHighestRank()
        {
            List<string> problems = new();
            int checkedSpells = 0;

            foreach (SpellTemplate spell in SpellCatalogLoader.AllTemplates.Values)
            {
                if (!SpellLearnRules.IsLearnable(spell) || !SpellLearnRules.HasRanks(spell))
                {
                    continue;
                }
                checkedSpells++;
                int highestRank = m_Rules.HighestRank(SpellLearnRules.MaxRankOf(spell));
                for (int rank = SpellRankRules.DefaultRank + 1; rank <= highestRank; rank++)
                {
                    CollectProblems(spell, rank, problems);
                }
            }

            Assert.That(checkedSpells, Is.GreaterThan(0));
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void EveryOwnMaxRank_LiesWithinTheSupportedRanks()
        {
            foreach (SpellTemplate spell in SpellCatalogLoader.AllTemplates.Values)
            {
                Assert.That(spell.MaxRank, Is.InRange(0, ProgressionRules.HighestSupportedSpellRank), "spell " + spell.Entry);
            }
        }

        /// <summary>Compares every formula of <paramref name="spell"/> at <paramref name="rank"/> with rank 1.</summary>
        private void CollectProblems(SpellTemplate spell, int rank, List<string> problems)
        {
            SpellFormulaContext first = Context(SpellRankRules.DefaultRank);
            SpellFormulaContext ranked = Context(rank);

            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                if (!effect.IsActive || string.IsNullOrEmpty(effect.ScaleFormula))
                {
                    continue;
                }
                // Raw formula result: the value rules lift a periodic aura that fell to 0 back to 1.
                int baseValue = SpellEffectValueRules.BaseValue(effect);
                Compare(spell, rank, $"effect{slot}_scale_formula '{effect.ScaleFormula}'",
                    SpellFormulaEvaluator.Evaluate(effect.ScaleFormula, first.WithValue(baseValue)),
                    SpellFormulaEvaluator.Evaluate(effect.ScaleFormula, ranked.WithValue(baseValue)), problems);
            }

            int baseDuration = Math.Max(0, spell.Duration);
            if (!string.IsNullOrEmpty(spell.DurationFormula))
            {
                Compare(spell, rank, $"duration_formula '{spell.DurationFormula}'",
                    SpellFormulaEvaluator.Evaluate(spell.DurationFormula, first.WithValue(baseDuration)),
                    SpellFormulaEvaluator.Evaluate(spell.DurationFormula, ranked.WithValue(baseDuration)), problems);
            }
            if (!string.IsNullOrEmpty(spell.ManaFormula))
            {
                Compare(spell, rank, $"mana_formula '{spell.ManaFormula}'",
                    SpellFormulaEvaluator.Evaluate(spell.ManaFormula, first),
                    SpellFormulaEvaluator.Evaluate(spell.ManaFormula, ranked), problems);
            }
        }

        private static void Compare(SpellTemplate spell, int rank, string formula, int atFirstRank, int atRank, List<string> problems)
        {
            if (atFirstRank == 0)
            {
                return;
            }
            if (atRank == 0)
            {
                problems.Add($"spell {spell.Entry} {spell.Name}: {formula} is {atFirstRank} at rank 1 and 0 at rank {rank}");
            }
            else if (Math.Sign(atRank) != Math.Sign(atFirstRank))
            {
                problems.Add($"spell {spell.Entry} {spell.Name}: {formula} is {atFirstRank} at rank 1 and {atRank} at rank {rank}");
            }
        }

        /// <summary>Formula context of a character at the highest level with <see cref="StatValue"/> in every stat.</summary>
        private SpellFormulaContext Context(int rank)
        {
            return new SpellFormulaContext(
                clvl: m_Tables.MaxLevel, splvl: rank, value: 0,
                str: StatValue, intStat: StatValue, wil: StatValue, cur: StatValue,
                agi: StatValue, frt: StatValue, ap: StatValue, rp: StatValue, sp: StatValue, healP: StatValue);
        }

        private static string ReadShipped(string fileName)
        {
            return File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ProgressionLoader.SubFolder, fileName));
        }
    }
}
