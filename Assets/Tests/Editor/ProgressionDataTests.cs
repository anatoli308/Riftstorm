using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Progression data: the shipped files, health and mana a character has per level and the
    /// regeneration amounts per tick.
    /// </summary>
    public sealed class ProgressionDataTests
    {
        private ProgressionTables m_Tables;
        private ProgressionRules m_Rules;
        private CharacterStart m_Start;

        [OneTimeSetUp]
        public void LoadShippedTables()
        {
            m_Tables = ProgressionTables.FromJson(ReadShipped(ProgressionLoader.LevelsFileName), Assert.Fail);
            m_Rules = ProgressionRules.Default;
            m_Start = CharacterStart.FromJson(ReadShipped(ProgressionLoader.CharacterFileName), Assert.Fail);
        }

        // ---- shipped files ----

        [Test]
        public void ShippedLevels_HoldTheTwentyFiveOriginalRows()
        {
            Assert.That(m_Tables.MaxLevel, Is.EqualTo(25));
            Assert.That(m_Tables.GetLevel(1).ExperienceToNext, Is.EqualTo(100));
            Assert.That(m_Tables.GetLevel(1).KillExperience, Is.EqualTo(20));
            Assert.That(m_Tables.GetLevel(1).Title, Is.Empty);
            Assert.That(m_Tables.GetLevel(2).Title, Is.EqualTo("Private"));
            Assert.That(m_Tables.GetLevel(20).VitalsFactor, Is.EqualTo(1f));
            Assert.That(m_Tables.GetLevel(21).VitalsFactor, Is.EqualTo(1.5f));
            Assert.That(m_Tables.GetLevel(25).KillExperience, Is.EqualTo(2389));
            Assert.That(m_Tables.GetLevel(25).Title, Is.EqualTo("Champion"));
        }

        [Test]
        public void ShippedRules_HoldEveryKeyWithTheDefaultFromCode()
        {
            List<string> warnings = new();

            ProgressionRules shipped = ProgressionRules.FromJson(ReadShipped(ProgressionLoader.RulesFileName), warnings.Add);

            Assert.That(warnings, Is.Empty);
            Assert.That(shipped.StatPointsPerLevel, Is.EqualTo(5));
            Assert.That(shipped.SkillPointsPerLevel, Is.EqualTo(1));
            Assert.That(shipped.MaxSpellRank, Is.EqualTo(10));
            Assert.That(shipped.AlwaysKnownSpells, Is.EqualTo(new[] { 81, 82, 245, 273 }));
            for (int stat = 0; stat < PrimaryStats.Count; stat++)
            {
                Assert.That(shipped.IsSpendable((PrimaryStat)stat), Is.True, ((PrimaryStat)stat).ToString());
            }
            Assert.That(shipped.GreyLevelDifference, Is.EqualTo(10));
            Assert.That(shipped.EliteMultiplier, Is.EqualTo(2f));
            Assert.That(shipped.BossMultiplier, Is.EqualTo(5f));
            Assert.That(shipped.ShareRangeCells, Is.EqualTo(40f));
            Assert.That(shipped.RegenerationTickSeconds, Is.EqualTo(5f));
            Assert.That(shipped.NpcInCombatManaPercent, Is.EqualTo(5f));
        }

        [Test]
        public void MissingOrBrokenLevels_LeaveOneLevel()
        {
            List<string> warnings = new();

            Assert.That(ProgressionTables.FromJson(null, warnings.Add).MaxLevel, Is.EqualTo(1));
            Assert.That(warnings, Is.Empty);
            Assert.That(ProgressionTables.FromJson("{ \"levels\": [ { \"level\": 2 } ] }", warnings.Add).MaxLevel, Is.EqualTo(1));
            Assert.That(warnings.Count, Is.EqualTo(1));
        }

        [Test]
        public void InvalidRuleValues_KeepTheDefaultAndAreReported()
        {
            List<string> warnings = new();

            ProgressionRules rules = ProgressionRules.FromJson(
                "{ \"stat_points_per_level\": -1, \"always_known_spells\": [81, \"x\"], \"spendable_stats\": [\"luck\"] }", warnings.Add);

            Assert.That(rules.StatPointsPerLevel, Is.EqualTo(5));
            Assert.That(rules.AlwaysKnownSpells, Is.EqualTo(new[] { 81, 82, 245, 273 }));
            Assert.That(rules.IsSpendable(PrimaryStat.Strength), Is.False);
            Assert.That(warnings, Has.Some.Contains("stat_points_per_level"));
            Assert.That(warnings, Has.Some.Contains("always_known_spells"));
            Assert.That(warnings, Has.Some.Contains("luck"));
        }

        // ---- vitals per level ----

        [Test]
        public void Vitals_GrowLinearlyUpToLevelTwenty()
        {
            Assert.That(m_Tables.MaxHealth(m_Start, 1), Is.EqualTo(55));
            Assert.That(m_Tables.MaxMana(m_Start, 1), Is.EqualTo(50));
            Assert.That(m_Tables.MaxHealth(m_Start, 20), Is.EqualTo(1100));
            Assert.That(m_Tables.MaxMana(m_Start, 20), Is.EqualTo(1000));
        }

        [Test]
        public void Vitals_FromLevelTwentyOne_AreOneAndAHalfTimesAsHigh()
        {
            Assert.That(m_Tables.MaxHealth(m_Start, 21), Is.EqualTo(1733));   // 1732.5 rounded
            Assert.That(m_Tables.MaxMana(m_Start, 21), Is.EqualTo(1575));
            Assert.That(m_Tables.MaxHealth(m_Start, 25), Is.EqualTo(2063));   // 2062.5 rounded
        }

        // ---- regeneration ----

        [Test]
        public void InCombat_APlayerRegeneratesATenthOfTheStats()
        {
            Assert.That(RegenerationRules.PlayerHealthPerTick(m_Rules, inCombat: true, maxHealth: 200, regeneration: 30), Is.EqualTo(3));
            Assert.That(RegenerationRules.PlayerManaPerTick(m_Rules, inCombat: true, maxMana: 100, meditate: 20), Is.EqualTo(2));
            Assert.That(RegenerationRules.PlayerHealthPerTick(m_Rules, inCombat: true, maxHealth: 200, regeneration: 0), Is.EqualTo(0));
        }

        [Test]
        public void OutOfCombat_APlayerRegeneratesFivePercentPlusHalfTheStats()
        {
            Assert.That(RegenerationRules.PlayerHealthPerTick(m_Rules, inCombat: false, maxHealth: 200, regeneration: 30), Is.EqualTo(25));
            Assert.That(RegenerationRules.PlayerManaPerTick(m_Rules, inCombat: false, maxMana: 100, meditate: 20), Is.EqualTo(15));
            Assert.That(RegenerationRules.PlayerHealthPerTick(m_Rules, inCombat: false, maxHealth: 75, regeneration: 0), Is.EqualTo(4));
        }

        [Test]
        public void AnNpcRegeneratesManaOnlyInCombat()
        {
            Assert.That(RegenerationRules.NpcManaPerTick(m_Rules, inCombat: true, maxMana: 300), Is.EqualTo(15));
            Assert.That(RegenerationRules.NpcManaPerTick(m_Rules, inCombat: false, maxMana: 300), Is.EqualTo(0));
        }

        private static string ReadShipped(string fileName)
        {
            return File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ProgressionLoader.SubFolder, fileName));
        }
    }
}
