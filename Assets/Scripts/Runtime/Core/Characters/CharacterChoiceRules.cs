using System;
using System.Text;

namespace Riftstorm.Core.Characters
{
    /// <summary>Why a <see cref="CharacterChoice"/> is refused.</summary>
    public enum CharacterChoiceError
    {
        /// <summary>The choice is valid.</summary>
        None = 0,
        /// <summary>The name is shorter than <see cref="CharacterChoiceRules.MinNameLength"/>.</summary>
        NameTooShort,
        /// <summary>The name is longer than <see cref="CharacterChoiceRules.MaxNameLength"/>.</summary>
        NameTooLong,
        /// <summary>The name holds something other than letters, digits, spaces, hyphens and apostrophes.</summary>
        NameInvalidCharacters,
        /// <summary>The name starts or ends with a space or holds two spaces in a row.</summary>
        NameSpacing,
        /// <summary>The name needs more than <see cref="CharacterChoiceRules.MaxNameBytes"/> UTF-8 bytes.</summary>
        NameTooManyBytes,
        /// <summary>The gender does not exist.</summary>
        UnknownGender,
        /// <summary>The class does not exist.</summary>
        UnknownClass,
        /// <summary>The gender has no such head.</summary>
        UnknownHead,
    }

    /// <summary>
    /// The one validation of a <see cref="CharacterChoice"/>: the character creation uses it
    /// before connecting and the server uses it again before it approves the connection.
    /// </summary>
    public static class CharacterChoiceRules
    {
        /// <summary>Fewest characters of a name.</summary>
        public const int MinNameLength = 2;

        /// <summary>Most characters of a name.</summary>
        public const int MaxNameLength = 16;

        /// <summary>Most UTF-8 bytes of a name: the payload of the replicated 32 byte fixed string.</summary>
        public const int MaxNameBytes = 29;

        /// <summary>Refusal for a name another connected player already carries.</summary>
        public const string NameInUseMessage = "That name is in use.";

        /// <summary>Name as it is sent: without surrounding white space.</summary>
        /// <param name="raw">Text of the name field; may be <c>null</c>.</param>
        public static string NormalizeName(string raw) => raw == null ? string.Empty : raw.Trim();

        /// <summary>Checks the whole choice; the name is expected to be normalized already.</summary>
        /// <param name="choice">Choice to check.</param>
        /// <param name="options">Classes, genders and heads that exist.</param>
        /// <returns>The first problem, or <see cref="CharacterChoiceError.None"/>.</returns>
        public static CharacterChoiceError Validate(in CharacterChoice choice, CharacterOptions options)
        {
            CharacterChoiceError nameError = ValidateName(choice.Name);
            if (nameError != CharacterChoiceError.None)
            {
                return nameError;
            }
            if (options == null || !options.HasGender(choice.Gender))
            {
                return CharacterChoiceError.UnknownGender;
            }
            if (!options.HasClass(choice.ClassId))
            {
                return CharacterChoiceError.UnknownClass;
            }
            if (choice.Head < 0 || choice.Head >= options.HeadCount(choice.Gender))
            {
                return CharacterChoiceError.UnknownHead;
            }
            return CharacterChoiceError.None;
        }

        /// <summary>Checks a normalized name.</summary>
        /// <param name="name">Name to check; may be <c>null</c>.</param>
        /// <returns>The first problem, or <see cref="CharacterChoiceError.None"/>.</returns>
        public static CharacterChoiceError ValidateName(string name)
        {
            if (name == null || name.Length < MinNameLength)
            {
                return CharacterChoiceError.NameTooShort;
            }
            if (name.Length > MaxNameLength)
            {
                return CharacterChoiceError.NameTooLong;
            }
            for (int index = 0; index < name.Length; index++)
            {
                if (!IsNameCharacter(name[index]))
                {
                    return CharacterChoiceError.NameInvalidCharacters;
                }
            }
            if (name[0] == ' ' || name[name.Length - 1] == ' ' || name.IndexOf("  ", StringComparison.Ordinal) >= 0)
            {
                return CharacterChoiceError.NameSpacing;
            }
            return Encoding.UTF8.GetByteCount(name) > MaxNameBytes
                ? CharacterChoiceError.NameTooManyBytes
                : CharacterChoiceError.None;
        }

        /// <summary>True when two names count as the same name (letter case is ignored).</summary>
        public static bool IsSameName(string first, string second)
        {
            return string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when <paramref name="error"/> concerns the name.</summary>
        public static bool IsNameError(CharacterChoiceError error)
        {
            return error >= CharacterChoiceError.NameTooShort && error <= CharacterChoiceError.NameTooManyBytes;
        }

        /// <summary>Short text for the player; empty for <see cref="CharacterChoiceError.None"/>.</summary>
        public static string Message(CharacterChoiceError error)
        {
            switch (error)
            {
                case CharacterChoiceError.NameTooShort: return "The name needs at least 2 characters.";
                case CharacterChoiceError.NameTooLong: return "The name may have at most 16 characters.";
                case CharacterChoiceError.NameInvalidCharacters: return "Use only letters, digits, spaces, hyphens and apostrophes.";
                case CharacterChoiceError.NameSpacing: return "No spaces at the start or end and no double spaces.";
                case CharacterChoiceError.NameTooManyBytes: return "The name is too long for these letters.";
                case CharacterChoiceError.UnknownGender: return "Choose a body.";
                case CharacterChoiceError.UnknownClass: return "Choose a class.";
                case CharacterChoiceError.UnknownHead: return "That head is not available.";
                default: return string.Empty;
            }
        }

        private static bool IsNameCharacter(char character)
        {
            return char.IsLetter(character) || char.IsDigit(character)
                || character == ' ' || character == '-' || character == '\'';
        }
    }
}
