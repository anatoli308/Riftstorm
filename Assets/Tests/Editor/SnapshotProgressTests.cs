using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Riftstorm.Core.Characters;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>Progress of a saved character: <see cref="SnapshotProgress"/> both ways and its repairs.</summary>
    public sealed class SnapshotProgressTests
    {
        private const int RankedSpell = 500;
        private const int PlainSpell = 600;
        private const int Talent = 700;
        private const int RemovedSpell = 999;
        private const int HighestRank = 5;

        private static readonly int[] s_AlwaysKnown = { 81, 82 };

        private ProgressionTables m_Tables;
        private ProgressionRules m_Rules;

        [OneTimeSetUp]
        public void LoadShippedTables()
        {
            string levels = File.ReadAllText(
                Path.Combine(Application.streamingAssetsPath, ProgressionLoader.SubFolder, ProgressionLoader.LevelsFileName));
            m_Tables = ProgressionTables.FromJson(levels, Assert.Fail);
            m_Rules = ProgressionRules.Default;
        }

        [Test]
        public void CaptureJsonRestore_GivesTheSameProgress()
        {
            CharacterProgress played = PlayedCharacter();
            CharacterSnapshot snapshot = new();
            SnapshotProgress.Capture(played, snapshot);
            Assert.That(CharacterSnapshotCodec.TryFromJson(CharacterSnapshotCodec.ToJson(snapshot), out CharacterSnapshot read, out string error), Is.True, error);
            List<string> warnings = new();

            CharacterProgress restored = new(m_Tables, m_Rules);
            SnapshotProgress.Restore(read, restored, s_AlwaysKnown, HighestRankOf, warnings);

            Assert.That(warnings, Is.Empty);
            Assert.That(restored.Level, Is.EqualTo(played.Level));
            Assert.That(restored.Level, Is.GreaterThan(3), "the test character levelled");
            Assert.That(restored.Experience, Is.EqualTo(played.Experience));
            Assert.That(restored.Experience, Is.GreaterThan(0));
            Assert.That(restored.StatPoints, Is.EqualTo(played.StatPoints));
            Assert.That(restored.SkillPoints, Is.EqualTo(played.SkillPoints));
            Assert.That(restored.TalentPoints, Is.EqualTo(played.TalentPoints));
            for (int stat = 0; stat < PrimaryStats.Count; stat++)
            {
                Assert.That(restored.GetSpentPoints((PrimaryStat)stat), Is.EqualTo(played.GetSpentPoints((PrimaryStat)stat)), ((PrimaryStat)stat).ToString());
            }
            Assert.That(restored.GetSpentPoints(PrimaryStat.Strength), Is.EqualTo(3));
            Assert.That(restored.GetSpentPoints(PrimaryStat.Fortitude), Is.EqualTo(1));
            Assert.That(restored.SpellRanks, Is.EquivalentTo(played.SpellRanks));
            Assert.That(restored.GetSpellRank(RankedSpell), Is.EqualTo(3));
            Assert.That(restored.GetSpellRank(Talent), Is.EqualTo(1));
        }

        [Test]
        public void Capture_WritesOnlySpentStatsAndSortsTheSpells()
        {
            CharacterSnapshot snapshot = new();
            snapshot.SpentStats["courage"] = 4;
            snapshot.Spells.Add(new SnapshotSpell { Entry = 1 });

            SnapshotProgress.Capture(PlayedCharacter(), snapshot);

            Assert.That(snapshot.SpentStats.Keys, Is.EquivalentTo(new[] { "strength", "fortitude" }));
            Assert.That(snapshot.Spells.ConvertAll(spell => spell.Entry), Is.EqualTo(new[] { 81, 82, RankedSpell, PlainSpell, Talent }));
        }

        [Test]
        public void Restore_ReplacesWhatTheProgressHeldBefore()
        {
            CharacterProgress progress = PlayedCharacter();
            CharacterSnapshot snapshot = new() { Level = 2, Experience = 7, StatPoints = 1 };
            snapshot.SpentStats["agility"] = 2;

            SnapshotProgress.Restore(snapshot, progress, null, HighestRankOf, null);

            Assert.That(new[] { progress.Level, progress.Experience, progress.StatPoints, progress.SkillPoints, progress.TalentPoints },
                Is.EqualTo(new[] { 2, 7, 1, 0, 0 }));
            Assert.That(progress.GetSpentPoints(PrimaryStat.Strength), Is.EqualTo(0));
            Assert.That(progress.GetSpentPoints(PrimaryStat.Agility), Is.EqualTo(2));
            Assert.That(progress.KnownSpellCount, Is.EqualTo(0));
        }

        [Test]
        public void SpellThatNoLongerExists_IsDroppedAndReported_TheOthersStay()
        {
            CharacterSnapshot snapshot = new();
            snapshot.Spells.Add(new SnapshotSpell { Entry = RankedSpell, Rank = 2 });
            snapshot.Spells.Add(new SnapshotSpell { Entry = RemovedSpell, Rank = 4 });
            snapshot.Spells.Add(new SnapshotSpell { Entry = 0, Rank = 1 });
            List<string> warnings = new();

            CharacterProgress progress = new(m_Tables, m_Rules);
            SnapshotProgress.Restore(snapshot, progress, null, HighestRankOf, warnings);

            Assert.That(progress.SpellRanks.Keys, Is.EquivalentTo(new[] { RankedSpell }));
            Assert.That(progress.GetSpellRank(RankedSpell), Is.EqualTo(2));
            Assert.That(warnings.Count, Is.EqualTo(2));
            Assert.That(warnings[0], Does.Contain(RemovedSpell.ToString()));
        }

        [Test]
        public void RankAboveTheHighestRank_IsLoweredAndReported_RankBelowOneBecomesOne()
        {
            CharacterSnapshot snapshot = new();
            snapshot.Spells.Add(new SnapshotSpell { Entry = RankedSpell, Rank = HighestRank + 3 });
            snapshot.Spells.Add(new SnapshotSpell { Entry = PlainSpell, Rank = 0 });
            List<string> warnings = new();

            CharacterProgress progress = new(m_Tables, m_Rules);
            SnapshotProgress.Restore(snapshot, progress, null, HighestRankOf, warnings);

            Assert.That(progress.GetSpellRank(RankedSpell), Is.EqualTo(HighestRank));
            Assert.That(progress.GetSpellRank(PlainSpell), Is.EqualTo(1));
            Assert.That(warnings.Count, Is.EqualTo(1), "only the lowered rank is a loss");
        }

        [Test]
        public void AlwaysKnownSpells_AreAddedWithoutLoweringASavedRank()
        {
            CharacterSnapshot snapshot = new();
            snapshot.Spells.Add(new SnapshotSpell { Entry = RankedSpell, Rank = 4 });

            CharacterProgress progress = new(m_Tables, m_Rules);
            SnapshotProgress.Restore(snapshot, progress, new[] { 81, RankedSpell }, HighestRankOf, null);

            Assert.That(progress.GetSpellRank(81), Is.EqualTo(1));
            Assert.That(progress.GetSpellRank(RankedSpell), Is.EqualTo(4));
        }

        [Test]
        public void PointsSpentOnAStatThatNoLongerExists_AreRefunded()
        {
            CharacterSnapshot snapshot = new() { StatPoints = 2 };
            snapshot.SpentStats["Strength"] = 4;
            snapshot.SpentStats["luck"] = 6;
            snapshot.SpentStats["agility"] = -3;
            List<string> warnings = new();

            CharacterProgress progress = new(m_Tables, m_Rules);
            SnapshotProgress.Restore(snapshot, progress, null, HighestRankOf, warnings);

            Assert.That(progress.GetSpentPoints(PrimaryStat.Strength), Is.EqualTo(4), "keys ignore letter case");
            Assert.That(progress.GetSpentPoints(PrimaryStat.Agility), Is.EqualTo(0));
            Assert.That(progress.StatPoints, Is.EqualTo(8));
            Assert.That(warnings.Count, Is.EqualTo(1));
            Assert.That(warnings[0], Does.Contain("luck"));
        }

        [Test]
        public void LevelOutsideTheTable_IsClampedAndReported()
        {
            CharacterSnapshot snapshot = new() { Level = m_Tables.MaxLevel + 50, Experience = 12 };
            List<string> warnings = new();

            CharacterProgress progress = new(m_Tables, m_Rules);
            SnapshotProgress.Restore(snapshot, progress, null, HighestRankOf, warnings);

            Assert.That(progress.Level, Is.EqualTo(m_Tables.MaxLevel));
            Assert.That(progress.Experience, Is.EqualTo(0), "no experience at the highest level");
            Assert.That(warnings.Count, Is.EqualTo(1));
        }

        [Test]
        public void SavedExperienceThatNowSufficesForALevel_GrantsIt()
        {
            CharacterSnapshot snapshot = new() { Level = 1, Experience = m_Tables.GetLevel(1).ExperienceToNext + 5, StatPoints = 1 };

            CharacterProgress progress = new(m_Tables, m_Rules);
            SnapshotProgress.Restore(snapshot, progress, null, HighestRankOf, null);

            Assert.That(progress.Level, Is.EqualTo(2));
            Assert.That(progress.Experience, Is.EqualTo(5));
            Assert.That(progress.StatPoints, Is.EqualTo(1 + m_Rules.StatPointsPerLevel));
        }

        [Test]
        public void NegativeValues_BecomeZero()
        {
            CharacterSnapshot snapshot = new() { Level = -4, Experience = -9, StatPoints = -1, SkillPoints = -2, TalentPoints = -3 };

            CharacterProgress progress = new(m_Tables, m_Rules);
            SnapshotProgress.Restore(snapshot, progress, null, HighestRankOf, null);

            Assert.That(new[] { progress.Level, progress.Experience, progress.StatPoints, progress.SkillPoints, progress.TalentPoints },
                Is.EqualTo(new[] { 1, 0, 0, 0, 0 }));
        }

        /// <summary>A character that levelled, spent stat points and learned abilities and a talent.</summary>
        private CharacterProgress PlayedCharacter()
        {
            CharacterProgress progress = new(m_Tables, m_Rules);
            progress.GrantPoints(25, 3, 2);
            progress.GrantSpell(81);
            progress.GrantSpell(82);
            progress.SetLevel(6);
            progress.AddExperience(37);
            Assert.That(progress.SpendStatPoint(PrimaryStat.Strength), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.SpendStatPoint(PrimaryStat.Strength), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.SpendStatPoint(PrimaryStat.Strength), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.SpendStatPoint(PrimaryStat.Fortitude), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.LearnSpell(RankedSpell, isLearnable: true), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.RaiseSpellRank(RankedSpell, hasRanks: true, maxRank: HighestRank), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.RaiseSpellRank(RankedSpell, hasRanks: true, maxRank: HighestRank), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.LearnSpell(PlainSpell, isLearnable: true), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.LearnSpell(Talent, isLearnable: true, SpellPointPool.Talent), Is.EqualTo(ProgressionResult.Ok));
            return progress;
        }

        private static int HighestRankOf(int spellEntry) => spellEntry switch
        {
            81 or 82 or PlainSpell or Talent => 1,
            RankedSpell => HighestRank,
            _ => 0,
        };
    }
}
