using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Server: laesst die <see cref="AuraType.Proc"/>-Auren einer Einheit auf Ereignisse reagieren
    /// (<see cref="ProcFlags"/>, gemeldet von <see cref="ProcEvents"/>). Reaktionen: eine Ladung
    /// verbrauchen (<see cref="ProcType.RemoveCharge"/>) oder einen Spell wirken
    /// (<see cref="ProcType.CastSpell"/>, Daten in <see cref="SpellProcData"/>).
    /// </summary>
    /// <remarks>
    /// Ein gewirkter Spell laeuft ohne Kosten, Cooldown, GCD, Cast-Zeit, Reichweite und Flugzeit durch
    /// <see cref="SpellExecutor.ExecuteTriggeredByProc"/>, auf dem Rang, mit dem die Proc-Aura angelegt
    /// wurde (<see cref="AuraEffect.SourceRank"/>), nicht auf dem Rang des Traegers im gewirkten Spell.
    /// Solange er laeuft, werden keine Ereignisse
    /// verteilt: Schaden und Heilung eines Proc-Spells loesen keine weiteren Procs aus. Eine Einheit
    /// ohne passende Proc-Aura kostet einen Masken-Vergleich und keine Allokation.
    /// </remarks>
    public static class ProcEngine
    {
        /// <summary>Obere Grenze eines Chance-Wurfs: <see cref="RollSource"/> liefert 0 bis 99.</summary>
        public const int FullChancePercent = 100;

        private const double MsPerSecond = 1000.0;
        private const int InitialPendingCapacity = 8;

        private static readonly Func<int> s_DefaultRoll = CombatFormulas.Roll100;
        private static readonly Func<double> s_DefaultTime = () => Time.timeAsDouble;
        private static readonly Func<int, SpellTemplate> s_DefaultSpells = SpellCatalogLoader.GetTemplateOrNull;
        private static readonly List<PendingProc> s_Pending = new(InitialPendingCapacity);

        private static int s_SuppressDepth;
        private static bool s_Dispatching;

        /// <summary>Wurf 0 bis 99 fuer die Chance; ein Proc loest aus, wenn der Wurf unter der Chance liegt. Tests setzen eine eigene Quelle.</summary>
        public static Func<int> RollSource { get; set; } = s_DefaultRoll;

        /// <summary>Zeit in Sekunden fuer die innere Abklingzeit. Tests setzen eine eigene Quelle.</summary>
        public static Func<double> TimeSource { get; set; } = s_DefaultTime;

        /// <summary>Liefert das Template des zu wirkenden Spells. Tests setzen eine eigene Quelle.</summary>
        public static Func<int, SpellTemplate> SpellSource { get; set; } = s_DefaultSpells;

        /// <summary>True, solange ein Proc-Spell oder ein periodischer Heil-Tick laeuft: Ereignisse werden nicht verteilt.</summary>
        public static bool IsSuppressed => s_SuppressDepth > 0;

        /// <summary>Stellt Wurf, Zeit und Spell-Quelle auf die Standardquellen zurueck.</summary>
        public static void ResetSources()
        {
            RollSource = s_DefaultRoll;
            TimeSource = s_DefaultTime;
            SpellSource = s_DefaultSpells;
        }

        /// <summary>Unterdrueckt Ereignisse bis zum passenden <see cref="EndSuppress"/>.</summary>
        public static void BeginSuppress() => s_SuppressDepth++;

        /// <summary>Beendet eine mit <see cref="BeginSuppress"/> begonnene Unterdrueckung.</summary>
        public static void EndSuppress()
        {
            if (s_SuppressDepth > 0) { s_SuppressDepth--; }
        }

        /// <summary>Vereinigung der Ereignis-Bits aller Proc-Effekte in <paramref name="auras"/>.</summary>
        public static int EventMaskOf(IReadOnlyList<Aura> auras)
        {
            int mask = 0;
            for (int i = 0; i < auras.Count; i++)
            {
                List<AuraEffect> effects = auras[i].Effects;
                for (int e = 0; e < effects.Count; e++)
                {
                    if (effects[e].AuraType == AuraType.Proc)
                    {
                        mask |= (int)effects[e].MiscValue;
                    }
                }
            }
            return mask;
        }

        /// <summary>
        /// Meldet <paramref name="holder"/> die Ereignisse <paramref name="events"/> und laesst seine
        /// passenden Proc-Auren reagieren.
        /// </summary>
        /// <param name="holder">Einheit, der das Ereignis widerfaehrt.</param>
        /// <param name="events">Ereignis-Bits.</param>
        /// <param name="other">Die andere Einheit des Ereignisses (Opfer bzw. Angreifer); darf <c>null</c> sein.</param>
        public static void Dispatch(ICombatUnit holder, ProcFlags events, ICombatUnit other)
        {
            if (holder == null || s_SuppressDepth > 0 || s_Dispatching)
            {
                return;
            }
            AuraManager auras = holder.Auras;
            if (auras == null || (auras.ProcEventMask & (int)events) == 0)
            {
                return;
            }
            s_Dispatching = true;
            try
            {
                // Erst sammeln: eine Reaktion kann die Aura-Liste des Traegers veraendern.
                Collect(auras.All, (long)events);
                for (int i = 0; i < s_Pending.Count; i++)
                {
                    React(holder, other, s_Pending[i]);
                }
            }
            finally
            {
                s_Pending.Clear();
                s_Dispatching = false;
            }
        }

        /// <summary>
        /// Validierung fuer einen Spell, den ein Proc wirkt: ohne Kosten, Cooldown, GCD, Mechaniken des
        /// Casters, Ausruestung und Reichweite. Geprueft werden ein lebender Caster und die Gueltigkeit
        /// des Ziels: tot, eigene Seite, <see cref="CombatRelations.MayHarm"/>.
        /// </summary>
        public static CastResult ValidateTriggeredSpell(ICombatUnit caster, SpellTemplate spell, ICombatUnit target)
        {
            if (caster == null) { return CastResult.InternalError; }
            if (spell == null) { return CastResult.UnknownSpell; }
            if (!SpellEffectSupport.HasSupportedEffect(spell)) { return CastResult.NotAvailableYet; }
            if (caster.IsDead) { return CastResult.CasterDead; }
            if (SpellUtils.IsSelfOnly(spell)) { return CastResult.Success; }
            if (target == null) { return CastResult.NoTarget; }
            if (target.IsDead && (spell.Attributes & SpellAttributes.CanTargetDead) == 0) { return CastResult.TargetDead; }
            if (ReferenceEquals(target, caster))
            {
                return SpellUtils.CanTargetFriendly(spell) ? CastResult.Success : CastResult.TargetSelf;
            }

            bool friendly = CombatRelations.IsFriendlyTarget(caster, target);
            bool usable = (SpellUtils.CanTargetFriendly(spell) && friendly)
                || (SpellUtils.CanTargetHostile(spell) && CombatRelations.MayHarm(caster, target));
            if (!usable) { return friendly ? CastResult.TargetFriendly : CastResult.TargetHostile; }
            return CombatRelations.AttacksProtectedPlayer(caster, target, spell) ? CastResult.TargetFriendly : CastResult.Success;
        }

        private static void Collect(IReadOnlyList<Aura> auras, long events)
        {
            for (int i = 0; i < auras.Count; i++)
            {
                Aura aura = auras[i];
                for (int e = 0; e < aura.Effects.Count; e++)
                {
                    AuraEffect effect = aura.Effects[e];
                    if (effect.AuraType == AuraType.Proc && (effect.MiscValue & events) != 0L)
                    {
                        s_Pending.Add(new PendingProc(aura, effect));
                    }
                }
            }
        }

        private static void React(ICombatUnit holder, ICombatUnit other, PendingProc pending)
        {
            switch (pending.Effect.ProcType)
            {
                case ProcType.RemoveCharge:
                    // Die Ladungszahl ist im Datenstand 1: die Ladung zu verbrauchen entfernt die Aura.
                    holder.Auras.RemoveAura(pending.Aura.SourceSpellEntry, pending.Aura.CasterGuid);
                    break;
                case ProcType.CastSpell:
                    CastSpell(holder, other, pending.Effect);
                    break;
            }
        }

        /// <summary>
        /// Innere Abklingzeit, dann der Chance-Wurf, dann der Spell auf dem Rang der Aura; nur ein
        /// gewirkter Spell startet die Abklingzeit.
        /// </summary>
        private static void CastSpell(ICombatUnit holder, ICombatUnit other, AuraEffect effect)
        {
            SpellProcData proc = effect.Proc;
            if (proc.SpellEntry <= 0)
            {
                return;
            }
            double now = TimeSource();
            if (now < effect.ProcReadyAt)
            {
                return;
            }
            if (effect.BaseValue < FullChancePercent && RollSource() >= effect.BaseValue)
            {
                return;
            }
            SpellTemplate spell = SpellSource(proc.SpellEntry);
            ICombatUnit target = proc.Target == ProcTarget.Other ? other : holder;
            bool cast;
            s_SuppressDepth++;
            try
            {
                using (SpellRankRules.OverrideRank(holder, spell != null ? spell.Entry : proc.SpellEntry, effect.SourceRank))
                {
                    cast = SpellExecutor.ExecuteTriggeredByProc(holder, spell, target);
                }
            }
            finally
            {
                s_SuppressDepth--;
            }
            if (!cast)
            {
                return;
            }
            effect.ProcReadyAt = now + proc.CooldownMs / MsPerSecond;
            holder.ServerShowTriggeredSpell(spell, target);
        }

        private readonly struct PendingProc
        {
            public readonly Aura Aura;
            public readonly AuraEffect Effect;

            public PendingProc(Aura aura, AuraEffect effect)
            {
                Aura = aura;
                Effect = effect;
            }
        }
    }
}
