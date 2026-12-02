using Riftstorm.Game.Combat.CombatStates;
using Riftstorm.Game.Input;
using Riftstorm.Game.Spells;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    public sealed partial class PlayerCombat
    {
        // -------------------------------------------------------------------------
        // Bindings (vom Bootstrap aufgerufen)
        // -------------------------------------------------------------------------

        /// <summary>Vom Bootstrap aufgerufen, sobald die Visuals-Komponente konstruiert ist.</summary>
        public void BindVisuals(PlayerCombatVisuals visuals)
        {
            m_Visuals = visuals;
        }

        /// <summary>Vom Bootstrap aufgerufen, sobald der Input-Controller verfügbar ist.</summary>
        public void BindInput(PlayerInputController input)
        {
            // Combat selbst horcht nicht mehr auf den Input — wir merken uns die Referenz
            // nur, weil andere Komponenten ggf. ueber Combat darauf zugreifen.
            m_Input = input;
        }

        // -------------------------------------------------------------------------
        // Auto-Attack: Owner-Input → Server
        // -------------------------------------------------------------------------

        /// <summary>
        /// Spell-Entry des aktiven Auto-Attacks: <see cref="k_RangedAutoAttackSpell"/> im
        /// Ranged-Modus mit ausgeruestetem Bogen, sonst <see cref="k_MeleeAutoAttackSpell"/>.
        /// Der Modus und die Waffen sind repliziert, Owner und Server lesen denselben Wert.
        /// </summary>
        private int AutoAttackSpellEntry =>
            m_RangedModeActive.Value && ResolveRangedWeapon() != null
                ? k_RangedAutoAttackSpell
                : k_MeleeAutoAttackSpell;

        /// <summary>
        /// LoL-Style Auto-Attack-Einstieg fuer den <see cref="MobaCommandController"/>.
        /// Wird per Frame aus dem Follow-Update aufgerufen, sobald der Spieler in
        /// Waffenreichweite zum gelockten Ziel steht. Der Auto-Attack castet den passenden
        /// Basis-Spell (Melee 81 / Ranged 82) ueber die regulaere Spell-Pipeline
        /// (<see cref="ServerBeginSpellCast"/>); sein Takt ist der Swing-Timer
        /// (<see cref="AutoAttackCadence"/>), nicht der globale Cooldown. Der Owner fragt
        /// erst an, wenn sein gespiegelter Swing-Timer abgelaufen ist und weder eine Anfrage
        /// noch ein Cast laeuft; der Server prueft den Timer autoritativ.
        /// </summary>
        public void TryRequestAutoAttack()
        {
            if (!IsSpawned || !IsOwner || m_Stats == null || m_Stats.IsDead)
            {
                return;
            }
            if (m_TargetSelection == null || m_TargetSelection.CurrentTargetId == TargetSelection.NoTarget)
            {
                return;
            }

            float now = Time.unscaledTime;
            CooldownManager cooldowns = ((ICombatUnit)m_Stats).Cooldowns;
            if (m_OwnerPrediction.BlocksAutoAttackRequest(now) || cooldowns.IsOnSwingTimer())
            {
                return;
            }

            m_OwnerPrediction.NotifyAutoAttackRequested(now);
            OwnerPredictCastHold(SpellCatalogLoader.GetTemplateOrNull(AutoAttackSpellEntry));
            RequestAttackServerRpc(m_TargetSelection.CurrentTargetId);
        }

        /// <summary>
        /// Owner: haelt die Bewegungs-Vorhersage ab der Anfrage an, wenn der Cast von
        /// <paramref name="spell"/> den Caster festhaelt. Ohne das wuerde der Owner bis zur
        /// Antwort des Servers weiterlaufen und danach zurueckgesetzt.
        /// </summary>
        private void OwnerPredictCastHold(SpellTemplate spell)
        {
            if (spell != null)
            {
                m_OwnerPrediction.NotifyCastRequested(CastInterruptRules.HoldsCasterInPlace(spell), Time.unscaledTime);
            }
        }

        [ServerRpc]
        private void RequestAttackServerRpc(ulong targetNetworkObjectId, ServerRpcParams rpcParams = default)
        {
            // Ablehnungen (Swing-Timer, Ziel ungueltig, laufender Cast) bleiben still: der
            // Auto-Attack feuert von selbst nach und wuerde sonst Toasts stapeln.
            ServerBeginSpellCast(
                AutoAttackSpellEntry,
                targetNetworkObjectId,
                Vector3.zero,
                hasCastDestination: false,
                rpcParams.Receive.SenderClientId,
                reportFailures: false);
        }

        // -------------------------------------------------------------------------
        // Auto-Attack-Modus-Toggle (Melee <-> Ranged)
        // -------------------------------------------------------------------------

        /// <summary>
        /// Owner-Einstieg zum Umschalten zwischen Melee- und Ranged-Auto-Attack.
        /// Wird von der Toggle-InputAction (Default: Taste 'T') ueber den
        /// <see cref="MobaCommandController"/> aufgerufen. Lokale Sanity-Checks
        /// (Spawn + Owner); der autoritative Wechsel inkl. Gating auf einen
        /// ausgeruesteten Bogen passiert serverseitig in
        /// <see cref="RequestToggleWeaponModeServerRpc"/>.
        /// </summary>
        public void RequestToggleWeaponMode()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }
            RequestToggleWeaponModeServerRpc();
        }

        [ServerRpc]
        private void RequestToggleWeaponModeServerRpc(ServerRpcParams _ = default)
        {
            // Auto-Verhalten: nur umschalten, wenn tatsaechlich eine Ranged-Waffe
            // ausgeruestet ist. Ohne Bogen bleibt der Modus zwingend Melee
            // ("sonst immer die vorhandene Waffe"), der Toggle ist dann ein No-Op.
            if (ResolveRangedWeapon() == null)
            {
                if (m_RangedModeActive.Value)
                {
                    m_RangedModeActive.Value = false;
                }
                return;
            }
            m_RangedModeActive.Value = !m_RangedModeActive.Value;
        }

        // -------------------------------------------------------------------------
        // Helpers
        // -------------------------------------------------------------------------

        private void FaceCurrentTarget()
        {
            if (m_TargetSelection == null || !m_TargetSelection.TryGetCurrentTarget(out NetworkObject no, out _))
            {
                return;
            }
            Vector3 to = no.transform.position - transform.position;
            to.z = 0f;
            if (to.sqrMagnitude < 0.0001f)
            {
                return;
            }
            m_FacingDirection = to.normalized;
        }

        /// <summary>
        /// True, wenn <paramref name="state"/> aktuell der aktive State ist.
        /// Wird vom Casting-State benutzt, um Stale-Transitions zu vermeiden.
        /// </summary>
        internal bool IsCurrentState(PlayerCombatState state)
        {
            return m_CurrentState == state;
        }
    }
}
