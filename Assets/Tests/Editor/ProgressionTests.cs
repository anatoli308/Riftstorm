using System.IO;
using NUnit.Framework;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Tests
{
    /// <summary>
    /// Character progression: experience for kills, the level-up loop and spending points.
    /// </summary>
    public sealed class ProgressionTests
    {
        private const int LearnableSpell = 500;

        // Fester Testcharakter: unabhaengig von den Startwerten der ausgelieferten character.json.
        private static readonly CharacterStart s_Start = new(
            healthPerLevel: 75, manaPerLevel: 30, stats: new[] { 15, 10, 5, 5, 15, 8 },
            startingStatPoints: 0, startingSkillPoints: 0,
            startingSpells: new[] { 13, 10, 9 }, startingItems: System.Array.Empty<StartingItem>());

        private ProgressionTables m_Tables;
        private ProgressionRules m_Rules;

        [OneTimeSetUp]
        public void LoadShippedTables()
        {
            m_Tables = ProgressionTables.FromJson(ReadShipped(ProgressionLoader.LevelsFileName), Assert.Fail);
            m_Rules = ProgressionRules.Default;
        }

        // ---- experience for a kill ----

        [Test]
        public void KillExperience_AtEqualLevel_IsTheTableValueOfTheNpcLevel()
        {
            Assert.That(KillExperience(npcLevel: 5, playerLevel: 5), Is.EqualTo(39));
        }

        [Test]
        public void KillExperience_OfAnNpcAboveTheTable_UsesTheLastRow()
        {
            Assert.That(KillExperience(npcLevel: 40, playerLevel: 40), Is.EqualTo(2389));
        }

        [Test]
        public void KillExperience_OfAnEliteIsDoubled_OfABossTimesFive()
        {
            Assert.That(KillExperience(5, 5, isElite: true), Is.EqualTo(78));
            Assert.That(KillExperience(5, 5, isBoss: true), Is.EqualTo(195));
            Assert.That(KillExperience(5, 5, isElite: true, isBoss: true), Is.EqualTo(195));
        }

        [Test]
        public void KillExperience_TenLevelsBelowThePlayer_IsNothing()
        {
            Assert.That(KillExperience(npcLevel: 5, playerLevel: 15), Is.EqualTo(0));
            Assert.That(KillExperience(npcLevel: 1, playerLevel: 25, isBoss: true), Is.EqualTo(0));
        }

        [Test]
        public void KillExperience_BelowThePlayer_LosesTenPercentPerLevel()
        {
            Assert.That(KillExperience(npcLevel: 3, playerLevel: 5), Is.EqualTo(19));   // 24 x 0.8
            Assert.That(KillExperience(npcLevel: 6, playerLevel: 15), Is.EqualTo(4));   // 44 x 0.1
        }

        [Test]
        public void KillExperience_BelowThePlayer_NeverDropsUnderTheMinimumMultiplier()
        {
            ProgressionRules steep = ProgressionRules.FromJson("{ \"experience\": { \"penalty_per_level_below\": 0.5 } }", null);

            Assert.That(ExperienceRules.LevelMultiplier(steep, npcLevel: 6, playerLevel: 15), Is.EqualTo(0.1).Within(1e-6));
        }

        [Test]
        public void KillExperience_AboveThePlayer_GainsTenPercentPerLevelUpToOneAndAHalf()
        {
            Assert.That(KillExperience(npcLevel: 7, playerLevel: 5), Is.EqualTo(74));    // 62 x 1.2
            Assert.That(KillExperience(npcLevel: 15, playerLevel: 5), Is.EqualTo(579));  // 386 x 1.5
        }

        [Test]
        public void KillExperience_IsSplitBetweenTheRecipientsAndRounded()
        {
            Assert.That(KillExperience(5, 5, recipients: 3), Is.EqualTo(13));
            Assert.That(KillExperience(5, 5, recipients: 2), Is.EqualTo(20));
        }

        [Test]
        public void KillExperience_ThatRoundsToZero_IsStillOne()
        {
            Assert.That(KillExperience(npcLevel: 1, playerLevel: 10, recipients: 5), Is.EqualTo(1));
        }

        // ---- level-up loop ----

        [Test]
        public void Experience_BelowTheCostOfTheLevel_KeepsTheLevel()
        {
            CharacterProgress progress = NewCharacter();

            Assert.That(progress.AddExperience(99), Is.EqualTo(0));
            Assert.That(progress.Level, Is.EqualTo(1));
            Assert.That(progress.Experience, Is.EqualTo(99));
            Assert.That(progress.ExperienceToNextLevel, Is.EqualTo(100));
        }

        [Test]
        public void LevelUp_CarriesTheRestOverAndGrantsPoints()
        {
            CharacterProgress progress = NewCharacter();

            Assert.That(progress.AddExperience(130), Is.EqualTo(1));
            Assert.That(progress.Level, Is.EqualTo(2));
            Assert.That(progress.Experience, Is.EqualTo(30));
            Assert.That(progress.StatPoints, Is.EqualTo(5));
            Assert.That(progress.SkillPoints, Is.EqualTo(1));
        }

        [Test]
        public void EnoughExperience_GainsSeveralLevelsAtOnce()
        {
            CharacterProgress progress = NewCharacter();

            Assert.That(progress.AddExperience(100 + 100 + 123 + 10), Is.EqualTo(3));
            Assert.That(progress.Level, Is.EqualTo(4));
            Assert.That(progress.Experience, Is.EqualTo(10));
            Assert.That(progress.StatPoints, Is.EqualTo(15));
            Assert.That(progress.SkillPoints, Is.EqualTo(3));
        }

        [Test]
        public void AtTheHighestLevel_ExperienceStaysAtZero()
        {
            CharacterProgress progress = NewCharacter();
            progress.SetLevel(24);

            Assert.That(progress.AddExperience(97380 + 5), Is.EqualTo(1));
            Assert.That(progress.Level, Is.EqualTo(25));
            Assert.That(progress.Experience, Is.EqualTo(0));
            Assert.That(progress.ExperienceToNextLevel, Is.EqualTo(0));
            Assert.That(progress.AddExperience(1000), Is.EqualTo(0));
            Assert.That(progress.Experience, Is.EqualTo(0));
        }

        [Test]
        public void HugeExperience_StopsAtTheHighestLevel()
        {
            CharacterProgress progress = NewCharacter();

            Assert.That(progress.AddExperience(int.MaxValue), Is.EqualTo(24));
            Assert.That(progress.Level, Is.EqualTo(25));
            Assert.That(progress.StatPoints, Is.EqualTo(24 * 5));
        }

        // ---- points ----

        [Test]
        public void NewCharacter_KnowsTheAlwaysKnownAndTheStartingAbilitiesAtRankOne()
        {
            CharacterProgress progress = NewCharacter();

            Assert.That(progress.SpellRanks.Keys, Is.EquivalentTo(new[] { 81, 82, 245, 273, 13, 10, 9 }));
            Assert.That(progress.GetSpellRank(13), Is.EqualTo(1));
            Assert.That(progress.GetSpellRank(LearnableSpell), Is.EqualTo(0));
            Assert.That(progress.SkillPoints, Is.EqualTo(0));
        }

        [Test]
        public void StatPoint_WithoutPoints_IsRefused()
        {
            Assert.That(NewCharacter().SpendStatPoint(PrimaryStat.Strength), Is.EqualTo(ProgressionResult.NoStatPoints));
        }

        [Test]
        public void StatPoint_OnAStatThatIsNotSpendable_IsRefused()
        {
            ProgressionRules strengthOnly = ProgressionRules.FromJson("{ \"spendable_stats\": [\"strength\"] }", null);
            CharacterProgress progress = new(m_Tables, strengthOnly);
            progress.GrantPoints(2, 0);

            Assert.That(progress.SpendStatPoint(PrimaryStat.Agility), Is.EqualTo(ProgressionResult.StatNotSpendable));
            Assert.That(progress.SpendStatPoint((PrimaryStat)9), Is.EqualTo(ProgressionResult.StatNotSpendable));
            Assert.That(progress.StatPoints, Is.EqualTo(2));
        }

        [Test]
        public void StatPoint_RaisesTheBaseStatByOne()
        {
            CharacterProgress progress = NewCharacter();
            progress.GrantPoints(2, 0);

            Assert.That(progress.SpendStatPoint(PrimaryStat.Intelligence), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.SpendStatPoint(PrimaryStat.Intelligence), Is.EqualTo(ProgressionResult.Ok));

            PlayerBaseValues values = m_Tables.BaseValues(s_Start, 1, progress);
            Assert.That(values.Intelligence, Is.EqualTo(7));
            Assert.That(values.Strength, Is.EqualTo(15));
            Assert.That(progress.StatPoints, Is.EqualTo(0));
        }

        [Test]
        public void Learning_NeedsASkillPointALearnableAbilityAndAnUnknownOne()
        {
            CharacterProgress progress = NewCharacter();
            Assert.That(progress.LearnSpell(LearnableSpell, isLearnable: true), Is.EqualTo(ProgressionResult.NoSkillPoints));

            progress.GrantPoints(0, 2);
            Assert.That(progress.LearnSpell(LearnableSpell, isLearnable: false), Is.EqualTo(ProgressionResult.NotLearnable));
            Assert.That(progress.LearnSpell(13, isLearnable: true), Is.EqualTo(ProgressionResult.AlreadyKnown));
            Assert.That(progress.SkillPoints, Is.EqualTo(2));

            Assert.That(progress.LearnSpell(LearnableSpell, isLearnable: true), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.GetSpellRank(LearnableSpell), Is.EqualTo(1));
            Assert.That(progress.SkillPoints, Is.EqualTo(1));
        }

        [Test]
        public void Rank_IsCappedByTheCharacterLevel()
        {
            CharacterProgress progress = NewCharacter();
            progress.GrantPoints(0, 5);
            Assert.That(progress.RaiseSpellRank(13, hasRanks: true), Is.EqualTo(ProgressionResult.RankNeedsLevel));

            progress.SetLevel(2);
            Assert.That(progress.RaiseSpellRank(13, hasRanks: true), Is.EqualTo(ProgressionResult.Ok));
            Assert.That(progress.GetSpellRank(13), Is.EqualTo(2));
            Assert.That(progress.RaiseSpellRank(13, hasRanks: true), Is.EqualTo(ProgressionResult.RankNeedsLevel));
        }

        [Test]
        public void Rank_IsCappedByTheHighestRank()
        {
            CharacterProgress progress = NewCharacter();
            progress.SetLevel(25);
            for (int rank = 2; rank <= 10; rank++)
            {
                Assert.That(progress.RaiseSpellRank(13, hasRanks: true), Is.EqualTo(ProgressionResult.Ok));
            }

            Assert.That(progress.GetSpellRank(13), Is.EqualTo(10));
            Assert.That(progress.RaiseSpellRank(13, hasRanks: true), Is.EqualTo(ProgressionResult.RankAtMaximum));
        }

        [Test]
        public void Rank_NeedsAKnownAbilityWithRanksAndASkillPoint()
        {
            CharacterProgress progress = NewCharacter();
            progress.SetLevel(5);
            int points = progress.SkillPoints;

            Assert.That(progress.RaiseSpellRank(LearnableSpell, hasRanks: true), Is.EqualTo(ProgressionResult.NotKnown));
            Assert.That(progress.RaiseSpellRank(13, hasRanks: false), Is.EqualTo(ProgressionResult.RankNotRaisable));
            Assert.That(progress.SkillPoints, Is.EqualTo(points));

            for (int spent = 0; spent < points; spent++)
            {
                Assert.That(progress.RaiseSpellRank(13, hasRanks: true), Is.EqualTo(ProgressionResult.Ok));
            }
            Assert.That(progress.RaiseSpellRank(10, hasRanks: true), Is.EqualTo(ProgressionResult.NoSkillPoints));
        }

        [Test]
        public void OnlyExecutableAbilitiesOfTheLearnableTabAreLearnable()
        {
            SpellTemplate learnable = new() { Entry = 990, AbilitiesTab = 1, Effect1 = SpellEffect.SchoolDamage };
            SpellTemplate general = new() { Entry = 991, AbilitiesTab = 0, Effect1 = SpellEffect.SchoolDamage };
            SpellTemplate npcSpell = new() { Entry = 992, Effect1 = SpellEffect.SchoolDamage };
            SpellTemplate withoutEffect = new() { Entry = 993, AbilitiesTab = 1 };

            Assert.That(SpellLearnRules.IsLearnable(learnable), Is.True);
            Assert.That(SpellLearnRules.IsLearnable(general), Is.False);
            Assert.That(SpellLearnRules.IsLearnable(npcSpell), Is.False);
            Assert.That(SpellLearnRules.IsLearnable(withoutEffect), Is.False);
            Assert.That(SpellLearnRules.IsLearnable(null), Is.False);
            Assert.That(SpellLearnRules.HasRanks(new SpellTemplate { CanLevelUp = 1 }), Is.True);
            Assert.That(SpellLearnRules.HasRanks(learnable), Is.False);
        }

        [Test]
        public void UnknownAbility_HasItsOwnCastMessage()
        {
            Assert.That(CastResultStrings.Get(CastResult.SpellNotLearned), Is.EqualTo("You have not learned that ability."));
        }

        [Test]
        public void OwnerState_CarriesExperienceAndPointsToTheMirror()
        {
            CharacterProgress server = NewCharacter();
            server.AddExperience(230);
            server.SpendStatPoint(PrimaryStat.Courage);

            CharacterProgress mirror = new(m_Tables, m_Rules);
            OwnerProgressState.From(server).CopyTo(mirror, server.Level);

            Assert.That(mirror.Level, Is.EqualTo(3));
            Assert.That(mirror.Experience, Is.EqualTo(30));
            Assert.That(mirror.StatPoints, Is.EqualTo(9));
            Assert.That(mirror.SkillPoints, Is.EqualTo(2));
            Assert.That(mirror.GetSpentPoints(PrimaryStat.Courage), Is.EqualTo(1));
        }

        // ---- helpers ----

        private int KillExperience(int npcLevel, int playerLevel, bool isElite = false, bool isBoss = false, int recipients = 1)
        {
            return ExperienceRules.KillExperience(m_Tables, m_Rules, npcLevel, isElite, isBoss, playerLevel, recipients);
        }

        private CharacterProgress NewCharacter()
        {
            CharacterProgress progress = new(m_Tables, m_Rules);
            progress.Reset(s_Start);
            return progress;
        }

        private static string ReadShipped(string fileName)
        {
            return File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ProgressionLoader.SubFolder, fileName));
        }
    }
}
