using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Combat
{
    /// <summary>
    /// Zeitfenster des Kampf-Zustands eines Spielers: jede Kampfhandlung haelt ihn
    /// <see cref="CombatDurationSeconds"/> lang im Kampf. Reiner Wert ohne Unity-Zeit,
    /// der Aufrufer reicht die Server-Zeit herein.
    /// </summary>
    public struct CombatStateTimer
    {
        /// <summary>Sekunden, die eine Einheit nach der letzten Kampfhandlung im Kampf bleibt.</summary>
        public static float CombatDurationSeconds => CombatTuning.Current.CombatStateDurationSeconds;

        private float m_ExpiresAt;
        private bool m_Started;

        /// <summary>Verlaengert den Kampf-Zustand ab <paramref name="now"/> um die volle Dauer.</summary>
        /// <param name="now">Aktuelle Server-Zeit in Sekunden.</param>
        public void Touch(float now)
        {
            m_ExpiresAt = now + CombatDurationSeconds;
            m_Started = true;
        }

        /// <summary>True, solange die letzte Kampfhandlung weniger als die Kampfdauer zurueckliegt.</summary>
        /// <param name="now">Aktuelle Server-Zeit in Sekunden.</param>
        public readonly bool IsActive(float now) => m_Started && now < m_ExpiresAt;

        /// <summary>Beendet den Kampf-Zustand sofort (Tod).</summary>
        public void Reset() => m_Started = false;
    }
}
