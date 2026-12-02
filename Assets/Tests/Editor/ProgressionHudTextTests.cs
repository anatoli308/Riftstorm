using NUnit.Framework;
using Riftstorm.Game.Spells;
using Riftstorm.Game.UI;
using Riftstorm.Game.UI.Spellbook;

namespace Riftstorm.Tests
{
    /// <summary>Texts and fill values of the progression HUD and the next-rank line of the spellbook tooltip.</summary>
    public sealed class ProgressionHudTextTests
    {
        // ---- Experience bar -------------------------------------------------------

        [Test]
        public void TheExperienceBarFillsWithTheShareOfTheLevel()
        {
            Assert.That(ProgressionHudText.ExperienceFill(0, 100), Is.EqualTo(0f));
            Assert.That(ProgressionHudText.ExperienceFill(45, 123), Is.EqualTo(45f / 123f).Within(0.0001f));
        }

        [Test]
        public void TheExperienceBarIsFullAtTheHighestLevel()
        {
            Assert.That(ProgressionHudText.ExperienceFill(0, 0), Is.EqualTo(1f));
        }

        [Test]
        public void TheExperienceBarNeverOverflows()
        {
            Assert.That(ProgressionHudText.ExperienceFill(150, 100), Is.EqualTo(1f));
            Assert.That(ProgressionHudText.ExperienceFill(-5, 100), Is.EqualTo(0f));
        }

        [Test]
        public void TheExperienceBarNamesLevelAndProgress()
        {
            Assert.That(ProgressionHudText.ExperienceBar(3, 45, 123), Is.EqualTo("Level 3  \u2014  45 / 123 XP"));
        }

        [Test]
        public void TheExperienceBarMarksTheHighestLevel()
        {
            Assert.That(ProgressionHudText.ExperienceBar(25, 0, 0), Is.EqualTo("Level 25 (max)"));
            Assert.That(ProgressionHudText.Experience(0, 0), Is.EqualTo("Maximum level"));
        }

        // ---- Class, title, banner -------------------------------------------------

        [Test]
        public void ClassAndLevelLeaveOutAnUnknownClass()
        {
            Assert.That(ProgressionHudText.ClassAndLevel("Paladin", 3), Is.EqualTo("Paladin  \u2014  Level 3"));
            Assert.That(ProgressionHudText.ClassAndLevel(string.Empty, 3), Is.EqualTo("Level 3"));
        }

        [Test]
        public void ClassAndTitleLeaveOutEmptyParts()
        {
            Assert.That(ProgressionHudText.ClassAndTitle("Paladin", "Sergeant"), Is.EqualTo("Paladin, Sergeant"));
            Assert.That(ProgressionHudText.ClassAndTitle("Paladin", string.Empty), Is.EqualTo("Paladin"));
            Assert.That(ProgressionHudText.ClassAndTitle(string.Empty, "Sergeant"), Is.EqualTo("Sergeant"));
            Assert.That(ProgressionHudText.ClassAndTitle(null, null), Is.Empty);
        }

        [Test]
        public void TheLevelUpBannerShowsTheTitleOnlyWhenTheLevelHasOne()
        {
            Assert.That(ProgressionHudText.LevelUpBanner(3, "Lance Corporal"), Is.EqualTo("Level 3 \u2014 Lance Corporal"));
            Assert.That(ProgressionHudText.LevelUpBanner(1, string.Empty), Is.EqualTo("Level 1"));
        }

        // ---- Points and ranks -----------------------------------------------------

        [Test]
        public void AKnownAbilityShowsItsRankAndAnUnknownOneNothing()
        {
            Assert.That(ProgressionHudText.RankLabel(2), Is.EqualTo("Rank 2"));
            Assert.That(ProgressionHudText.RankLabel(0), Is.Empty);
        }

        [Test]
        public void TheUnspentPointsHintNamesAmountAndWindowKey()
        {
            Assert.That(ProgressionHudText.UnspentPointsHint(5, 1, "C", "P"), Is.EqualTo("+5 [C]  +1 [P]"));
            Assert.That(ProgressionHudText.UnspentPointsHint(5, 0, "C", "P"), Is.EqualTo("+5 [C]"));
            Assert.That(ProgressionHudText.UnspentPointsHint(0, 2, "C", "P"), Is.EqualTo("+2 [P]"));
        }

        [Test]
        public void TheUnspentPointsHintIsEmptyWhenEverythingIsSpent()
        {
            Assert.That(ProgressionHudText.UnspentPointsHint(0, 0, "C", "P"), Is.Empty);
        }

        // ---- Next rank line -------------------------------------------------------

        [Test]
        public void TheNextRankLineShowsTheEffectValueOfTheNextRank()
        {
            SpellTemplate spell = new()
            {
                Entry = 960,
                Effect1 = SpellEffect.Heal,
                Effect1Data1 = 10,
                Effect1ScaleFormula = "value+(splvl*3)",
            };

            string line = SpellRankPreview.NextRankLine(spell, new SpellFormulaContext(clvl: 5, splvl: 2));

            Assert.That(line, Is.EqualTo("Next rank: 19 (now 16)"));
        }

        [Test]
        public void TheNextRankLineFallsBackToTheDuration()
        {
            SpellTemplate spell = new()
            {
                Entry = 961,
                Effect1 = SpellEffect.Heal,
                Effect1Data1 = 10,
                Duration = 0,
                DurationFormula = "800+(splvl*200)",
            };

            string line = SpellRankPreview.NextRankLine(spell, new SpellFormulaContext(clvl: 5, splvl: 1));

            Assert.That(line, Is.EqualTo("Next rank: 1.2 sec (now 1 sec)"));
        }

        [Test]
        public void TheNextRankLineIsEmptyWhenTheRankChangesNothing()
        {
            SpellTemplate spell = new()
            {
                Entry = 962,
                Effect1 = SpellEffect.Heal,
                Effect1Data1 = 10,
            };

            Assert.That(SpellRankPreview.NextRankLine(spell, new SpellFormulaContext(clvl: 5, splvl: 1)), Is.Empty);
            Assert.That(SpellRankPreview.NextRankLine(null, new SpellFormulaContext(clvl: 5, splvl: 1)), Is.Empty);
        }
    }
}
