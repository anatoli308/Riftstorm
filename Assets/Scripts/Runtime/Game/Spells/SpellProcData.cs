using System;
using Riftstorm.Gameplay.Progression;

namespace Riftstorm.Game.Spells
{
    /// <summary>Wen der Spell einer <see cref="ProcType.CastSpell"/>-Aura trifft (<c>effectN_proc_target</c>).</summary>
    public enum ProcTarget
    {
        /// <summary>Der Traeger der Aura.</summary>
        Holder = 0,
        /// <summary>Die andere Einheit des Ereignisses: das Opfer bei ausgeteilten, der Angreifer bei erlittenen Ereignissen.</summary>
        Other = 1,
    }

    /// <summary>
    /// Optionale Felder eines <see cref="AuraType.Proc"/>-Slots mit <see cref="ProcType.CastSpell"/>:
    /// <c>effectN_proc_spell</c>, <c>effectN_proc_chance</c>, <c>effectN_proc_cooldown</c> und
    /// <c>effectN_proc_target</c>. Andere Slots lesen sie nicht.
    /// </summary>
    /// <remarks>
    /// Die Chance ist der Grundwert des Slots (<see cref="SpellEffectValueRules.BaseValue"/>): mit
    /// <c>effectN_scale_formula</c> gilt die Formel mit <c>value</c> = <c>effectN_proc_chance</c> und
    /// <c>splvl</c> = Rang des Proc-Spells, ohne Formel der Grundwert. Das Ergebnis steht in
    /// <see cref="AuraEffect.BaseValue"/> und im Tooltip-Token <c>$E&lt;N&gt;min</c>.
    /// </remarks>
    public readonly struct SpellProcData
    {
        /// <summary>Chance ohne <c>effectN_proc_chance</c>: der Proc loest immer aus.</summary>
        public const int DefaultChancePercent = 100;

        /// <summary>Werte eines Slots ohne Proc-Felder.</summary>
        public static readonly SpellProcData None = new(0, DefaultChancePercent, 0, ProcTarget.Holder);

        /// <summary>Entry des Spells, den der Proc wirkt; 0 = keiner.</summary>
        public int SpellEntry { get; }

        /// <summary>Grundwert der Chance in Prozent; Default <see cref="DefaultChancePercent"/>.</summary>
        public int ChancePercent { get; }

        /// <summary>Innere Abklingzeit in ms zwischen zwei Ausloesungen; Default 0. Aus den Daten der Wert auf Rang 1 (<see cref="AtRank"/>).</summary>
        public int CooldownMs { get; }

        /// <summary>Ziel des gewirkten Spells; Default <see cref="ProcTarget.Holder"/>.</summary>
        public ProcTarget Target { get; }

        /// <summary>Erzeugt die Proc-Daten eines Slots.</summary>
        public SpellProcData(int spellEntry, int chancePercent, int cooldownMs, ProcTarget target)
        {
            SpellEntry = spellEntry;
            ChancePercent = chancePercent;
            CooldownMs = cooldownMs;
            Target = target;
        }

        /// <summary>
        /// Dieselben Daten mit der inneren Abklingzeit von <paramref name="source"/> auf <paramref name="rank"/>:
        /// <see cref="CooldownMs"/> mal Rang-Schritt <see cref="RankProperty.ProcCooldown"/> (<see cref="SpellRankScaling"/>).
        /// </summary>
        /// <param name="source">Spell der Proc-Aura (z. B. das Talent), nicht der gewirkte Spell.</param>
        /// <param name="rank">Rang, mit dem die Aura angelegt wird.</param>
        public SpellProcData AtRank(SpellTemplate source, int rank)
        {
            int cooldownMs = SpellRankScaling.Scale(source, RankProperty.ProcCooldown, rank, CooldownMs);
            return cooldownMs == CooldownMs ? this : new SpellProcData(SpellEntry, ChancePercent, cooldownMs, Target);
        }

        /// <summary>Liest die Proc-Felder aller Effekt-Slots von <paramref name="spell"/>; Index = Slot - 1.</summary>
        internal static SpellProcData[] ReadAll(SpellTemplate spell)
        {
            int count = spell.EffectCount;
            if (count <= 0)
            {
                return Array.Empty<SpellProcData>();
            }
            SpellProcData[] procs = new SpellProcData[count];
            for (int slot = 1; slot <= count; slot++)
            {
                procs[slot - 1] = Read(spell, slot);
            }
            return procs;
        }

        private static SpellProcData Read(SpellTemplate spell, int slot)
        {
            spell.TryReadExtraInt($"effect{slot}_proc_spell", out int spellEntry);
            if (!spell.TryReadExtraInt($"effect{slot}_proc_chance", out int chance))
            {
                chance = DefaultChancePercent;
            }
            spell.TryReadExtraInt($"effect{slot}_proc_cooldown", out int cooldownMs);
            spell.TryReadExtraInt($"effect{slot}_proc_target", out int target);
            return new SpellProcData(
                Math.Max(0, spellEntry),
                chance,
                Math.Max(0, cooldownMs),
                target == (int)ProcTarget.Other ? ProcTarget.Other : ProcTarget.Holder);
        }
    }
}
