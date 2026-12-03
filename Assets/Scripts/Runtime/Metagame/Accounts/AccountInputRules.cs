using Riftstorm.Core.Characters;

namespace Tolik.Riftstorm.Runtime.Metagame.Accounts
{
    /// <summary>
    /// The checks the login screens make before they ask the account service. They mirror the
    /// rules of the service (authserver-riftstorm), which checks again and has the last word.
    /// Every method answers with the sentence for the player, or <c>null</c> when the input is fine.
    /// </summary>
    public static class AccountInputRules
    {
        /// <summary>Fewest characters of an account name.</summary>
        public const int MinUsernameLength = 3;

        /// <summary>Most characters of an account name.</summary>
        public const int MaxUsernameLength = 16;

        /// <summary>Fewest characters of a password.</summary>
        public const int MinPasswordLength = 8;

        /// <summary>Most characters of a password.</summary>
        public const int MaxPasswordLength = 128;

        /// <summary>Fewest letters of an account character's name.</summary>
        public const int MinCharacterNameLength = 3;

        /// <summary>Most letters of an account character's name.</summary>
        public const int MaxCharacterNameLength = 16;

        /// <summary>Shown for an account name that breaks the naming rule.</summary>
        public const string UsernameMessage = "The account name must have 3 to 16 characters: letters, digits or underscore.";

        /// <summary>Shown for a password of the wrong length.</summary>
        public const string PasswordMessage = "The password must have 8 to 128 characters.";

        /// <summary>Shown when the repeated password differs.</summary>
        public const string RepeatMessage = "The passwords do not match.";

        /// <summary>Shown for a character name that breaks the naming rule.</summary>
        public const string CharacterNameMessage = "The character name must have 3 to 16 letters (A-Z).";

        /// <summary>Shown when the login form has no account name.</summary>
        public const string UsernameMissingMessage = "Enter your account name.";

        /// <summary>Shown when the login form has no password.</summary>
        public const string PasswordMissingMessage = "Enter your password.";

        /// <summary>Shown when the typed name does not confirm the deletion.</summary>
        public const string DeleteMismatchMessage = "Type the character's name exactly to delete it.";

        /// <summary>Shown when the server address field is empty.</summary>
        public const string AddressMissingMessage = "Server address is required.";

        /// <summary>Shown when the port field holds no port number.</summary>
        public const string PortMessage = "Port must be a number between 0 and 65535.";

        /// <summary>Account name as it is sent: without surrounding white space.</summary>
        /// <param name="raw">Text of the field; may be <c>null</c>.</param>
        public static string NormalizeUsername(string raw) => raw == null ? string.Empty : raw.Trim();

        /// <summary>Problem of a new account name (already normalized).</summary>
        public static string UsernameProblem(string username)
        {
            if (username == null || username.Length < MinUsernameLength || username.Length > MaxUsernameLength)
            {
                return UsernameMessage;
            }
            for (int index = 0; index < username.Length; index++)
            {
                if (!IsUsernameCharacter(username[index]))
                {
                    return UsernameMessage;
                }
            }
            return null;
        }

        /// <summary>Problem of a new password; passwords are never trimmed.</summary>
        public static string PasswordProblem(string password)
        {
            int length = CodePointCount(password);
            return length < MinPasswordLength || length > MaxPasswordLength ? PasswordMessage : null;
        }

        /// <summary>Problem of the repeated password.</summary>
        public static string RepeatProblem(string password, string repeat)
        {
            return string.Equals(password ?? string.Empty, repeat ?? string.Empty, System.StringComparison.Ordinal) ? null : RepeatMessage;
        }

        /// <summary>Problem of the account name in the login form: only an empty one is refused here.</summary>
        public static string LoginUsernameProblem(string username)
        {
            return string.IsNullOrEmpty(username) ? UsernameMissingMessage : null;
        }

        /// <summary>Problem of the password in the login form: only an empty one is refused here.</summary>
        public static string LoginPasswordProblem(string password)
        {
            return string.IsNullOrEmpty(password) ? PasswordMissingMessage : null;
        }

        /// <summary>Character name in the spelling the service stores: trimmed, first letter upper case, the rest lower case.</summary>
        /// <param name="raw">Text of the field; may be <c>null</c>.</param>
        public static string NormalizeCharacterName(string raw)
        {
            string name = raw == null ? string.Empty : raw.Trim();
            if (name.Length == 0)
            {
                return name;
            }
            return char.ToUpperInvariant(name[0]) + name.Substring(1).ToLowerInvariant();
        }

        /// <summary>Problem of an account character's name (already normalized).</summary>
        public static string CharacterNameProblem(string name)
        {
            if (name == null || name.Length < MinCharacterNameLength || name.Length > MaxCharacterNameLength)
            {
                return CharacterNameMessage;
            }
            for (int index = 0; index < name.Length; index++)
            {
                if (!IsAsciiLetter(name[index]))
                {
                    return CharacterNameMessage;
                }
            }
            return null;
        }

        /// <summary>Problem of the chosen body: the gender and head must exist in <paramref name="options"/>.</summary>
        public static string AppearanceProblem(int gender, int head, CharacterOptions options)
        {
            if (options == null || !options.HasGender(gender))
            {
                return CharacterChoiceRules.Message(CharacterChoiceError.UnknownGender);
            }
            return head < 0 || head >= options.HeadCount(gender)
                ? CharacterChoiceRules.Message(CharacterChoiceError.UnknownHead)
                : null;
        }

        /// <summary>Problem of the name typed to confirm a deletion; letter case and surrounding spaces do not matter.</summary>
        /// <param name="typed">Text of the confirmation field.</param>
        /// <param name="characterName">Name of the character to delete.</param>
        public static string DeleteConfirmationProblem(string typed, string characterName)
        {
            bool matches = !string.IsNullOrEmpty(characterName)
                && CharacterChoiceRules.IsSameName((typed ?? string.Empty).Trim(), characterName);
            return matches ? null : DeleteMismatchMessage;
        }

        /// <summary>Reads the game-server fields.</summary>
        /// <param name="addressText">Text of the address field.</param>
        /// <param name="portText">Text of the port field.</param>
        /// <param name="address">Trimmed address when the fields are fine.</param>
        /// <param name="port">Port when the fields are fine.</param>
        /// <returns>The problem, or <c>null</c>.</returns>
        public static string ServerProblem(string addressText, string portText, out string address, out ushort port)
        {
            address = addressText == null ? string.Empty : addressText.Trim();
            port = 0;
            if (address.Length == 0)
            {
                return AddressMissingMessage;
            }
            return ushort.TryParse(portText == null ? string.Empty : portText.Trim(), out port) ? null : PortMessage;
        }

        private static bool IsUsernameCharacter(char character)
        {
            return IsAsciiLetter(character) || (character >= '0' && character <= '9') || character == '_';
        }

        private static bool IsAsciiLetter(char character)
        {
            return (character >= 'A' && character <= 'Z') || (character >= 'a' && character <= 'z');
        }

        /// <summary>Length as the service counts it: a surrogate pair is one character.</summary>
        private static int CodePointCount(string text)
        {
            if (text == null)
            {
                return 0;
            }
            int count = 0;
            for (int index = 0; index < text.Length; index++)
            {
                if (!char.IsLowSurrogate(text[index]))
                {
                    count++;
                }
            }
            return count;
        }
    }
}
