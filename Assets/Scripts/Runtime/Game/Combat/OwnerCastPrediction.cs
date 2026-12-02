namespace Riftstorm.Game.Combat
{
    /// <summary>
    /// Owner-seitige Vorhersage des eigenen Cast-Zustands zwischen Anfrage und Antwort des
    /// Servers. Haelt die Bewegungs-Vorhersage an, solange ein Cast den Caster festhaelt, und
    /// verhindert, dass der Auto-Attack pro Frame neu angefragt wird. Reine Zeitlogik ohne
    /// Netzwerk; der Server bleibt autoritativ.
    /// </summary>
    public struct OwnerCastPrediction
    {
        /// <summary>
        /// Sekunden, die eine unbestaetigte Anfrage gilt. Lehnt der Server still ab, kommt keine
        /// Antwort; danach gibt die Vorhersage Bewegung und Auto-Attack wieder frei.
        /// </summary>
        public const float UnconfirmedWindowSeconds = 0.5f;

        private float m_HoldUntil;
        private float m_AutoAttackBlockedUntil;

        /// <summary>True, solange der Owner seine Bewegung nicht vorhersagen darf.</summary>
        public bool HoldsMovement(float now) => now < m_HoldUntil;

        /// <summary>True, solange eine Auto-Attack-Anfrage unterwegs ist oder ein Cast laeuft.</summary>
        public bool BlocksAutoAttackRequest(float now) => now < m_AutoAttackBlockedUntil;

        /// <summary>Der Owner hat einen Auto-Attack angefragt.</summary>
        public void NotifyAutoAttackRequested(float now)
        {
            m_AutoAttackBlockedUntil = now + UnconfirmedWindowSeconds;
        }

        /// <summary>Der Owner hat einen Cast angefragt.</summary>
        /// <param name="holdsCasterInPlace">True, wenn der Spell den Caster waehrend des Casts festhaelt.</param>
        /// <param name="now">Aktuelle Zeit in Sekunden.</param>
        public void NotifyCastRequested(bool holdsCasterInPlace, float now)
        {
            if (holdsCasterInPlace)
            {
                m_HoldUntil = now + UnconfirmedWindowSeconds;
            }
        }

        /// <summary>Der Server hat den Cast begonnen.</summary>
        /// <param name="holdsCasterInPlace">True, wenn der Spell den Caster waehrend des Casts festhaelt.</param>
        /// <param name="castSeconds">Cast-Zeit in Sekunden; 0 fuer Instant-Casts.</param>
        /// <param name="now">Aktuelle Zeit in Sekunden.</param>
        public void NotifyCastStarted(bool holdsCasterInPlace, float castSeconds, float now)
        {
            bool running = castSeconds > 0f;
            m_HoldUntil = holdsCasterInPlace && running ? now + castSeconds : 0f;
            if (running)
            {
                m_AutoAttackBlockedUntil = now + castSeconds + UnconfirmedWindowSeconds;
            }
        }

        /// <summary>Der Server hat den Cast beendet (abgeschlossen oder abgebrochen).</summary>
        public void NotifyCastEnded()
        {
            m_HoldUntil = 0f;
            m_AutoAttackBlockedUntil = 0f;
        }

        /// <summary>Der Server hat die Cast-Anfrage abgelehnt.</summary>
        public void NotifyCastFailed()
        {
            m_HoldUntil = 0f;
        }
    }
}
