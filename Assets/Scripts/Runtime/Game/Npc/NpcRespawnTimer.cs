namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// When a dead NPC comes back. A respawn time of zero or less means it stays dead. Holds one
    /// timestamp; the owner asks it in its server tick.
    /// </summary>
    public struct NpcRespawnTimer
    {
        private float m_RespawnAt;
        private bool m_Pending;

        /// <summary>True while a respawn is scheduled.</summary>
        public bool IsPending => m_Pending;

        /// <summary>Schedules the respawn for a unit that died at <paramref name="now"/>.</summary>
        /// <param name="now">Time of death in seconds.</param>
        /// <param name="respawnSeconds">Respawn time of the spawn; zero or less never respawns.</param>
        public void Start(float now, float respawnSeconds)
        {
            m_Pending = respawnSeconds > 0f;
            m_RespawnAt = now + respawnSeconds;
        }

        /// <summary>Drops a scheduled respawn, e.g. because the unit was revived where it died.</summary>
        public void Cancel()
        {
            m_Pending = false;
        }

        /// <summary>True once the respawn time of a scheduled respawn has passed.</summary>
        /// <param name="now">Current time in seconds.</param>
        public bool IsDue(float now)
        {
            return m_Pending && now >= m_RespawnAt;
        }
    }
}
