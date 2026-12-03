using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using Riftstorm.Game.Spells.Projectiles;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    public sealed partial class NpcController
    {
        // Kandidaten fuer die Zielwahl eines Slots; der Server-Tick ist single-threaded.
        private static readonly List<ICombatUnit> s_SpellCandidates = new(16);

        private static readonly Func<int, int> s_RandomIndex = count => UnityEngine.Random.Range(0, count);

        // Slot, dessen Cast gerade validiert oder aufgeloest wird; ausserhalb davon gilt der Grundangriff.
        private int m_ResolvingSlotIndex = k_NoSpellSlot;

        /// <summary>
        /// Server: True, wenn <paramref name="spellEntry"/> gerade als Fern-Grundangriff dieses NPCs
        /// geprueft oder gewirkt wird. Der Grundangriff kostet kein Mana; derselbe Spell in einem
        /// Spell-Slot kostet es.
        /// </summary>
        /// <param name="spellEntry">Entry des Spells.</param>
        internal bool ServerIsBasicAttackCast(int spellEntry)
        {
            return m_ResolvingSlotIndex == k_NoSpellSlot
                && m_Ranged.Spell != null
                && m_Ranged.Spell.Entry == spellEntry;
        }

        /// <summary>
        /// Laesst den <see cref="NpcSpellSchedule"/> wuerfeln und startet den Spell des Slots, der
        /// zuenden will. Solange der NPC-GCD laeuft, wird nicht gewuerfelt; ein Slot, dessen Cast
        /// nicht startet, hat sein Intervall trotzdem verbraucht.
        /// </summary>
        /// <param name="now">Aktuelle Zeit in Sekunden.</param>
        private void TryCastScheduledSlot(float now)
        {
            if (m_Template == null || now < m_GcdReadyAt)
            {
                return;
            }
            int slotIndex = m_SpellSchedule.NextSlotToCast(now);
            if (slotIndex < 0)
            {
                return;
            }
            NpcSpellSlotData slot = m_Template.SpellSlots[slotIndex];
            if (!SpellCatalogLoader.TryGetTemplate(slot.Id, out SpellTemplate spell) || spell == null)
            {
                return;
            }
            UnitStats target = PickSlotTarget(slot.TargetType, spell);
            if (target != null)
            {
                BeginCast(spell, target, slotIndex);
            }
        }

        /// <summary>
        /// Waehlt das Ziel eines Slots nach seinem <see cref="NpcSpellTargetType"/>. Die Regeln
        /// stehen in <see cref="NpcSpellTargeting"/>; hier werden nur die Kandidaten gesammelt.
        /// </summary>
        /// <returns>Das Ziel oder <c>null</c>, wenn der Slot jetzt nicht casten soll.</returns>
        private UnitStats PickSlotTarget(NpcSpellTargetType configured, SpellTemplate spell)
        {
            bool canFriendly = SpellUtils.CanTargetFriendly(spell);
            bool canHostile = SpellUtils.CanTargetHostile(spell);
            float rangeCells = NpcSpellTargeting.RangeCells(spell, m_Stats);
            Vector3 origin = transform.position;
            ICombatUnit self = m_Stats;
            ICombatUnit picked;
            switch (NpcSpellTargeting.Effective(configured, canFriendly, canHostile))
            {
                case NpcSpellTargetType.Victim:
                    picked = m_CurrentTarget;
                    break;
                case NpcSpellTargetType.RandomHated:
                    CollectHatedUnits(s_SpellCandidates);
                    picked = NpcSpellTargeting.PickRandom(s_SpellCandidates, origin, rangeCells, s_RandomIndex);
                    break;
                case NpcSpellTargetType.RandomFriendly:
                    NpcThreatDirectory.CollectLivingOfFaction(self.FactionId, s_SpellCandidates);
                    picked = NpcSpellTargeting.PickRandom(s_SpellCandidates, origin, rangeCells, s_RandomIndex);
                    break;
                case NpcSpellTargetType.MissingMostHpFriendly:
                    NpcThreatDirectory.CollectLivingOfFaction(self.FactionId, s_SpellCandidates);
                    picked = NpcSpellTargeting.PickMostInjured(s_SpellCandidates, origin, rangeCells);
                    break;
                default:
                    picked = NpcSpellTargeting.PickDefault(self, m_CurrentTarget, canFriendly && !canHostile,
                        SpellUtils.IsHealSpell(spell));
                    break;
            }
            s_SpellCandidates.Clear();
            return picked as UnitStats;
        }

        /// <summary>Sammelt die lebenden Einheiten der Threat-Tabelle.</summary>
        private void CollectHatedUnits(List<ICombatUnit> destination)
        {
            destination.Clear();
            m_Threat.CopyUnitIds(m_ThreatUnitIdsBuffer);
            for (int i = 0; i < m_ThreatUnitIdsBuffer.Count; i++)
            {
                if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(m_ThreatUnitIdsBuffer[i], out NetworkObject hated)
                    && hated != null
                    && hated.TryGetComponent(out UnitStats unit)
                    && !unit.IsDead)
                {
                    destination.Add(unit);
                }
            }
            m_ThreatUnitIdsBuffer.Clear();
        }

        /// <summary>
        /// Startet einen NPC-Spell auf <paramref name="target"/> analog zu
        /// <see cref="PlayerCombat"/>: validieren, Cast-Pose zeigen, dann je nach Cast-Zeit
        /// halten (NPC steht still, Aufloesung in <see cref="TickActiveCast"/>) oder sofort
        /// aufloesen. Ein Cast, der die Validierung nicht besteht, startet nicht.
        /// </summary>
        /// <param name="spell">Zu castender Spell.</param>
        /// <param name="target">Aufgeloestes Ziel; kann der NPC selbst sein.</param>
        /// <param name="slotIndex">Slot des Spells oder <see cref="k_NoSpellSlot"/> fuer den Grundangriff.</param>
        private void BeginCast(SpellTemplate spell, UnitStats target, int slotIndex)
        {
            m_ResolvingSlotIndex = slotIndex;
            CastResult validation = SpellCaster.Validate(m_Stats, spell, target);
            m_ResolvingSlotIndex = k_NoSpellSlot;
            if (validation != CastResult.Success)
            {
                return;
            }
            m_Stats.ServerNotifyCastStarted(spell);
            FaceTargetForCast(target);
            m_AttackLockUntil = Time.time + NpcTuning.Current.CastPoseAttackLockSeconds;
            PlayCastClientRpc(spell.Entry);

            int castTimeMs = SpellTimings.CastTimeMs(spell, m_Stats);
            if (castTimeMs <= 0)
            {
                CompleteCast(spell, target, slotIndex);
                return;
            }

            float castSeconds = castTimeMs / 1000f;
            m_CastInProgress = true;
            m_CastSlotIndex = slotIndex;
            m_CastSpellId = spell.Entry;
            m_CastTarget = target;
            m_CastEndsAt = Time.time + castSeconds;
            // Der kurze Anlauf eines Schusses oder Wurfs bekommt keine Cast-Bar.
            if (!SpellMechanicRules.IsAutoAttack(spell))
            {
                ShowCastBarClientRpc(spell.Entry, castSeconds);
            }
        }

        /// <summary>
        /// Loest einen Spell ueber die Spell-Pipeline auf (Ressourcen, Projektil, Effekte) und
        /// setzt danach Slot-Cooldown und NPC-GCD. Ein Skillshot fliegt auf die Position des
        /// Ziels zu. Scheitert die Aufloesung, sperrt der GCD den naechsten Versuch.
        /// </summary>
        private void CompleteCast(SpellTemplate spell, UnitStats target, int slotIndex)
        {
            float now = Time.time;
            bool selfCast = ReferenceEquals(target, m_Stats);
            CastDestination destination = spell.IsSkillshot && !selfCast
                ? CastDestination.At(target.transform.position)
                : CastDestination.None;
            m_ResolvingSlotIndex = slotIndex;
            SpellExecutionResult result;
            try
            {
                result = SpellExecutor.Execute(m_Stats, spell, target, destination);
            }
            finally
            {
                m_ResolvingSlotIndex = k_NoSpellSlot;
            }
            if (result.Result != CastResult.Success)
            {
                m_GcdReadyAt = now + NpcTuning.Current.GlobalCooldownSeconds;
                return;
            }

            // Der Grundangriff folgt seinem eigenen Takt, nur Slot-Spells teilen sich den GCD.
            if (slotIndex != k_NoSpellSlot)
            {
                m_SpellSchedule.StartCooldown(slotIndex, now, spell.Cooldown / 1000f);
                m_GcdReadyAt = now + NpcTuning.Current.GlobalCooldownSeconds;
            }
            ServerFanSpellVisual(spell.Entry, spell, target);
        }

        /// <summary>
        /// Tickt einen aktiven Cast-Time-Spell: haelt das Facing auf das Ziel,
        /// bricht bei verlorenem/totem Ziel ab und loest den Spell nach Ablauf
        /// der Cast-Time auf. Wird nur aus <see cref="UpdateCombat"/> gerufen,
        /// solange <see cref="m_CastInProgress"/> gesetzt ist.
        /// </summary>
        private void TickActiveCast()
        {
            if (!IsValidTarget(m_CastTarget))
            {
                CancelActiveCast();
                return;
            }

            FaceTargetForCast(m_CastTarget);
            if (Time.time < m_CastEndsAt)
            {
                return;
            }

            // State VOR dem Execute zuruecksetzen (kein Re-Entry).
            int slotIndex = m_CastSlotIndex;
            UnitStats target = m_CastTarget;
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(m_CastSpellId);
            CancelActiveCast();
            if (spell != null)
            {
                CompleteCast(spell, target, slotIndex);
            }
        }

        /// <summary>
        /// Beendet den aktiven Cast, gleich aus welchem Grund (Abschluss, Ziel verloren, Stun,
        /// Interrupt, Evade, Tod, Respawn): raeumt den Server-State ab und blendet die Cast-Bar
        /// auf den Clients aus. Ohne laufenden Cast ein No-Op.
        /// </summary>
        private void CancelActiveCast()
        {
            if (!m_CastInProgress)
            {
                return;
            }
            ClearActiveCastState();
            if (IsSpawned)
            {
                HideCastBarClientRpc();
            }
        }

        /// <summary>
        /// Bricht einen laufenden Cast von au&#223;en ab (z. B. durch einen
        /// Spieler-Interrupt-Effekt). L&#228;uft server-autoritativ &#252;ber
        /// <see cref="UnitStats"/>. Liefert <c>true</c>,
        /// wenn tats&#228;chlich ein aktiver Cast abgebrochen wurde &#8212; ein
        /// abgebrochener Cast feuert weder Spell-Effekt noch GCD.
        /// </summary>
        /// <returns><c>true</c>, wenn ein laufender Cast unterbrochen wurde.</returns>
        public bool ServerInterruptCast()
        {
            if (!IsServer || !m_CastInProgress)
            {
                return false;
            }
            CancelActiveCast();
            return true;
        }

        /// <summary>Server: Spell des laufenden Cast-Time-Casts oder <c>null</c>.</summary>
        internal SpellTemplate ServerCurrentCastSpell =>
            m_CastInProgress ? SpellCatalogLoader.GetTemplateOrNull(m_CastSpellId) : null;

        /// <summary>Setzt alle Cast-Tracking-Felder zurueck.</summary>
        private void ClearActiveCastState()
        {
            m_CastInProgress = false;
            m_CastEndsAt = 0f;
            m_CastSpellId = 0;
            m_CastSlotIndex = k_NoSpellSlot;
            m_CastTarget = null;
        }

        /// <summary>
        /// Richtet die server-seitige Wunsch-Blickrichtung auf das Cast-Ziel aus
        /// (XY), damit Sprite und gerichtete VFX zum Ziel zeigen.
        /// </summary>
        private void FaceTargetForCast(UnitStats target)
        {
            if (target == null)
            {
                return;
            }
            Vector3 toTarget = target.transform.position - transform.position;
            toTarget.z = 0f;
            if (toTarget.sqrMagnitude > 0.0001f)
            {
                m_ServerFacingVec = toTarget;
            }
        }

        /// <summary>
        /// Server: zeigt allen Peers das Visual eines Spells, den ein Proc dieses NPCs gewirkt hat
        /// (<see cref="ProcEngine"/>), auf demselben Weg wie die Visuals seiner Casts.
        /// </summary>
        /// <param name="spell">Der gewirkte Spell.</param>
        /// <param name="target">Ziel des Spells; <c>null</c> = der NPC selbst.</param>
        public void ServerShowTriggeredSpell(SpellTemplate spell, UnitStats target)
        {
            if (spell != null)
            {
                ServerFanSpellVisual(spell.Entry, spell, target != null ? target : m_Stats);
            }
        }

        /// <summary>
        /// Server-seitiger Fan-Out des Spell-Visuals nach erfolgreichem
        /// <see cref="SpellExecutor.Execute(ICombatUnit,SpellTemplate,ICombatUnit,CastDestination)"/>.
        /// Berechnet Source-/Target-<c>NetworkObjectId</c> und &#8212; fuer
        /// Skillshots &#8212; den Flug-Endpunkt in Richtung des Ziels (dieselbe Richtung
        /// wie das Server-Projektil) und ruft <see cref="PlaySpellVisualClientRpc"/>
        /// auf allen Peers (inkl. Host). NPCs casten ausschliesslich auf Unit-Ziele,
        /// daher gibt es keinen stationaeren Ground-AoE-Punkt.
        /// </summary>
        /// <param name="spellEntry">Katalog-ID des gecasteten Spells.</param>
        /// <param name="spell">Aufgeloestes Spell-Template (fuer Skillshot/Range).</param>
        /// <param name="castTarget">Aufgeloestes Cast-Ziel (kann der NPC selbst sein).</param>
        private void ServerFanSpellVisual(int spellEntry, SpellTemplate spell, UnitStats castTarget)
        {
            if (!IsServer || spell == null || m_Stats == null)
            {
                return;
            }

            ulong sourceNetId = NetworkObject != null ? NetworkObject.NetworkObjectId : 0UL;
            bool selfCast = ReferenceEquals(castTarget, m_Stats);
            ulong targetNetId = (!selfCast && castTarget != null) ? castTarget.NetworkObjectId : 0UL;

            Vector3 groundPoint = Vector3.zero;
            bool hasGroundPoint = false;
            if (spell.IsSkillshot)
            {
                Vector3 origin = m_Stats.transform.position;
                Vector3 dir = castTarget != null && !selfCast
                    ? castTarget.transform.position - origin
                    : m_ServerFacingVec;
                dir.z = 0f;
                if (dir.sqrMagnitude < 0.0001f) { dir = m_ServerFacingVec; dir.z = 0f; }
                if (dir.sqrMagnitude < 0.0001f) { dir = Vector3.down; }
                groundPoint = ServerProjectile.SkillshotEndPoint(origin, dir, spell, m_Stats);
                hasGroundPoint = true;
            }

            PlaySpellVisualClientRpc(spellEntry, sourceNetId, targetNetId, groundPoint, hasGroundPoint, 0);
        }
    }
}
