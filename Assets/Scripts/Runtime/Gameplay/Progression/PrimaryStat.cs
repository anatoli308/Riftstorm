using System;

namespace Riftstorm.Gameplay.Progression
{
    /// <summary>The six primary stats a character starts with and a stat point can raise.</summary>
    public enum PrimaryStat : byte
    {
        /// <summary>Strength.</summary>
        Strength = 0,
        /// <summary>Agility.</summary>
        Agility = 1,
        /// <summary>Willpower.</summary>
        Willpower = 2,
        /// <summary>Intelligence.</summary>
        Intelligence = 3,
        /// <summary>Courage.</summary>
        Courage = 4,
        /// <summary>Fortitude.</summary>
        Fortitude = 5,
    }

    /// <summary>Names of the primary stats as the progression data files spell them.</summary>
    public static class PrimaryStats
    {
        /// <summary>Number of primary stats; arrays indexed by <see cref="PrimaryStat"/> have this length.</summary>
        public const int Count = 6;

        private static readonly string[] s_Keys = { "strength", "agility", "willpower", "intelligence", "courage", "fortitude" };

        /// <summary>Key of <paramref name="stat"/> in the data files, e.g. <c>strength</c>.</summary>
        /// <param name="stat">Primary stat.</param>
        public static string Key(PrimaryStat stat) => s_Keys[(int)stat];

        /// <summary>True when <paramref name="index"/> names a primary stat.</summary>
        /// <param name="index">Numeric value of a <see cref="PrimaryStat"/>.</param>
        public static bool IsDefined(int index) => index >= 0 && index < Count;

        /// <summary>Finds the stat with the data file key <paramref name="key"/> (case-insensitive).</summary>
        /// <param name="key">Key such as <c>strength</c>.</param>
        /// <param name="stat">The stat when the key is known.</param>
        public static bool TryParse(string key, out PrimaryStat stat)
        {
            for (int index = 0; index < Count; index++)
            {
                if (string.Equals(s_Keys[index], key, StringComparison.OrdinalIgnoreCase))
                {
                    stat = (PrimaryStat)index;
                    return true;
                }
            }
            stat = default;
            return false;
        }
    }

    /// <summary>Base values of a player at one level, including spent stat points.</summary>
    public readonly struct PlayerBaseValues
    {
        /// <summary>Base maximum health.</summary>
        public int MaxHealth { get; }

        /// <summary>Base maximum mana.</summary>
        public int MaxMana { get; }

        /// <summary>Base strength.</summary>
        public int Strength { get; }

        /// <summary>Base agility.</summary>
        public int Agility { get; }

        /// <summary>Base willpower.</summary>
        public int Willpower { get; }

        /// <summary>Base intelligence.</summary>
        public int Intelligence { get; }

        /// <summary>Base courage.</summary>
        public int Courage { get; }

        /// <summary>Base fortitude.</summary>
        public int Fortitude { get; }

        /// <summary>Creates the value set.</summary>
        public PlayerBaseValues(int maxHealth, int maxMana, int strength, int agility, int willpower, int intelligence,
            int courage, int fortitude)
        {
            MaxHealth = maxHealth;
            MaxMana = maxMana;
            Strength = strength;
            Agility = agility;
            Willpower = willpower;
            Intelligence = intelligence;
            Courage = courage;
            Fortitude = fortitude;
        }
    }
}
