using System;
using System.Collections.Generic;
using Riftstorm.Game.Movement;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    public sealed partial class UnitStats
    {
        private AuraSnapshot[] m_ClientAuras = Array.Empty<AuraSnapshot>();

        // Bits des Zustands-Bytes einer Aura im Snapshot.
        private const byte k_AuraStatePositive = 1 << 0;
        private const byte k_AuraStateHiddenInBar = 1 << 1;

        /// <summary>
        /// Aktuelle Aura-Snapshots wie sie der Server zuletzt gebroadcastet hat.
        /// Auf dem Server identisch mit dem Server-State. Niemals <c>null</c>.
        /// </summary>
        public IReadOnlyList<AuraSnapshot> ClientAuras => m_ClientAuras;

        /// <summary>
        /// Feuert auf jedem Peer, sobald ein neuer Aura-Snapshot eintrifft.
        /// HUD-Komponenten (BuffBar, DebuffBar) bauen ihre Icon-Liste hierauf
        /// auf, ohne pollen zu muessen.
        /// </summary>
        public event Action ClientAurasChanged;

        /// <summary>
        /// Server-Hook auf <see cref="AuraManager.OnChanged"/>. Baut einen
        /// kompakten Snapshot der aktuellen Aura-Liste und sendet ihn an alle
        /// Clients (Observer). <see cref="AuraFlags.Hidden"/>-Auren fehlen darin; passive Auren
        /// (<see cref="AuraFlags.Passive"/>) sind enthalten, weil Clients ihre Werte aus dem Snapshot
        /// berechnen, tragen aber <see cref="AuraSnapshot.IsHiddenInBar"/> und damit kein UI-Icon.
        /// </summary>
        private void ServerOnAurasChanged()
        {
            if (!IsServer || !IsSpawned)
            {
                return;
            }
            ServerSendAuraSnapshot(default);

            // CC-Flags + Move-Speed-Multiplier ebenfalls aus dem AuraManager spiegeln.
            // Wird ueber NetworkVariables (Everyone-Read) automatisch zu allen Peers
            // repliziert &#8212; <see cref="Movement.PlayerMovement"/> liest beide Werte
            // sowohl auf dem Owner (fuer Prediction) als auch auf dem Server.
            byte ccFlags = 0;
            if (m_Auras.IsImmobilized) { ccFlags |= k_CcFlagImmobilized; }
            if (m_Auras.IsSilenced)    { ccFlags |= k_CcFlagSilenced; }
            if (m_Auras.IsStealthed)   { ccFlags |= k_CcFlagStealthed; }
            m_CcFlags.Value = ccFlags;
            ServerApplyMechanicChanges();

            m_Auras.ClearDirty();

            // Aura-Aenderung kann das MaxHp-Cap und das Lauftempo verschoben haben (z. B.
            // Blessing of Health = ModifyStat auf StatId.Health). ServerOnStatsChanged
            // veroeffentlicht beides neu, klammert CurrentHp und refeuert HpChanged.
            ServerOnStatsChanged();
        }

        /// <summary>Server: Anzahl der Auren, die Clients erhalten (ohne Hidden).</summary>
        private int ServerCountVisibleAuras()
        {
            IReadOnlyList<Aura> all = m_Auras.All;
            int count = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if ((all[i].Flags & AuraFlags.Hidden) == 0) { count++; }
            }
            return count;
        }

        /// <summary>
        /// Server: baut den Snapshot der sichtbaren Auren und sendet ihn an die
        /// Empfaenger aus <paramref name="target"/> (<c>default</c> = alle Observer).
        /// </summary>
        private void ServerSendAuraSnapshot(ClientRpcParams target)
        {
            IReadOnlyList<Aura> all = m_Auras.All;
            int count = ServerCountVisibleAuras();

            int[] entries = new int[count];
            byte[] stacks = new byte[count];
            byte[] positive = new byte[count];
            int[] remainingMs = new int[count];
            int[] maxDurationMs = new int[count];
            ulong[] casterIds = new ulong[count];
            byte[] effectSlotMasks = new byte[count];
            // Betraege der aktiven Slots aller Auren hintereinander, je Aura in aufsteigender Slot-Reihenfolge.
            int[] effectValues = new int[ServerCountVisibleAuraEffects()];

            int w = 0;
            int valueIndex = 0;
            for (int i = 0; i < all.Count; i++)
            {
                Aura a = all[i];
                if ((a.Flags & AuraFlags.Hidden) != 0) { continue; }
                entries[w] = a.SourceSpellEntry;
                stacks[w] = (byte)Mathf.Clamp(a.Stacks, 0, 255);
                positive[w] = (byte)((a.IsPositive ? k_AuraStatePositive : 0)
                    | ((a.Flags & AuraFlags.Passive) != 0 ? k_AuraStateHiddenInBar : 0));
                remainingMs[w] = a.RemainingMs;
                maxDurationMs[w] = a.MaxDurationMs;
                casterIds[w] = a.CasterGuid;
                effectSlotMasks[w] = (byte)a.EffectSlotMask;
                for (int slot = 1; slot <= Aura.MaxMaskedSlot; slot++)
                {
                    AuraEffect effect = a.FindEffect(slot);
                    if (effect != null)
                    {
                        effectValues[valueIndex++] = (int)Math.Clamp(effect.BaseValue, int.MinValue, int.MaxValue);
                    }
                }
                w++;
            }

            BroadcastAurasClientRpc(
                entries, stacks, positive, remainingMs, maxDurationMs, casterIds, effectSlotMasks, effectValues, target);
        }

        /// <summary>Server: Anzahl der Effekt-Slots (1..<see cref="Aura.MaxMaskedSlot"/>) aller Auren, die Clients erhalten.</summary>
        private int ServerCountVisibleAuraEffects()
        {
            IReadOnlyList<Aura> all = m_Auras.All;
            int count = 0;
            for (int i = 0; i < all.Count; i++)
            {
                Aura a = all[i];
                if ((a.Flags & AuraFlags.Hidden) != 0) { continue; }
                for (int e = 0; e < a.Effects.Count; e++)
                {
                    if (Aura.SlotBit(a.Effects[e].Slot) != 0) { count++; }
                }
            }
            return count;
        }

        /// <summary>
        /// Client &#8594; Server: fordert den aktuellen Aura-Snapshot an. Snapshots gehen
        /// sonst nur bei Aenderungen raus; ein Client, dem die Einheit erst spaeter
        /// gespawnt wird (Late-Join, NPC kommt in Sichtweite), saehe bestehende Auren nie.
        /// </summary>
        [ServerRpc(RequireOwnership = false)]
        private void RequestAuraSnapshotServerRpc(ServerRpcParams rpcParams = default)
        {
            if (ServerCountVisibleAuras() == 0)
            {
                return;
            }
            ClientRpcParams senderOnly = new()
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new ulong[] { rpcParams.Receive.SenderClientId },
                },
            };
            ServerSendAuraSnapshot(senderOnly);
        }

        /// <summary>Client: verwirft den Snapshot einer lokal despawnten Einheit, damit er beim naechsten Spawn nicht veraltet gilt.</summary>
        private void ClientClearAuras()
        {
            if (m_ClientAuras.Length == 0)
            {
                return;
            }
            m_ClientAuras = Array.Empty<AuraSnapshot>();
            try
            {
                ClientAurasChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
            }
        }

        /// <summary>
        /// Fanout an alle Observer-Clients (inkl. Host). Parallele Arrays statt
        /// INetworkSerializable-Struct-Array, weil NGO primitive Arrays am
        /// stabilsten serialisiert.
        /// </summary>
        [ClientRpc]
        private void BroadcastAurasClientRpc(
            int[] entries,
            byte[] stacks,
            byte[] positive,
            int[] remainingMs,
            int[] maxDurationMs,
            ulong[] casterIds,
            byte[] effectSlotMasks,
            int[] effectValues,
            ClientRpcParams _ = default)
        {
            int n = entries != null ? entries.Length : 0;
            AuraSnapshot[] next = n > 0 ? new AuraSnapshot[n] : Array.Empty<AuraSnapshot>();
            float now = Time.unscaledTime;
            int valueStart = 0;
            for (int i = 0; i < n; i++)
            {
                next[i] = new AuraSnapshot(
                    spellEntry: entries[i],
                    stacks: stacks[i],
                    isPositive: (positive[i] & k_AuraStatePositive) != 0,
                    remainingMs: remainingMs[i],
                    maxDurationMs: maxDurationMs[i],
                    receivedAt: now,
                    casterGuid: casterIds != null && i < casterIds.Length ? casterIds[i] : 0UL,
                    effectSlotMask: effectSlotMasks != null && i < effectSlotMasks.Length ? effectSlotMasks[i] : 0,
                    effectValues: effectValues,
                    effectValueStart: valueStart,
                    isHiddenInBar: (positive[i] & k_AuraStateHiddenInBar) != 0);
                valueStart += next[i].EffectCount;
            }
            m_ClientAuras = next;
            try
            {
                ClientAurasChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
            }

            // Aura-Snapshot kann das lokal berechnete MaxHp-Cap veraendert haben
            // (ModifyStat auf StatId.Health). HpChanged auf reinen Clients neu
            // feuern, damit Player-/Target-Frame den neuen Max-Wert rendern.
            // Auf dem Host uebernimmt das ServerOnAurasChanged.
            if (!IsServer)
            {
                HpChanged?.Invoke(m_CurrentHp.Value, MaxHp);
            }
        }
    }
}
