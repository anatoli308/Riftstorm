using NUnit.Framework;
using Riftstorm.Game.UI;
using Riftstorm.Game.UI.Spellbook;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Tests
{
    /// <summary>Captions, order and cost lines of the spellbook sections.</summary>
    public sealed class SpellbookSectionsTests
    {
        [TestCase(0, "General")]
        [TestCase(1, "Abilities")]
        [TestCase(2, "Talents")]
        public void EveryTabHasItsOwnCaption(int tab, string caption)
        {
            Assert.That(SpellbookSections.Title(tab), Is.EqualTo(caption));
        }

        [Test]
        public void AbilitiesComeFirstThenTalentsThenTheGeneralSpells()
        {
            Assert.That(SpellbookSections.Order(1), Is.LessThan(SpellbookSections.Order(2)));
            Assert.That(SpellbookSections.Order(2), Is.LessThan(SpellbookSections.Order(0)));
            Assert.That(SpellbookSections.Order(0), Is.LessThan(SpellbookSections.Order(3)));
        }

        [Test]
        public void TheCostLineNamesThePoolThatPays()
        {
            Assert.That(SpellbookSections.CostLine(false, SpellPointPool.Skill, 1), Is.EqualTo("Learn: 1 skill point"));
            Assert.That(SpellbookSections.CostLine(false, SpellPointPool.Talent, 1), Is.EqualTo("Learn: 1 talent point"));
            Assert.That(SpellbookSections.CostLine(true, SpellPointPool.Talent, 2), Is.EqualTo("Raise the rank: 2 talent points"));
        }

        [Test]
        public void ThePointsLineShowsBothPools()
        {
            Assert.That(ProgressionHudText.SpellPoints(3, 2), Is.EqualTo("Skill points: 3   Talent points: 2"));
        }
    }
}
