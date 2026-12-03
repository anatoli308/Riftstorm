using Riftstorm.Core.Accounts;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>Texts of the character list: what a row tells and how many characters fit.</summary>
    public static class CharacterListText
    {
        private const int FirstLevel = 1;

        /// <summary>Second line of a row: the level and, for a character that played, its map.</summary>
        /// <param name="character">Character of the list.</param>
        public static string Details(AccountCharacter character)
        {
            int level = character.Level < FirstLevel ? FirstLevel : character.Level;
            string map = MapLabel(character.Map);
            return map.Length == 0 ? $"Level {level}" : $"Level {level} - {map}";
        }

        /// <summary>Map name with a leading capital; empty for a character that never played.</summary>
        /// <param name="map">Map as the service stores it; may be <c>null</c>.</param>
        public static string MapLabel(string map)
        {
            string name = map == null ? string.Empty : map.Trim();
            return name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        /// <summary>True when the account may get another character; an unknown limit (0) leaves the decision to the service.</summary>
        /// <param name="count">Characters the account has.</param>
        /// <param name="maxCharacters">Limit of the service.</param>
        public static bool CanCreate(int count, int maxCharacters)
        {
            return maxCharacters <= 0 || count < maxCharacters;
        }

        /// <summary>Line below the list: how many of the allowed characters exist, or why no new one can be made.</summary>
        /// <param name="count">Characters the account has.</param>
        /// <param name="maxCharacters">Limit of the service.</param>
        public static string Count(int count, int maxCharacters)
        {
            if (maxCharacters <= 0)
            {
                return count == 1 ? "1 character" : $"{count} characters";
            }
            return CanCreate(count, maxCharacters)
                ? $"{count} of {maxCharacters} characters"
                : LimitReached(maxCharacters);
        }

        /// <summary>Reason why "New character" is not available.</summary>
        /// <param name="maxCharacters">Limit of the service.</param>
        public static string LimitReached(int maxCharacters)
        {
            return $"Max characters reached ({maxCharacters} of {maxCharacters}). Delete one to create a new character.";
        }

        /// <summary>Question of the delete confirmation.</summary>
        /// <param name="characterName">Name the player has to type.</param>
        public static string DeleteQuestion(string characterName)
        {
            return $"Deleting cannot be undone. Type {characterName} to delete this character.";
        }

        /// <summary>Line under the title of the list.</summary>
        /// <param name="username">Account name of the login.</param>
        public static string LoggedInAs(string username) => $"Logged in as {username}";
    }
}
