using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Handler der Schadens-Effekte: SchoolDamage, WeaponDamage, MeleeAtk/RangedAtk und ManaBurn.
    /// Die Schule eines Treffers bestimmt Immunitaet, Minderung (Ruestung oder Resistenz) und
    /// welche Schadens-Auren greifen.
    /// </summary>
    internal static class SpellDamageEffects
    {
        private const int FullWeaponDamagePercent = 100;
        private const int DefaultManaBurnDamagePercent = 100;
        private const float PercentScale = 100f;

        /// <summary><see cref="SpellEffect.SchoolDamage"/>: flacher Schaden der Schule aus <c>data1</c>, Streuung aus <c>data3</c>.</summary>
        internal static void SchoolDamage(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            int value = SpellUtils.CalculateEffectValue(context.Effect, context.Caster);
            if (value <= 0 || !TryGetStats(context, out IUnitStats attacker, out IUnitStats victim)) { return; }

            SpellSchool school = SpellSchools.OfDamageEffect(context.Spell, context.Effect);
            if (AbsorbedBySchoolImmunity(context, school)) { return; }

            DamageInfo info = CombatFormulas.CalculateSpellDamage(
                attacker, victim, value, SpellSchools.IsMagical(school), SpellSchools.ResistOf(victim, school),
                damageSchoolIndex: (int)school, flags: ToAttackFlags(context.Spell.Attributes),
                variance: SpellEffectValueRules.VariancePercent(context.Effect) / PercentScale,
                powerShare: SpellEffectValueRules.PowerShareOf(context.Spell, context.Effect));
            Land(context, ref info, school, ref totals, DamageKind.Spell);
        }

        /// <summary>
        /// <see cref="SpellEffect.WeaponDamage"/>: Prozent des Waffenschadens (<c>data2</c>) als Schaden
        /// der Schule aus <c>data1</c>. Der Schlag wird wie ein Waffenangriff gewuerfelt; eine
        /// magische Schule ersetzt nur Ruestung durch Resistenz ("weapon damage as Holy damage").
        /// </summary>
        internal static void WeaponDamage(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            int percent = SpellUtils.CalculateEffectValue(context.Effect, context.Caster);
            if (percent <= 0 || !TryGetStats(context, out IUnitStats attacker, out IUnitStats victim)) { return; }

            SpellSchool school = SpellSchools.OfDamageEffect(context.Spell, context.Effect);
            if (AbsorbedBySchoolImmunity(context, school)) { return; }

            // Ohne Fernkampfwaffe liefern die Ranged-Werte 0; der Schuss faellt dann nicht auf die Nahkampfwaffe zurueck.
            bool ranged = SpellEffectValueRules.UsesRangedWeapon(context.Spell, context.Effect);
            DamageInfo info = CombatFormulas.CalculateSpellDamage(
                attacker, victim, percent, SpellSchools.IsMagical(school), SpellSchools.ResistOf(victim, school),
                weaponPercent: true, useRangedWeapon: ranged,
                damageSchoolIndex: (int)school, flags: ToAttackFlags(context.Spell.Attributes),
                powerShare: SpellEffectValueRules.PowerShareOf(context.Spell, context.Effect));
            Land(context, ref info, school, ref totals, ranged ? DamageKind.Ranged : DamageKind.Melee);
        }

        /// <summary>
        /// <see cref="SpellEffect.MeleeAtk"/> / <see cref="SpellEffect.RangedAtk"/>: physischer
        /// Waffenangriff. Ohne Wert 100 % Waffenschaden (Auto-Attacks 81/82 und die NPC-Schuesse),
        /// mit Wert flacher Schaden.
        /// </summary>
        internal static void WeaponAttack(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            if (!TryGetStats(context, out IUnitStats attacker, out IUnitStats victim)) { return; }
            ICombatUnit target = context.Target;

            // Focused Evasion: die physische Immunitaet schluckt den Angriff und verbraucht ihre Ladung.
            if (target.Auras != null && target.Auras.HasSchoolImmunity(SpellSchool.Physical))
            {
                ProcEvents.AttackAbsorbedByImmunity(target, context.Caster);
                target.ApplyDamageInfo(new DamageInfo { HitResult = HitResult.Immune }, context.Caster);
                return;
            }

            int flatValue = SpellUtils.CalculateEffectValue(context.Effect, context.Caster);
            bool ranged = context.Effect.Effect == SpellEffect.RangedAtk;
            AttackFlags flags = ToAttackFlags(context.Spell.Attributes);
            DamageInfo info = flatValue > 0
                ? CombatFormulas.CalculateSpellDamage(
                    attacker, victim, flatValue, isMagical: false, resistValue: 0, useRangedWeapon: ranged, flags: flags)
                : CombatFormulas.CalculateSpellDamage(
                    attacker, victim, FullWeaponDamagePercent, isMagical: false, resistValue: 0,
                    weaponPercent: true, useRangedWeapon: ranged, flags: flags);
            Land(context, ref info, SpellSchool.Physical, ref totals, ranged ? DamageKind.Ranged : DamageKind.Melee);
        }

        /// <summary>
        /// <see cref="SpellEffect.ManaBurn"/>: zieht bis zum Effekt-Wert Mana ab und fuegt den
        /// abgezogenen Betrag als Schaden zu (<c>data2</c> = Anteil in Prozent, 0 = 100).
        /// </summary>
        internal static void ManaBurn(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            ICombatUnit target = context.Target;
            int burnAmount = SpellUtils.CalculateEffectValue(context.Effect, context.Caster);
            int drained = Mathf.Min(target.Mana, Mathf.Max(0, burnAmount));
            if (drained <= 0) { return; }
            target.SetMana(target.Mana - drained);
            int conversionPct = context.Effect.Data2 > 0 ? (int)context.Effect.Data2 : DefaultManaBurnDamagePercent;
            int damage = (int)((long)drained * conversionPct / 100);
            if (damage > 0)
            {
                target.TakeDamage(damage, context.Caster);
                totals.Damage += damage;
            }
        }

        /// <summary>Uebersetzt die kampfrelevanten Spell-Attribute in die Einschraenkungen fuer <see cref="CombatFormulas"/>.</summary>
        internal static AttackFlags ToAttackFlags(SpellAttributes attributes)
        {
            AttackFlags flags = AttackFlags.None;
            if ((attributes & SpellAttributes.CantCrit) != 0) { flags |= AttackFlags.CantCrit; }
            if ((attributes & SpellAttributes.ImpossibleMiss) != 0) { flags |= AttackFlags.CantMiss; }
            if ((attributes & SpellAttributes.ImpossibleDodge) != 0) { flags |= AttackFlags.CantDodge; }
            if ((attributes & SpellAttributes.ImpossibleParry) != 0) { flags |= AttackFlags.CantParry; }
            if ((attributes & SpellAttributes.ImpossibleBlock) != 0) { flags |= AttackFlags.CantBlock; }
            if ((attributes & SpellAttributes.IgnoreArmor) != 0) { flags |= AttackFlags.IgnoreArmor; }
            if ((attributes & SpellAttributes.IgnoreResistances) != 0) { flags |= AttackFlags.IgnoreResistances; }
            return flags;
        }

        private static bool TryGetStats(in SpellEffectContext context, out IUnitStats attacker, out IUnitStats victim)
        {
            attacker = context.Caster.Stats;
            victim = context.Target.Stats;
            return attacker != null && victim != null;
        }

        /// <summary>Meldet "Immune" und liefert <c>true</c>, wenn das Ziel gegen <paramref name="school"/> immun ist.</summary>
        private static bool AbsorbedBySchoolImmunity(in SpellEffectContext context, SpellSchool school)
        {
            ICombatUnit target = context.Target;
            if (target.Auras == null || !target.Auras.HasSchoolImmunity(school)) { return false; }
            target.ApplyDamageInfo(new DamageInfo { HitResult = HitResult.Immune }, context.Caster);
            return true;
        }

        /// <summary>
        /// Wendet den Treffer an; auch ausgewichene und geschluckte Treffer gehen als Text an die Clients.
        /// Danach folgen Life/Mana Steal des Angreifers und Thorns des Opfers (<see cref="SpellOnHitEffects"/>).
        /// </summary>
        private static void Land(in SpellEffectContext context, ref DamageInfo info, SpellSchool school,
            ref SpellEffectTotals totals, DamageKind kind)
        {
            info.School = (int)school;
            info.Kind = kind;
            int healthBefore = context.Target.Health;
            context.Target.ApplyDamageInfo(in info, context.Caster);
            if (info.FinalDamage > 0)
            {
                totals.Damage += info.FinalDamage;
                SpellOnHitEffects.AfterDirectHit(
                    context, school, healthBefore - context.Target.Health, meleeWeaponHit: kind == DamageKind.Melee);
            }
        }
    }
}
