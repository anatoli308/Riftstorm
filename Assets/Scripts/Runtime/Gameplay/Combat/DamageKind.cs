namespace Riftstorm.Gameplay.Combat
{
    /// <summary>Art eines Treffers; entscheidet, welche Proc-Ereignisse der Angreifer erhaelt.</summary>
    public enum DamageKind : byte
    {
        /// <summary>Ohne Angabe: Dornen, Mana Burn, Umgebung, periodische Ticks.</summary>
        Unspecified = 0,

        /// <summary>Treffer mit der Nahkampfwaffe (Auto-Attack, Waffen-Faehigkeit).</summary>
        Melee = 1,

        /// <summary>Treffer mit der Fernkampfwaffe.</summary>
        Ranged = 2,

        /// <summary>Direkter Zauberschaden (SchoolDamage).</summary>
        Spell = 3,
    }
}
