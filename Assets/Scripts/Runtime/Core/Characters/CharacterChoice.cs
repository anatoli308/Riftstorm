using System;

namespace Riftstorm.Core.Characters
{
    /// <summary>
    /// What a player chooses in character creation. The client sends it with the connection
    /// request; the server checks it with <see cref="CharacterChoiceRules.Validate"/> and builds
    /// the character from it.
    /// </summary>
    [Serializable]
    public struct CharacterChoice : IEquatable<CharacterChoice>
    {
        /// <summary>Display name, already trimmed.</summary>
        public string Name;

        /// <summary>Index of the gender in the appearance data (0 male, 1 female).</summary>
        public int Gender;

        /// <summary>Index of the head among the heads of <see cref="Gender"/>.</summary>
        public int Head;

        /// <summary>Character of a player nobody chose anything for: "Player", first gender, first head.</summary>
        public static CharacterChoice Default => new("Player", 0, 0);

        /// <summary>Creates a choice.</summary>
        public CharacterChoice(string name, int gender, int head)
        {
            Name = name;
            Gender = gender;
            Head = head;
        }

        /// <inheritdoc/>
        public bool Equals(CharacterChoice other)
        {
            return string.Equals(Name, other.Name, StringComparison.Ordinal)
                && Gender == other.Gender && Head == other.Head;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is CharacterChoice other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(Name, Gender, Head);
    }
}
