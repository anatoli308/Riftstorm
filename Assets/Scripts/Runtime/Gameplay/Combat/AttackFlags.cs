using System;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Einschraenkungen eines einzelnen Angriffs fuer Trefferwurf und Minderung.
    /// Der Aufrufer leitet sie aus den Spell-Attributen ab (z. B. Aimed Shot:
    /// nicht ausweich-, parier- oder blockbar), damit die Formel-Schicht das
    /// Spell-Enum der Game-Assembly nicht kennen muss.
    /// </summary>
    [Flags]
    public enum AttackFlags
    {
        /// <summary>Keine Einschraenkung.</summary>
        None = 0,
        /// <summary>Der Angriff kann nicht kritisch treffen.</summary>
        CantCrit = 1 << 0,
        /// <summary>Der Angriff kann nicht verfehlen.</summary>
        CantMiss = 1 << 1,
        /// <summary>Das Ziel kann nicht ausweichen.</summary>
        CantDodge = 1 << 2,
        /// <summary>Das Ziel kann nicht parieren.</summary>
        CantParry = 1 << 3,
        /// <summary>Das Ziel kann nicht blocken.</summary>
        CantBlock = 1 << 4,
        /// <summary>Ruestung mindert den Schaden nicht.</summary>
        IgnoreArmor = 1 << 5,
        /// <summary>Die Schul-Resistenz des Ziels zaehlt weder fuer Resist-Chance noch fuer Reduktion.</summary>
        IgnoreResistances = 1 << 6,
    }
}
