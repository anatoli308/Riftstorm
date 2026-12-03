using System;
using System.Globalization;
using System.Text;
using Riftstorm.Game.Social;
using Riftstorm.Game.UI.Pvp;

namespace Riftstorm.Game.UI.Social
{
    /// <summary>Texts of the social window and of <c>/who</c>; pure.</summary>
    public static class SocialHudText
    {
        /// <summary>Title of the window.</summary>
        public const string Title = "Social";

        /// <summary>Shown until the first answer of the server arrives.</summary>
        public const string Loading = "Asking the server...";

        /// <summary>Shown for an answer without players.</summary>
        public const string Empty = "Nobody is online.";

        /// <summary>Map column of a player who stands on no known map.</summary>
        public const string UnknownMap = "Unknown";

        private const string GmMarker = " [GM]";
        private const string SelfMarker = " (you)";
        private const string Separator = "  -  ";
        private const string Indent = "\n  ";

        /// <summary>Count line of this server; names the listed part when the server cut the list.</summary>
        /// <param name="shown">Players listed.</param>
        /// <param name="total">Players online on this server.</param>
        public static string CountLine(int shown, int total)
        {
            string line = "Players online: " + Number(total);
            return shown < total ? line + " (showing " + Number(shown) + " of " + Number(total) + ")" : line;
        }

        /// <summary>Count line of the account service: account characters online on all game servers.</summary>
        /// <param name="online">Players online on all servers.</param>
        public static string GlobalLine(int online) => "All servers: " + Number(online);

        /// <summary>Name column: the name, marked for a GM and for the player himself.</summary>
        /// <param name="entry">Player of the roster.</param>
        public static string RowName(in RosterEntry entry)
        {
            string name = entry.Name.ToString();
            if (entry.IsGm)
            {
                name += GmMarker;
            }
            return entry.IsSelf ? name + SelfMarker : name;
        }

        /// <summary>Marker of the PvP mode where no skull is drawn: empty, <c>[PvP]</c> or <c>[Hardcore]</c>.</summary>
        /// <param name="entry">Player of the roster.</param>
        public static string ModeMarker(in RosterEntry entry)
        {
            string marker = PvpHudText.ModeMarker(entry.Mode);
            return marker.Length == 0 ? marker : "[" + marker + "]";
        }

        /// <summary>Level column.</summary>
        /// <param name="entry">Player of the roster.</param>
        public static string RowLevel(in RosterEntry entry) => "Level " + Number(entry.Level);

        /// <summary>Map column: the label of the player's map.</summary>
        /// <param name="entry">Player of the roster.</param>
        /// <param name="mapNameOf">Name of a map id as the map list has it; may return <c>null</c>.</param>
        public static string RowMap(in RosterEntry entry, Func<int, string> mapNameOf)
        {
            return MapLabel(entry.MapId > 0 && mapNameOf != null ? mapNameOf(entry.MapId) : null);
        }

        /// <summary>A map name of the data (<c>stormrock_ruins</c>) as words with capitals (<c>Stormrock Ruins</c>).</summary>
        /// <param name="mapName">Name as the map list has it; <c>null</c> or empty gives <see cref="UnknownMap"/>.</param>
        public static string MapLabel(string mapName)
        {
            if (string.IsNullOrWhiteSpace(mapName))
            {
                return UnknownMap;
            }
            StringBuilder label = new(mapName.Length);
            bool wordStart = true;
            foreach (char character in mapName.Trim())
            {
                if (character == '_' || character == ' ')
                {
                    label.Append(' ');
                    wordStart = true;
                    continue;
                }
                label.Append(wordStart ? char.ToUpperInvariant(character) : character);
                wordStart = false;
            }
            return label.ToString();
        }

        /// <summary>
        /// The answer of <c>/who</c>: the count and one line per player (name, level, map, PvP
        /// marker) for the first <paramref name="maxNames"/>, then how many more there are.
        /// </summary>
        /// <param name="roster">Roster the server sent.</param>
        /// <param name="mapNameOf">Name of a map id as the map list has it; may return <c>null</c>.</param>
        /// <param name="maxNames">Most players to name.</param>
        public static string Who(in RosterMessage roster, Func<int, string> mapNameOf, int maxNames)
        {
            int named = Math.Min(roster.Count, Math.Max(0, maxNames));
            StringBuilder text = new("Players online: ");
            text.Append(Number(roster.Total));
            for (int index = 0; index < named; index++)
            {
                RosterEntry entry = roster.Entries[index];
                text.Append(Indent).Append(RowName(entry)).Append(Separator).Append(RowLevel(entry))
                    .Append(Separator).Append(RowMap(entry, mapNameOf));
                string marker = ModeMarker(entry);
                if (marker.Length > 0)
                {
                    text.Append(' ').Append(marker);
                }
            }
            if (roster.Total > named)
            {
                text.Append(Indent).Append("... and ").Append(Number(roster.Total - named)).Append(" more");
            }
            return text.ToString();
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
