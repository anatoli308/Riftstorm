using System;
using Riftstorm.Game.Spells;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    public sealed partial class PlayerCombat
    {
        private const float MsPerSecond = 1000f;

        /// <summary>
        /// Server: laesst alle Peers das Visual jedes Spells zeigen, den ein
        /// <see cref="SpellEffect.TriggerSpell"/>-Slot von <paramref name="spell"/> ausloest, so oft
        /// und im selben Abstand wie der Server ihn ausloest (Multi-Shot: drei Pfeile). Der
        /// ausloesende Spell selbst hat dafuer kein Flug- und Einschlag-Visual.
        /// </summary>
        /// <param name="spell">Der gerade abgeschlossene Spell.</param>
        /// <param name="sourceNetId">NetworkObjectId des Casters.</param>
        /// <param name="targetNetId">NetworkObjectId des Primaerziels; 0 = der Caster.</param>
        private void ServerPlayTriggeredSpellVisuals(SpellTemplate spell, ulong sourceNetId, ulong targetNetId)
        {
            // Ein fliegender Spell loest erst beim Einschlag aus; dessen Zeitpunkt kennt nur das Projektil.
            if (spell.Speed > 0f)
            {
                return;
            }
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                SpellTemplateEffect effect = spell.GetEffect(slot);
                if (effect.Effect != SpellEffect.TriggerSpell || effect.Data1 <= 0)
                {
                    continue;
                }
                bool onCaster = effect.TargetType == SpellTargetType.None || effect.TargetType == SpellTargetType.UnitCaster;
                PlayTriggeredSpellVisualsClientRpc(
                    (int)effect.Data1,
                    sourceNetId,
                    onCaster ? 0UL : targetNetId,
                    SpellExecutor.TriggerRepeatCount(effect),
                    SpellExecutor.TriggerIntervalMs(effect));
            }
        }

        /// <summary>
        /// Server: laesst alle Peers einmal das Visual eines Spells zeigen, den ein Proc dieses Spielers
        /// gewirkt hat (<see cref="ProcEngine"/>), auf demselben Weg wie die Visuals ausgeloester Spells.
        /// </summary>
        /// <param name="spellEntry">Entry des gewirkten Spells.</param>
        /// <param name="target">Ziel des Spells; <c>null</c> oder der Spieler selbst = am Spieler.</param>
        public void ServerShowTriggeredSpell(int spellEntry, UnitStats target)
        {
            if (!IsServer || !IsSpawned)
            {
                return;
            }
            bool onCaster = target == null || ReferenceEquals(target, m_Stats);
            PlayTriggeredSpellVisualsClientRpc(
                spellEntry, NetworkObjectId, onCaster ? 0UL : target.NetworkObjectId, 1, 0);
        }

        /// <summary>Server an alle Peers: zeigt <paramref name="count"/>-mal das Visual eines ausgeloesten Spells.</summary>
        [ClientRpc]
        private void PlayTriggeredSpellVisualsClientRpc(
            int spellEntry, ulong sourceNetId, ulong targetNetId, int count, int intervalMs)
        {
            ShowTriggeredSpellVisuals(
                spellEntry,
                sourceNetId,
                targetNetId,
                Mathf.Clamp(count, 1, SpellExecutor.MaxTriggerRepeats),
                Mathf.Clamp(intervalMs, 0, SpellExecutor.MaxTriggerIntervalMs) / MsPerSecond);
        }

        private async void ShowTriggeredSpellVisuals(
            int spellEntry, ulong sourceNetId, ulong targetNetId, int count, float intervalSeconds)
        {
            try
            {
                for (int shot = 0; shot < count; shot++)
                {
                    if (shot > 0 && intervalSeconds > 0f)
                    {
                        await Awaitable.WaitForSecondsAsync(intervalSeconds, destroyCancellationToken);
                    }
                    ShowSpellVisual(spellEntry, sourceNetId, targetNetId, Vector3.zero, false, 0);
                }
            }
            catch (OperationCanceledException)
            {
                // Der Spieler wurde despawnt; die restlichen Visuals entfallen.
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
            }
        }
    }
}
