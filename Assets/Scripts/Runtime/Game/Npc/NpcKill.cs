using System.Collections.Generic;
using Riftstorm.Game.Combat;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Server-seitige Daten eines NPC-Todes: wer starb, wer den toedlichen Treffer
    /// setzte und welche Spieler beteiligt waren.
    /// </summary>
    public readonly struct NpcKill
    {
        /// <summary>
        /// Gestorbener NPC. Liefert Template (<see cref="NpcController.Template"/>),
        /// Level, Rang (<see cref="NpcController.IsElite"/>/<see cref="NpcController.IsBoss"/>)
        /// und Position.
        /// </summary>
        public NpcController Npc { get; }

        /// <summary>Einheit mit dem toedlichen Treffer; <c>null</c> bei Schaden ohne Quelle.</summary>
        public ICombatUnit Killer { get; }

        /// <summary>
        /// Spieler, die beim Tod Threat auf dem NPC hatten, plus ein toetender Spieler.
        /// Jeder Spieler genau einmal; die Liste gehoert dem Empfaenger.
        /// </summary>
        public IReadOnlyList<ICombatUnit> Participants { get; }

        /// <summary>Erzeugt die Kill-Daten.</summary>
        /// <param name="npc">Gestorbener NPC.</param>
        /// <param name="killer">Einheit mit dem toedlichen Treffer oder <c>null</c>.</param>
        /// <param name="participants">Beteiligte Spieler.</param>
        public NpcKill(NpcController npc, ICombatUnit killer, IReadOnlyList<ICombatUnit> participants)
        {
            Npc = npc;
            Killer = killer;
            Participants = participants;
        }
    }
}
