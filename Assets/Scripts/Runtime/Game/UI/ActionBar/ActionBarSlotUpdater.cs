using System;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Combat;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.UI.ActionBar
{
    /// <summary>
    /// Keeps the slots of both action bars in step with the local player: every frame the cooldown
    /// sweeps (spell cooldown, global cooldown, swing timer, all mirrored to the owner) and the end
    /// of a pressed flash; at a low rate the item counts, the state tint
    /// (<see cref="ActionSlotStateRules"/>) and the highlight of the ability being cast or of the
    /// running auto-attack.
    /// </summary>
    internal sealed class ActionBarSlotUpdater
    {
        private readonly ActionSlotView[] m_Slots;
        private readonly float m_StateInterval;
        private readonly Func<int, InventoryItem> m_InventorySlotAt;

        private UnitStats m_Stats;
        private PlayerCombat m_Combat;
        private PlayerInventory m_Inventory;
        private TargetSelection m_TargetSelection;
        private float m_NextStateTime;
        private int m_CastingSpellEntry;

        /// <summary>Creates the updater for <paramref name="slots"/>.</summary>
        /// <param name="slots">Slot views of all bars.</param>
        /// <param name="stateInterval">Seconds between two evaluations of counts, states and highlights.</param>
        public ActionBarSlotUpdater(ActionSlotView[] slots, float stateInterval)
        {
            m_Slots = slots;
            m_StateInterval = stateInterval;
            m_InventorySlotAt = InventorySlotAt;
        }

        /// <summary>The bound player as a caster, e.g. for tooltips; <c>null</c> while unbound.</summary>
        public ICombatUnit Caster => m_Stats;

        /// <summary>The bound inventory; <c>null</c> while unbound.</summary>
        public PlayerInventory Inventory => m_Inventory;

        /// <summary>Follows the combat state of <paramref name="player"/>.</summary>
        /// <param name="player">Local player object.</param>
        /// <param name="stats">Its unit stats.</param>
        public void Bind(NetworkObject player, UnitStats stats)
        {
            Unbind();
            m_Stats = stats;
            m_Combat = player.GetComponent<PlayerCombat>();
            m_Inventory = player.GetComponent<PlayerInventory>();
            m_TargetSelection = player.GetComponent<TargetSelection>();
            if (m_Combat != null)
            {
                m_Combat.OwnerCastStarted += OnCastStarted;
                m_Combat.OwnerCastEnded += OnCastEnded;
            }
            m_NextStateTime = 0f;
        }

        /// <summary>Stops following the bound player.</summary>
        public void Unbind()
        {
            if (m_Combat != null)
            {
                m_Combat.OwnerCastStarted -= OnCastStarted;
                m_Combat.OwnerCastEnded -= OnCastEnded;
            }
            m_Stats = null;
            m_Combat = null;
            m_Inventory = null;
            m_TargetSelection = null;
            m_CastingSpellEntry = 0;
        }

        /// <summary>Evaluates counts, states and highlights on the next <see cref="Tick"/>, e.g. after a slot changed.</summary>
        public void RequestStateRefresh()
        {
            m_NextStateTime = 0f;
        }

        /// <summary>Advances the cooldown display and, when due, the slot states.</summary>
        /// <param name="now">Current unscaled time.</param>
        public void Tick(float now)
        {
            if (m_Stats == null)
            {
                return;
            }
            CooldownManager cooldowns = ((ICombatUnit)m_Stats).Cooldowns;
            if (cooldowns == null)
            {
                return;
            }
            UpdateCooldowns(cooldowns, now);
            if (now >= m_NextStateTime)
            {
                m_NextStateTime = now + m_StateInterval;
                UpdateStates(cooldowns);
            }
        }

        private void UpdateCooldowns(CooldownManager cooldowns, float now)
        {
            int gcdRemaining = cooldowns.GetRemainingGcd();
            int swingRemaining = cooldowns.GetRemainingSwingTimer();
            int swingTotal = cooldowns.SwingTimerDurationMs;
            int cooldownReduction = m_Stats.CooldownReduction;
            for (int index = 0; index < m_Slots.Length; index++)
            {
                ActionSlotView view = m_Slots[index];
                if (view.IsFlashing)
                {
                    view.TickFlash(now);
                }
                SpellTemplate spell = view.Spell;
                if (spell == null)
                {
                    continue;
                }
                int ownTotal = SpeedRules.CooldownMs(
                    SpellTimings.RankedCooldownMs(spell, SpellRankRules.RankOf(m_Stats, spell.Entry)), cooldownReduction);
                // Auto-attacks wait for the swing timer, not for the global cooldown.
                int remaining = ActionSlotStateRules.ShownCooldown(
                    cooldowns.GetRemainingCooldown(spell.Entry), ownTotal,
                    view.UsesSwingTimer ? swingRemaining : gcdRemaining,
                    view.UsesSwingTimer ? swingTotal : CooldownManager.GcdDurationMs,
                    out int total);
                view.SetCooldown(remaining, total);
            }
        }

        private void UpdateStates(CooldownManager cooldowns)
        {
            UnitStats target = null;
            if (m_TargetSelection != null)
            {
                m_TargetSelection.TryGetCurrentTarget(out _, out target);
            }
            int autoAttackEntry = ActiveAutoAttackEntry(cooldowns);
            for (int index = 0; index < m_Slots.Length; index++)
            {
                ActionSlotView view = m_Slots[index];
                ActionSlotContent content = view.Content;
                if (content.IsEmpty)
                {
                    continue;
                }
                if (content.IsItem)
                {
                    view.SetItemCount(CountOf(content.Id));
                    view.SetState(ActionSlotStateRules.EvaluateItem(view.Spell, view.ItemCount, m_Stats, target, view.CooldownRemainingMs));
                    continue;
                }
                view.SetState(ActionSlotStateRules.Evaluate(view.Spell, m_Stats, target, view.CooldownRemainingMs));
                view.SetHighlighted(content.Id == m_CastingSpellEntry || content.Id == autoAttackEntry);
            }
        }

        /// <summary>The auto-attack of the current weapon mode while its swing timer runs; 0 otherwise.</summary>
        private int ActiveAutoAttackEntry(CooldownManager cooldowns)
        {
            if (m_Combat == null || cooldowns.GetRemainingSwingTimer() <= 0)
            {
                return 0;
            }
            return m_Combat.IsRangedModeActive ? StartingActionBar.RangedAttackSpell : StartingActionBar.MeleeAttackSpell;
        }

        private int CountOf(int templateId)
        {
            return m_Inventory != null ? InventoryItemCounts.TotalOf(m_InventorySlotAt, m_Inventory.Count, templateId) : 0;
        }

        private InventoryItem InventorySlotAt(int index) => m_Inventory.GetSlot(index);

        private void OnCastStarted(int spellEntry, float seconds)
        {
            m_CastingSpellEntry = spellEntry;
            RequestStateRefresh();
        }

        private void OnCastEnded(bool completed)
        {
            m_CastingSpellEntry = 0;
            RequestStateRefresh();
        }
    }
}
