using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;

namespace Riftstorm.Game.Spells
{
    /// <summary>Handler der Effekte auf Auren, Casts und Threat: ApplyAura/ApplyAreaAura, Dispel, InterruptCast, Threat.</summary>
    internal static class SpellAuraEffects
    {
        private const int DefaultDispelCount = 1;

        /// <summary>
        /// <see cref="SpellEffect.ApplyAura"/> / <see cref="SpellEffect.ApplyAreaAura"/>: legt die Aura
        /// des Slots am Ziel an. Begleitet sie einen Charge des Casters, greift sie erst bei dessen
        /// Landung, damit z. B. ein kurzer Stun nicht waehrend des Anlaufs ablaeuft.
        /// </summary>
        internal static void ApplyAura(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            ICombatUnit caster = context.Caster;
            ICombatUnit target = context.Target;
            if (target.Auras == null) { return; }
            if ((AuraType)context.Effect.Data1 == AuraType.InflictMechanic)
            {
                if (target.Auras.HasMechanicImmunity((Mechanic)context.Effect.Data2))
                {
                    return;
                }
                if (ResistsHostileMechanic(context))
                {
                    target.ApplyDamageInfo(new DamageInfo { HitResult = HitResult.Resist }, caster);
                    return;
                }
            }

            bool landsWithCharge = !ReferenceEquals(caster, target)
                && caster.IsImpulseActive
                && SpellMovementEffects.HasChargeEffect(context.Spell);
            if (landsWithCharge)
            {
                ApplyWhenChargeLands(caster, target, context.Spell, context.Effect.Index);
                return;
            }
            target.Auras.ApplyAuraFromSpell(caster, context.Spell, context.Effect.Index);
        }

        /// <summary>
        /// True, wenn das Ziel die feindliche Mechanik dieses Slots mit seinem Courage-Wurf ganz
        /// abwehrt (<see cref="DerivedStatRules.ResistsMechanic"/>). Eigene und positive Auren wuerfeln nicht.
        /// </summary>
        private static bool ResistsHostileMechanic(in SpellEffectContext context)
        {
            if (context.Effect.Positive || ReferenceEquals(context.Caster, context.Target))
            {
                return false;
            }
            IUnitStats targetStats = context.Target.Stats;
            if (targetStats == null || DerivedStatRules.MechanicResistChance(targetStats.Courage) <= 0)
            {
                return false;
            }
            return DerivedStatRules.ResistsMechanic(targetStats.Courage, CombatFormulas.Roll100());
        }

        // Eigene Methode, damit nur der Charge-Fall ein Closure-Objekt anlegt.
        private static void ApplyWhenChargeLands(ICombatUnit caster, ICombatUnit target, SpellTemplate spell, int effectIndex)
        {
            // Die Aura entsteht nach dieser Ausfuehrung: ihr Rang (auch der eines Procs) wird jetzt festgehalten.
            int rank = SpellRankRules.RankOf(caster, spell.Entry);
            caster.RegisterImpulseCompletion(() =>
            {
                if (target.Auras == null)
                {
                    return;
                }
                using (SpellRankRules.OverrideRank(caster, spell.Entry, rank))
                {
                    target.Auras.ApplyAuraFromSpell(caster, spell, effectIndex);
                }
            });
        }

        /// <summary>
        /// <see cref="SpellEffect.Dispel"/>: entfernt bei Gegnern Buffs, bei Verbuendeten Debuffs.
        /// <c>data1</c> = Maske der Dispel-Typen, <c>data2</c> = Anzahl (0 = 1).
        /// </summary>
        internal static void Dispel(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            ICombatUnit target = context.Target;
            if (target.Auras == null) { return; }
            int dispelMask = (int)context.Effect.Data1;
            int maxCount = context.Effect.Data2 > 0 ? (int)context.Effect.Data2 : DefaultDispelCount;
            bool removePositiveAuras = CombatRelations.ActsHostile(context.Caster, target, context.Effect);
            target.Auras.RemoveDispellable(removePositiveAuras, dispelMask, maxCount);
        }

        /// <summary><see cref="SpellEffect.InterruptCast"/>: bricht den laufenden Cast des Ziels ab.</summary>
        internal static void InterruptCast(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            context.Target.ServerInterruptCast();
        }

        /// <summary>
        /// <see cref="SpellEffect.Threat"/>: legt beim Ziel Threat fuer den Caster an: das Ergebnis
        /// der <c>scale_formula</c> (Mighty Blow), ohne Formel <c>data1</c>. Nur NPCs fuehren Threat.
        /// </summary>
        internal static void Threat(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            int amount = SpellUtils.CalculateEffectValue(context.Effect, context.Caster);
            if (amount == 0) { return; }
            context.Target.AddIncomingThreat(context.Caster, amount);
        }
    }
}
