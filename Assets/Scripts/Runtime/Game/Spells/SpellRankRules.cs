using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Rang eines Spells (Formel-Token <c>splvl</c>). Ein frisch gelernter Spell hat Rang 1:
    /// Kidney Shot <c>195+(splvl*5)</c> steht im Tooltip als 200 %, Mark Target <c>9+splvl</c> als 10 %.
    /// </summary>
    public static class SpellRankRules
    {
        /// <summary>Rang eines gelernten Spells ohne Steigerung; auch der Rang aller NPC-Spells.</summary>
        public const int DefaultRank = 1;

        /// <summary>Hoechster Rang der Vorlage.</summary>
        public const int MaxRank = 10;

        /// <summary>Begrenzt <paramref name="rank"/> auf <see cref="DefaultRank"/>..<see cref="MaxRank"/>.</summary>
        public static int Clamp(int rank) => Mathf.Clamp(rank, DefaultRank, MaxRank);
    }
}
