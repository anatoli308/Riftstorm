using NUnit.Framework;
using Riftstorm.Game.UI;

namespace Riftstorm.Tests
{
    /// <summary>Texts and fill values of the progression HUD.</summary>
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

        // ---- Title, banner --------------------------------------------------------

        [Test]
        public void TitleAndLevelLeaveOutAMissingTitle()
        {
            Assert.That(ProgressionHudText.TitleAndLevel("Sergeant", 5), Is.EqualTo("Sergeant  \u2014  Level 5"));
            Assert.That(ProgressionHudText.TitleAndLevel(string.Empty, 1), Is.EqualTo("Level 1"));
            Assert.That(ProgressionHudText.TitleAndLevel(null, 1), Is.EqualTo("Level 1"));
        }

        [Test]
        public void TheLevelUpBannerShowsTheTitleOnlyWhenTheLevelHasOne()
        {
            Assert.That(ProgressionHudText.LevelUpBanner(3, "Lance Corporal"), Is.EqualTo("Level 3 \u2014 Lance Corporal"));
            Assert.That(ProgressionHudText.LevelUpBanner(1, string.Empty), Is.EqualTo("Level 1"));
        }

        // ---- Points and ranks -----------------------------------------------------

        [Test]
        public void AKnownAbilityShowsItsRankOfTheHighestRankAndAnUnknownOneNothing()
        {
            Assert.That(ProgressionHudText.RankLabel(2, 10), Is.EqualTo("Rank 2/10"));
            Assert.That(ProgressionHudText.RankLabel(20, 20), Is.EqualTo("Rank 20/20"));
            Assert.That(ProgressionHudText.RankLabel(0, 10), Is.Empty);
        }

        [Test]
        public void AnAbilityWithoutRanksShowsOnlyItsRank()
        {
            Assert.That(ProgressionHudText.RankLabel(1, 1), Is.EqualTo("Rank 1"));
            Assert.That(ProgressionHudText.RankLabel(1, 0), Is.EqualTo("Rank 1"));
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
    }
}
