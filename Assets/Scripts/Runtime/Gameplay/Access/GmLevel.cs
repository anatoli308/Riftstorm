using System;

namespace Riftstorm.Gameplay.Access
{
    /// <summary>Access level of a player for console commands, lowest first.</summary>
    public enum GmLevel : byte
    {
        /// <summary>Ordinary player.</summary>
        Player = 0,
        /// <summary>Moderator.</summary>
        Moderator = 1,
        /// <summary>Game master: may change characters (level, items, abilities).</summary>
        GameMaster = 2,
        /// <summary>Administrator: highest level.</summary>
        Administrator = 3,
    }

    /// <summary>Conversions of <see cref="GmLevel"/>.</summary>
    public static class GmLevels
    {
        /// <summary>Highest level that exists.</summary>
        public const GmLevel Highest = GmLevel.Administrator;

        /// <summary>True when <paramref name="value"/> names a level.</summary>
        /// <param name="value">Numeric level, e.g. from a data file.</param>
        public static bool IsDefined(long value) => value >= (long)GmLevel.Player && value <= (long)Highest;

        /// <summary>Level of a replicated value; anything above the highest level counts as the highest.</summary>
        /// <param name="value">Numeric level.</param>
        public static GmLevel FromByte(byte value) => (GmLevel)Math.Min(value, (byte)Highest);

        /// <summary>Display name, e.g. <c>Game Master</c>.</summary>
        /// <param name="level">Access level.</param>
        public static string DisplayName(GmLevel level) => level switch
        {
            GmLevel.Player => "Player",
            GmLevel.Moderator => "Moderator",
            GmLevel.GameMaster => "Game Master",
            _ => "Administrator",
        };
    }

    /// <summary>
    /// Which access level a console command needs. The server checks this table before it runs a
    /// command that changes game state; the console uses it for <c>/help</c> and an early refusal.
    /// A command that is not listed does only what the game UI allows and needs no level.
    /// </summary>
    public static class CommandAccessRules
    {
        /// <summary>Answer to a player whose level is too low.</summary>
        public const string RefusedMessage = "You do not have permission to use that command.";

        /// <summary>Sets the character level.</summary>
        public const string Level = "level";

        /// <summary>Adds experience.</summary>
        public const string Experience = "xp";

        /// <summary>Teaches abilities without cost.</summary>
        public const string Learn = "learn";

        /// <summary>Adds stat and skill points.</summary>
        public const string Points = "points";

        /// <summary>Creates items in the inventory.</summary>
        public const string Give = "give";

        /// <summary>Sets the combat weapon without an item.</summary>
        public const string Weapon = "weapon";

        /// <summary>Sets the off-hand without an item.</summary>
        public const string Offhand = "offhand";

        /// <summary>Saves every account character of the server now.</summary>
        public const string SaveAll = "saveall";

        private static readonly (string Command, GmLevel Level)[] s_MinimumLevels =
        {
            (Level, GmLevel.GameMaster),
            (Experience, GmLevel.GameMaster),
            (Learn, GmLevel.GameMaster),
            (Points, GmLevel.GameMaster),
            (Give, GmLevel.GameMaster),
            (Weapon, GmLevel.GameMaster),
            (Offhand, GmLevel.GameMaster),
            (SaveAll, GmLevel.Administrator),
        };

        /// <summary>Lowest level that may use <paramref name="command"/>; <see cref="GmLevel.Player"/> for an unlisted one.</summary>
        /// <param name="command">Command name without the slash; letter case is ignored.</param>
        public static GmLevel MinimumLevel(string command)
        {
            for (int index = 0; index < s_MinimumLevels.Length; index++)
            {
                if (string.Equals(s_MinimumLevels[index].Command, command, StringComparison.OrdinalIgnoreCase))
                {
                    return s_MinimumLevels[index].Level;
                }
            }
            return GmLevel.Player;
        }

        /// <summary>True when a player of <paramref name="level"/> may use <paramref name="command"/>.</summary>
        /// <param name="command">Command name without the slash.</param>
        /// <param name="level">Access level of the player.</param>
        public static bool IsAllowed(string command, GmLevel level) => level >= MinimumLevel(command);
    }
}
