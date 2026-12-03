using Riftstorm.Game.Progression;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.UI.Spellbook
{
    /// <summary>Sections of the spellbook, one per <c>abilities_tab</c>: their captions and their order.</summary>
    public static class SpellbookSections
    {
        private const int GeneralTab = 0;
        private const int FirstUnknownTabOrder = 3;

        /// <summary>Caption of the section of <paramref name="tab"/>.</summary>
        /// <param name="tab">Value of <c>abilities_tab</c>.</param>
        public static string Title(int tab)
        {
            return tab switch
            {
                GeneralTab => "General",
                SpellLearnRules.TalentsTab => "Talents",
                _ => "Abilities",
            };
        }

        /// <summary>Sort key of the section of <paramref name="tab"/>: abilities, talents, general, then any further tab.</summary>
        /// <param name="tab">Value of <c>abilities_tab</c>.</param>
        public static int Order(int tab)
        {
            return tab switch
            {
                SpellLearnRules.LearnableAbilitiesTab => 0,
                SpellLearnRules.TalentsTab => 1,
                GeneralTab => 2,
                _ => FirstUnknownTabOrder + tab,
            };
        }

        /// <summary>Cost line of learning or ranking up, e.g. <c>Learn: 1 talent point</c>.</summary>
        /// <param name="isKnown">True when the ability is known and the action raises its rank.</param>
        /// <param name="pool">Pool that pays for the ability.</param>
        /// <param name="cost">Points the action costs.</param>
        public static string CostLine(bool isKnown, SpellPointPool pool, int cost)
        {
            string action = isKnown ? "Raise the rank" : "Learn";
            string point = pool == SpellPointPool.Talent ? "talent point" : "skill point";
            return $"{action}: {cost} {point}{(cost == 1 ? string.Empty : "s")}";
        }
    }
}
