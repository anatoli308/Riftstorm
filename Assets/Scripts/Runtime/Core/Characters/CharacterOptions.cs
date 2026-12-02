using System;

namespace Riftstorm.Core.Characters
{
    /// <summary>
    /// What a character may be made of: the number of heads per gender. Built from the
    /// progression data, so client and server check a <see cref="CharacterChoice"/> against the
    /// same lists.
    /// </summary>
    public sealed class CharacterOptions
    {
        private static CharacterOptions s_Current;

        private readonly int[] m_HeadCounts;

        /// <summary>Options without any gender: every choice is invalid.</summary>
        public static CharacterOptions Empty { get; } = new(Array.Empty<int>());

        /// <summary>
        /// Options the handshake and the character creation read. The progression loader assigns
        /// them at startup; <c>null</c> selects <see cref="Empty"/>.
        /// </summary>
        public static CharacterOptions Current
        {
            get => s_Current ?? Empty;
            set => s_Current = value;
        }

        /// <summary>Number of genders; a gender is its index.</summary>
        public int GenderCount => m_HeadCounts.Length;

        /// <summary>Creates the options.</summary>
        /// <param name="headCountsByGender">Number of heads of each gender, indexed by gender.</param>
        public CharacterOptions(int[] headCountsByGender)
        {
            m_HeadCounts = headCountsByGender ?? Array.Empty<int>();
        }

        /// <summary>True when <paramref name="gender"/> exists.</summary>
        public bool HasGender(int gender) => gender >= 0 && gender < m_HeadCounts.Length;

        /// <summary>Number of heads of <paramref name="gender"/>; 0 for an unknown gender.</summary>
        public int HeadCount(int gender) => HasGender(gender) ? m_HeadCounts[gender] : 0;
    }
}
