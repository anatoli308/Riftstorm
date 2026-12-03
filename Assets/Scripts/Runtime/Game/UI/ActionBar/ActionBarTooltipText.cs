namespace Riftstorm.Game.UI.ActionBar
{
    /// <summary>Texts of the action bar tooltips that are not part of the spell or item tooltip itself.</summary>
    public static class ActionBarTooltipText
    {
        /// <summary>Meta line of an item slot whose item is not in the inventory.</summary>
        public const string NoneInInventory = "None in inventory";

        private const string Separator = " \u2022 ";

        /// <summary>Title of an ability slot: the name and, for a learned ability, its rank, e.g. <c>Fireball (Rank 2/10)</c>.</summary>
        /// <param name="name">Name of the spell; empty shows the entry instead.</param>
        /// <param name="entry">Spell entry.</param>
        /// <param name="rank">Current rank; 0 when the ability has none.</param>
        /// <param name="highestRank">Highest rank the ability can reach; 1 or below for an ability without ranks.</param>
        public static string AbilityName(string name, int entry, int rank, int highestRank)
        {
            string title = string.IsNullOrWhiteSpace(name) ? $"#{entry}" : name;
            string rankLabel = ProgressionHudText.RankLabel(rank, highestRank);
            return rankLabel.Length > 0 ? $"{title} ({rankLabel})" : title;
        }

        /// <summary>Appends the key of the slot to a meta line, e.g. <c>Instant • Key: Shift+1</c>; unchanged for an unbound slot.</summary>
        /// <param name="meta">Meta line of the tooltip; may be empty.</param>
        /// <param name="keyDisplay">Display text of the binding; empty when unbound.</param>
        public static string WithKey(string meta, string keyDisplay)
        {
            if (string.IsNullOrEmpty(keyDisplay))
            {
                return meta ?? string.Empty;
            }
            string key = $"Key: {keyDisplay}";
            return string.IsNullOrEmpty(meta) ? key : meta + Separator + key;
        }
    }
}
