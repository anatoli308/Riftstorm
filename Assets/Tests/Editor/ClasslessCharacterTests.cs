using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using Riftstorm.Game.Progression;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Classless characters: the shipped start values, Fortitude as the sixth spendable stat and a
    /// level table that grows by adding rows.
    /// </summary>
    public sealed class ClasslessCharacterTests
    {
        private const int LongTableLevels = 40;

        private ProgressionRules m_Rules;

        [OneTimeSetUp]
        public void LoadRules()
        {
            m_Rules = ProgressionRules.FromJson(ReadShipped(ProgressionLoader.RulesFileName), Assert.Fail);
        }

        // ---- character.json ----

        [Test]
        public void ShippedStart_HoldsTheOneStartingDefinition()
        {
            CharacterStart start = CharacterStart.FromJson(ReadShipped(ProgressionLoader.CharacterFileName), Assert.Fail);

            Assert.That(start, Is.Not.SameAs(CharacterStart.Default), "the file itself was parsed");
            Assert.That(start.HealthPerLevel, Is.EqualTo(55));
            Assert.That(start.ManaPerLevel, Is.EqualTo(50));
            for (int stat = 0; stat < PrimaryStats.Count; stat++)
            {
                Assert.That(start.GetStat((PrimaryStat)stat), Is.EqualTo(5), ((PrimaryStat)stat).ToString());
            }
            Assert.That(start.StartingStatPoints, Is.EqualTo(25));
            Assert.That(start.StartingSkillPoints, Is.EqualTo(3));
            Assert.That(start.StartingSpells, Is.Empty);
            Assert.That(ItemsOf(start), Is.EqualTo(new[] { "16x1", "14x1", "15x1", "13x1", "18x1", "17x1", "19x1", "23x1", "1x5", "7x5", "100001x1" }));
        }

        [Test]
        public void BuiltInStart_EqualsTheShippedFile()
        {
            CharacterStart shipped = CharacterStart.FromJson(ReadShipped(ProgressionLoader.CharacterFileName), Assert.Fail);
            CharacterStart builtIn = CharacterStart.Default;

            Assert.That(builtIn.HealthPerLevel, Is.EqualTo(shipped.HealthPerLevel));
            Assert.That(builtIn.ManaPerLevel, Is.EqualTo(shipped.ManaPerLevel));
            Assert.That(builtIn.StartingStatPoints, Is.EqualTo(shipped.StartingStatPoints));
            Assert.That(builtIn.StartingSkillPoints, Is.EqualTo(shipped.StartingSkillPoints));
            Assert.That(builtIn.StartingSpells, Is.EqualTo(shipped.StartingSpells));
            Assert.That(ItemsOf(builtIn), Is.EqualTo(ItemsOf(shipped)));
            for (int stat = 0; stat < PrimaryStats.Count; stat++)
            {
                Assert.That(builtIn.GetStat((PrimaryStat)stat), Is.EqualTo(shipped.GetStat((PrimaryStat)stat)));
            }
        }

        [TestCase("not json")]
        [TestCase("[1, 2]")]
        [TestCase("{ \"health_per_level\": 55 }")]
        [TestCase("{ \"health_per_level\": 55, \"mana_per_level\": 50, \"starting_stat_points\": 25, \"starting_skill_points\": 3, \"stats\": { \"strength\": 5 } }")]
        public void BrokenStart_FallsBackToTheBuiltInValuesWithOneWarning(string json)
        {
            List<string> warnings = new();

            Assert.That(CharacterStart.FromJson(json, warnings.Add), Is.SameAs(CharacterStart.Default));
            Assert.That(warnings.Count, Is.EqualTo(1));
        }

        [Test]
        public void MissingStartFile_UsesTheBuiltInValuesSilently()
        {
            Assert.That(CharacterStart.FromJson(null, Assert.Fail), Is.SameAs(CharacterStart.Default));
        }

        [Test]
        public void FreshCharacter_HasTheStartingPointsAndOnlyTheAlwaysKnownAbilities()
        {
            CharacterProgress progress = new(ProgressionTables.Empty, m_Rules);

            progress.Reset(CharacterStart.Default);

            Assert.That(progress.Level, Is.EqualTo(1));
            Assert.That(progress.StatPoints, Is.EqualTo(25));
            Assert.That(progress.SkillPoints, Is.EqualTo(3));
            Assert.That(progress.SpellRanks.Keys, Is.EquivalentTo(new[] { 81, 82, 245, 273 }));
        }

        // ---- six spendable stats ----

        [Test]
        public void SixStatsAreSpendable_FortitudeAmongThem()
        {
            Assert.That(PrimaryStats.Count, Is.EqualTo(6));
            Assert.That(PrimaryStats.TryParse("Fortitude", out PrimaryStat parsed), Is.True);
            Assert.That(parsed, Is.EqualTo(PrimaryStat.Fortitude));
            for (int stat = 0; stat < PrimaryStats.Count; stat++)
            {
                Assert.That(m_Rules.IsSpendable((PrimaryStat)stat), Is.True, "rules.json: " + (PrimaryStat)stat);
                Assert.That(ProgressionRules.Default.IsSpendable((PrimaryStat)stat), Is.True, "default: " + (PrimaryStat)stat);
            }
        }

        [Test]
        public void StatPointOnFortitude_RaisesItsBaseValueAndReachesTheOwner()
        {
            CharacterProgress server = new(ProgressionTables.Empty, m_Rules);
            server.Reset(CharacterStart.Default);

            Assert.That(server.SpendStatPoint(PrimaryStat.Fortitude), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(server.SpendStatPoint(PrimaryStat.Fortitude), Is.EqualTo(ProgressionResult.Ok));

            PlayerBaseValues values = ProgressionTables.Empty.BaseValues(CharacterStart.Default, 1, server);
            Assert.That(values.Fortitude, Is.EqualTo(7));
            Assert.That(values.Courage, Is.EqualTo(5));
            Assert.That(server.StatPoints, Is.EqualTo(23));

            CharacterProgress mirror = new(ProgressionTables.Empty, m_Rules);
            OwnerProgressState.From(server).CopyTo(mirror, server.Level);
            Assert.That(mirror.GetSpentPoints(PrimaryStat.Fortitude), Is.EqualTo(2));
            Assert.That(OwnerProgressState.From(server).Equals(OwnerProgressState.From(mirror)), Is.True);
        }

        // ---- a longer level table needs only rows ----

        [Test]
        public void FortyRows_GiveFortyLevelsWithPointsVitalsAndKillExperience()
        {
            List<string> warnings = new();
            ProgressionTables tables = ProgressionTables.FromJson(LevelTable(LongTableLevels), warnings.Add);
            CharacterProgress progress = new(tables, m_Rules);
            progress.Reset(CharacterStart.Default);

            Assert.That(warnings, Is.Empty);
            Assert.That(tables.MaxLevel, Is.EqualTo(LongTableLevels));
            Assert.That(progress.AddExperience(int.MaxValue), Is.EqualTo(LongTableLevels - 1));
            Assert.That(progress.Level, Is.EqualTo(LongTableLevels));
            Assert.That(progress.IsMaxLevel, Is.True);
            Assert.That(progress.StatPoints, Is.EqualTo(25 + (LongTableLevels - 1) * m_Rules.StatPointsPerLevel));
            Assert.That(tables.MaxHealth(CharacterStart.Default, LongTableLevels), Is.EqualTo(55 * LongTableLevels * 2));
            Assert.That(tables.GetLevel(LongTableLevels).Title, Is.EqualTo("Title 40"));

            int lastRow = ExperienceRules.KillExperience(tables, m_Rules, LongTableLevels, false, false, LongTableLevels, 1);
            int aboveTable = ExperienceRules.KillExperience(tables, m_Rules, LongTableLevels + 20, false, false, LongTableLevels + 20, 1);
            Assert.That(lastRow, Is.EqualTo(10 * LongTableLevels));
            Assert.That(aboveTable, Is.EqualTo(lastRow), "an NPC above the table counts as the last row");
        }

        [Test]
        public void MoreRowsThanTheReplicatedLevelHolds_AreCutWithAWarning()
        {
            List<string> warnings = new();

            ProgressionTables tables = ProgressionTables.FromJson(LevelTable(ProgressionTables.MaxSupportedLevel + 45), warnings.Add);

            Assert.That(tables.MaxLevel, Is.EqualTo(ProgressionTables.MaxSupportedLevel));
            Assert.That(ProgressionTables.MaxSupportedLevel, Is.EqualTo(byte.MaxValue));
            Assert.That(warnings.Count, Is.EqualTo(1));
            Assert.That(warnings[0], Does.Contain("300"));
        }

        // ---- helpers ----

        /// <summary>Level table with <paramref name="rows"/> rows: exp 100 x level, kill_exp 10 x level, vitals factor 2.</summary>
        private static string LevelTable(int rows)
        {
            StringBuilder json = new("{ \"levels\": [");
            for (int level = 1; level <= rows; level++)
            {
                json.Append(level == 1 ? string.Empty : ",")
                    .Append("{\"level\": ").Append(level)
                    .Append(", \"exp\": ").Append(100 * level)
                    .Append(", \"kill_exp\": ").Append(10 * level)
                    .Append(", \"title\": \"Title ").Append(level)
                    .Append("\", \"vitals_factor\": 2}");
            }
            return json.Append("] }").ToString();
        }

        private static string[] ItemsOf(CharacterStart start)
        {
            string[] items = new string[start.StartingItems.Count];
            for (int index = 0; index < items.Length; index++)
            {
                items[index] = start.StartingItems[index].Item + "x" + start.StartingItems[index].Count;
            }
            return items;
        }

        private static string ReadShipped(string fileName)
        {
            return File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ProgressionLoader.SubFolder, fileName));
        }
    }
}
