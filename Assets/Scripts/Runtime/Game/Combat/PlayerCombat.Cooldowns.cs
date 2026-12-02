using Riftstorm.Game.Spells;
using Unity.Netcode;

namespace Riftstorm.Game.Combat
{
    public sealed partial class PlayerCombat
    {
        // -------------------------------------------------------------------------
        // Cooldown-Spiegelung (Server → Owner)
        // -------------------------------------------------------------------------

        /// <summary>
        /// Server: spiegelt die Timer, die der gerade abgeschlossene Cast gestartet hat
        /// (<see cref="SpellExecutor"/>), an den Owner: Spell-Cooldown, GCD und bei
        /// Auto-Attacks den Swing-Timer. Die Action-Bar zeigt damit den Sweep, und der Owner
        /// fragt den naechsten Auto-Attack erst nach Ablauf des Swing-Timers an.
        /// </summary>
        private void ServerMirrorCooldowns(int spellEntry, SpellTemplate spell)
        {
            bool autoAttack = SpellMechanicRules.IsAutoAttack(spell);
            int cooldownMs = spell.Cooldown > 0 ? spell.Cooldown : 0;
            int gcdMs = !autoAttack && (spell.Attributes & SpellAttributes.Triggered) == 0
                ? CooldownManager.GcdDurationMs
                : 0;
            int swingMs = autoAttack ? ((ICombatUnit)m_Stats).Cooldowns.GetRemainingSwingTimer() : 0;
            if (cooldownMs <= 0 && gcdMs <= 0 && swingMs <= 0)
            {
                return;
            }

            ClientRpcParams ownerOnly = new()
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new ulong[] { OwnerClientId },
                },
            };
            NotifyCooldownStartedClientRpc(spellEntry, cooldownMs, gcdMs, swingMs, ownerOnly);
        }

        /// <summary>
        /// Owner: uebernimmt die vom Server gestarteten Timer in den lokalen
        /// <see cref="CooldownManager"/>. Die Aufrufe ueberschreiben nur, daher ist
        /// Self-Host (Server == Owner) harmlos.
        /// </summary>
        [ClientRpc]
        private void NotifyCooldownStartedClientRpc(
            int spellEntry, int cooldownMs, int gcdMs, int swingMs, ClientRpcParams _ = default)
        {
            if (!IsOwner || m_Stats == null)
            {
                return;
            }
            CooldownManager cd = ((ICombatUnit)m_Stats).Cooldowns;
            if (cd == null)
            {
                return;
            }
            if (cooldownMs > 0)
            {
                cd.StartCooldown(spellEntry, cooldownMs);
            }
            if (gcdMs > 0)
            {
                cd.StartGcd(gcdMs);
            }
            if (swingMs > 0)
            {
                cd.StartSwingTimer(swingMs);
            }
        }
    }
}
