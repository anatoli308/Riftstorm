using System;
using Riftstorm.Game.Spells;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    public sealed partial class PlayerCombat
    {
        private Func<int, bool> m_KnownSpellCheck;

        /// <summary>
        /// Legt fest, welche Spells dieser Spieler gelernt hat (Progression). Ohne Pruefung ist
        /// jeder Spell erlaubt. Der Server lehnt damit Cast-Anfragen des Owners fuer nicht
        /// gelernte Spells ab; server-interne Casts (Auto-Attack) bleiben davon unberuehrt.
        /// </summary>
        /// <param name="isKnown">Liefert, ob ein Spell-Entry gelernt ist, oder <c>null</c> fuer keine Pruefung.</param>
        public void SetKnownSpellCheck(Func<int, bool> isKnown)
        {
            m_KnownSpellCheck = isKnown;
        }

        /// <summary>Server: prueft eine Cast-Anfrage des Owners gegen die gelernten Spells und leitet sie ein.</summary>
        private void ServerHandleCastRequest(
            int spellEntry,
            ulong targetNetworkObjectId,
            Vector3 castDestination,
            bool hasCastDestination,
            ulong senderClientId)
        {
            if (m_KnownSpellCheck != null && !m_KnownSpellCheck(spellEntry))
            {
                ServerNotifyCastFailed(senderClientId, CastResult.SpellNotLearned, spellEntry);
                return;
            }
            ServerBeginSpellCast(spellEntry, targetNetworkObjectId, castDestination, hasCastDestination, senderClientId, reportFailures: true);
        }
    }
}
