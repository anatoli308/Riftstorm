using System;
using System.Collections.Generic;

namespace Riftstorm.Game.Npc
{
    /// <summary>
    /// Decides when the spell slots of an NPC fire. Every slot rolls its chance once per interval;
    /// the interval is spent whether or not the roll succeeds. A slot that was cast is locked for
    /// its cooldown. Time and randomness come from the caller, so the rule runs without a scene.
    /// </summary>
    public sealed class NpcSpellSchedule
    {
        /// <summary>Shortest time between two rolls of one slot; the data holds intervals down to 0 ms.</summary>
        public static float MinIntervalSeconds => NpcTuning.Current.MinSpellSlotIntervalSeconds;

        private const float k_AlwaysChancePct = 100f;

        private struct Slot
        {
            public bool Active;
            public float ChancePct;
            public float IntervalSeconds;
            public float CooldownSeconds;
            public float NextRollAt;
            public float ReadyAt;
        }

        private readonly Func<float> m_RollPercent;
        private Slot[] m_Slots = Array.Empty<Slot>();

        /// <summary>Creates a schedule without slots.</summary>
        /// <param name="rollPercent">Random source: a value from 0 (inclusive) to 100 (exclusive) per call.</param>
        public NpcSpellSchedule(Func<float> rollPercent)
        {
            m_RollPercent = rollPercent ?? throw new ArgumentNullException(nameof(rollPercent));
        }

        /// <summary>Number of slots, active or not.</summary>
        public int Count => m_Slots.Length;

        /// <summary>True when at least one slot can fire.</summary>
        public bool HasActiveSlots
        {
            get
            {
                for (int index = 0; index < m_Slots.Length; index++)
                {
                    if (m_Slots[index].Active) { return true; }
                }
                return false;
            }
        }

        /// <summary>
        /// Takes over chance, interval and cooldown of the template slots. A slot without spell or
        /// chance never fires. All timers start fresh at time 0.
        /// </summary>
        /// <param name="slots">Slots in template order; interval and cooldown in milliseconds.</param>
        public void Configure(IReadOnlyList<NpcSpellSlotData> slots)
        {
            int count = slots != null ? slots.Count : 0;
            if (m_Slots.Length != count)
            {
                m_Slots = count > 0 ? new Slot[count] : Array.Empty<Slot>();
            }
            float minInterval = MinIntervalSeconds;
            for (int index = 0; index < count; index++)
            {
                NpcSpellSlotData data = slots[index];
                m_Slots[index] = new Slot
                {
                    Active = data.Id > 0 && data.ChancePct > 0f,
                    ChancePct = Math.Min(data.ChancePct, k_AlwaysChancePct),
                    IntervalSeconds = Math.Max(minInterval, data.IntervalMs / 1000f),
                    CooldownSeconds = Math.Max(0f, data.CooldownMs / 1000f),
                };
            }
            Restart(0f);
        }

        /// <summary>Takes a slot out of the schedule, e.g. because its spell is unknown.</summary>
        /// <param name="index">Slot index in template order.</param>
        public void Disable(int index)
        {
            if (index >= 0 && index < m_Slots.Length)
            {
                m_Slots[index].Active = false;
            }
        }

        /// <summary>
        /// Starts all timers fresh: no slot is on cooldown and every slot rolls for the first time
        /// one interval after <paramref name="now"/>.
        /// </summary>
        /// <param name="now">Current time in seconds.</param>
        public void Restart(float now)
        {
            for (int index = 0; index < m_Slots.Length; index++)
            {
                m_Slots[index].NextRollAt = now + m_Slots[index].IntervalSeconds;
                m_Slots[index].ReadyAt = 0f;
            }
        }

        /// <summary>
        /// Rolls every slot whose interval has passed and returns the first one that wants to cast,
        /// or -1. A slot that is still on cooldown spends its interval without rolling.
        /// </summary>
        /// <param name="now">Current time in seconds.</param>
        public int NextSlotToCast(float now)
        {
            for (int index = 0; index < m_Slots.Length; index++)
            {
                ref Slot slot = ref m_Slots[index];
                if (!slot.Active || now < slot.NextRollAt)
                {
                    continue;
                }
                slot.NextRollAt = now + slot.IntervalSeconds;
                if (now < slot.ReadyAt)
                {
                    continue;
                }
                if (slot.ChancePct >= k_AlwaysChancePct || m_RollPercent() < slot.ChancePct)
                {
                    return index;
                }
            }
            return -1;
        }

        /// <summary>Locks a slot after its spell was cast.</summary>
        /// <param name="index">Slot index in template order.</param>
        /// <param name="now">Current time in seconds.</param>
        /// <param name="spellCooldownSeconds">Cooldown of the spell itself, used when the slot names none.</param>
        public void StartCooldown(int index, float now, float spellCooldownSeconds)
        {
            if (index < 0 || index >= m_Slots.Length)
            {
                return;
            }
            float cooldown = m_Slots[index].CooldownSeconds > 0f ? m_Slots[index].CooldownSeconds : spellCooldownSeconds;
            m_Slots[index].ReadyAt = now + Math.Max(0f, cooldown);
        }
    }
}
