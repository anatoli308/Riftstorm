using System.Collections.Generic;
using Riftstorm.Game.Combat;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Ziel-Listen fuer die Effekt-Schleife des <see cref="SpellExecutor"/>, eine pro
    /// Verschachtelungstiefe. Ein Effekt, der sofort einen weiteren Spell ausfuehrt
    /// (<see cref="SpellEffect.TriggerSpell"/>), bekommt damit eine eigene Liste und laesst die der
    /// aeusseren Schleife unberuehrt. Die Listen leben fuer die Dauer des Prozesses; der
    /// Server-Tick ist single-threaded.
    /// </summary>
    public static class SpellTargetBuffers
    {
        /// <summary>Tiefste erlaubte Verschachtelung von Spell-Ausfuehrungen (aeusserer Spell = 1).</summary>
        public const int MaxDepth = 4;

        private const int InitialCapacity = 16;

        private static readonly List<ICombatUnit>[] s_Buffers = new List<ICombatUnit>[MaxDepth];
        private static int s_Depth;

        /// <summary>Aktuelle Verschachtelungstiefe; 0 ausserhalb jeder Ausfuehrung.</summary>
        public static int Depth => s_Depth;

        /// <summary>
        /// Leiht die leere Liste der naechsten Tiefe. Liefert <c>false</c> und meldet einen
        /// Fehler, wenn <see cref="MaxDepth"/> erreicht ist (Spells, die sich gegenseitig
        /// ausloesen). Jeder Erfolg braucht genau ein <see cref="Release"/>.
        /// </summary>
        /// <param name="spellEntry">Spell, dessen Effekte laufen sollen; nur fuer die Meldung.</param>
        /// <param name="buffer">Die geliehene Liste.</param>
        public static bool TryRent(int spellEntry, out List<ICombatUnit> buffer)
        {
            if (s_Depth >= MaxDepth)
            {
                Debug.LogError(
                    $"[SpellTargetBuffers] Spell {spellEntry} nicht ausgefuehrt: Verschachtelungstiefe {MaxDepth} erreicht.");
                buffer = null;
                return false;
            }
            buffer = s_Buffers[s_Depth] ??= new List<ICombatUnit>(InitialCapacity);
            buffer.Clear();
            s_Depth++;
            return true;
        }

        /// <summary>Gibt die zuletzt geliehene Liste zurueck und leert sie.</summary>
        public static void Release()
        {
            if (s_Depth <= 0) { return; }
            s_Depth--;
            s_Buffers[s_Depth]?.Clear();
        }
    }
}
