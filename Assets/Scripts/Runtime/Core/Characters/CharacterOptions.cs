using System;
using System.Collections.Generic;

namespace Riftstorm.Core.Characters
{
    /// <summary>
    /// What a character may be made of: the class ids and the number of heads per gender. Built
    /// from the progression data, so client and server check a <see cref="CharacterChoice"/>
    /// against the same lists.
    /// </summary>
    public sealed class CharacterOptions
    {
        private static CharacterOptions s_Current;

        private readonly int[] m_ClassIds;
        private readonly int[] m_HeadCounts;

        /// <summary>Options without any class or gender: every choice is invalid.</summary>
        public static CharacterOptions Empty { get; } = new(Array.Empty<int>(), Array.Empty<int>());

        /// <summary>
        /// Options the handshake and the character creation read. The progression loader assigns
        /// them at startup; <c>null</c> selects <see cref="Empty"/>.
        /// </summary>
        public static CharacterOptions Current
        {
            get => s_Current ?? Empty;
            set => s_Current = value;
        }

        /// <summary>Ids of the classes a character may have.</summary>
        public IReadOnlyList<int> ClassIds => m_ClassIds;

        /// <summary>Number of genders; a gender is its index.</summary>
        public int GenderCount => m_HeadCounts.Length;

        /// <summary>Creates the options.</summary>
        /// <param name="classIds">Ids of the selectable classes.</param>
        /// <param name="headCountsByGender">Number of heads of each gender, indexed by gender.</param>
        public CharacterOptions(int[] classIds, int[] headCountsByGender)
        {
            m_ClassIds = classIds ?? Array.Empty<int>();
            m_HeadCounts = headCountsByGender ?? Array.Empty<int>();
        }

        /// <summary>True when <paramref name="classId"/> is a selectable class.</summary>
        public bool HasClass(int classId) => Array.IndexOf(m_ClassIds, classId) >= 0;

        /// <summary>True when <paramref name="gender"/> exists.</summary>
        public bool HasGender(int gender) => gender >= 0 && gender < m_HeadCounts.Length;

        /// <summary>Number of heads of <paramref name="gender"/>; 0 for an unknown gender.</summary>
        public int HeadCount(int gender) => HasGender(gender) ? m_HeadCounts[gender] : 0;
    }
}
