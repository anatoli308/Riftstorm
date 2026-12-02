using System;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Data of one placed NPC that its template does not carry (row of <c>maps/npc_spawns.json</c>).
    /// The map importer writes it onto the placed instance; the defaults describe an NPC that was
    /// placed by hand.
    /// </summary>
    [Serializable]
    public sealed class NpcSpawnSettings
    {
        [Tooltip("Seconds after its death until the NPC reappears at its home. 0 or less: it does not respawn.")]
        [SerializeField] private float m_RespawnSeconds;

        [Tooltip("Distance in map cells the idle NPC wanders around its home. 0: it stands still.")]
        [SerializeField, Min(0f)] private float m_WanderCells;

        [Tooltip("The NPC calls idle allies nearby when it enters combat and answers their calls.")]
        [SerializeField] private bool m_CallForHelp = true;

        /// <summary>Seconds after its death until the NPC reappears at its home; zero or less never.</summary>
        public float RespawnSeconds => m_RespawnSeconds;

        /// <summary>Distance in map cells the idle NPC wanders around its home; zero stands still.</summary>
        public float WanderCells => m_WanderCells;

        /// <summary>Whether the NPC calls idle allies when it enters combat and answers their calls.</summary>
        public bool CallForHelp => m_CallForHelp;
    }
}
