using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>Handler der Effekte, die Leben oder Mana zurueckgeben: Heal, HealPct, RestoreMana, RestoreManaPct, Resurrect.</summary>
    internal static class SpellRestoreEffects
    {
        private const int FullPercent = 100;
        private const float PercentScale = 100f;

        /// <summary><see cref="SpellEffect.Heal"/>: Grundwert <c>data1</c> bzw. Formel, Streuung aus <c>data2</c>.</summary>
        internal static void Heal(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            int value = SpellUtils.CalculateEffectValue(context.Effect, context.Caster);
            IUnitStats casterStats = context.Caster.Stats;
            if (value <= 0 || casterStats == null) { return; }
            int heal = CombatFormulas.CalculateSpellHeal(
                casterStats, context.Target.Stats, value,
                SpellEffectValueRules.VariancePercent(context.Effect) / PercentScale,
                SpellEffectValueRules.PowerShareOf(context.Spell, context.Effect));
            if (heal <= 0) { return; }
            context.Target.Heal(heal, context.Caster);
            totals.Healing += heal;
        }

        /// <summary>
        /// <see cref="SpellEffect.HealPct"/>: Prozent des maximalen Lebens des Ziels. Von den
        /// Heil-Auren wirkt nur die des Ziels (erhaltene Heilung); der Heiler steuert keinen Wert bei.
        /// </summary>
        internal static void HealPct(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            ICombatUnit target = context.Target;
            int percent = SpellUtils.CalculateEffectValue(context.Effect, context.Caster);
            if (percent <= 0 || target.MaxHealth <= 0) { return; }
            int heal = PercentHealAmount(target.MaxHealth, percent, target.Stats);
            if (heal <= 0) { return; }
            target.Heal(heal, context.Caster);
            totals.Healing += heal;
        }

        /// <summary>
        /// Betrag einer Prozent-Heilung: <paramref name="percent"/> von <paramref name="maxHealth"/>,
        /// veraendert um die Auren fuer erhaltene Heilung von <paramref name="targetStats"/>.
        /// </summary>
        internal static int PercentHealAmount(int maxHealth, long percent, IUnitStats targetStats)
        {
            int raw = (int)((long)maxHealth * percent / FullPercent);
            return CombatFormulas.ApplyHealingAuraModifiers(raw, null, targetStats);
        }

        /// <summary><see cref="SpellEffect.RestoreMana"/>: flacher Mana-Betrag.</summary>
        internal static void RestoreMana(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            ICombatUnit target = context.Target;
            int amount = SpellUtils.CalculateEffectValue(context.Effect, context.Caster);
            if (amount <= 0) { return; }
            target.SetMana(Mathf.Min(target.MaxMana, target.Mana + amount));
        }

        /// <summary><see cref="SpellEffect.RestoreManaPct"/>: Prozent des maximalen Manas des Ziels.</summary>
        internal static void RestoreManaPct(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            ICombatUnit target = context.Target;
            int percent = SpellUtils.CalculateEffectValue(context.Effect, context.Caster);
            if (percent <= 0 || target.MaxMana <= 0) { return; }
            int amount = (int)((long)target.MaxMana * percent / FullPercent);
            target.SetMana(Mathf.Min(target.MaxMana, target.Mana + amount));
        }

        /// <summary><see cref="SpellEffect.Resurrect"/>: <c>data1</c> Lebens-Prozent, <c>data2</c> Mana-Prozent; fehlende Werte gelten als 100.</summary>
        internal static void Resurrect(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            ICombatUnit target = context.Target;
            if (!target.IsDead || target.MaxHealth <= 0) { return; }
            int healthPercent = context.Effect.Data1 > 0 ? (int)context.Effect.Data1 : FullPercent;
            int manaPercent = context.Effect.Data2 > 0 ? (int)context.Effect.Data2 : FullPercent;
            int health = Mathf.Max(1, (int)((long)target.MaxHealth * healthPercent / FullPercent));
            int mana = target.MaxMana > 0 ? (int)((long)target.MaxMana * manaPercent / FullPercent) : 0;
            if (target.ServerRevive(health, mana))
            {
                totals.Healing += health;
            }
        }
    }
}
