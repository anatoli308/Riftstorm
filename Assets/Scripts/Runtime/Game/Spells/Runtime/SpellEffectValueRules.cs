using Riftstorm.Game.Combat;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>Datenfeld eines Effekt-Slots.</summary>
    public enum EffectDataField
    {
        /// <summary>Der Effekt hat kein solches Feld.</summary>
        None = 0,
        /// <summary><c>effectN_data1</c>.</summary>
        Data1 = 1,
        /// <summary><c>effectN_data2</c>.</summary>
        Data2 = 2,
        /// <summary><c>effectN_data3</c>.</summary>
        Data3 = 3,
    }

    /// <summary>
    /// Einzige Stelle, die festlegt, wie aus den Datenfeldern eines Effekt-Slots sein Wert wird:
    /// welches Feld der Grundwert ist (Formel-Token <c>value</c>), welches die Streuung traegt und
    /// was ohne <c>scale_formula</c> gilt. Server (<see cref="SpellExecutor"/>, <see cref="AuraFactory"/>)
    /// und Tooltip lesen dieselben Regeln.
    /// </summary>
    /// <remarks>
    /// Aus <c>spells/_templates.json</c> abgeleitet: SchoolDamage <c>data1</c> Schule, <c>data2</c>
    /// Grundwert, <c>data3</c> Streuung in Prozent ("$E1min-$E1max"); WeaponDamage <c>data1</c> Schule,
    /// <c>data2</c> Waffen-Prozent, <c>data3</c> Waffenart; Heal <c>data1</c> Grundwert, <c>data2</c>
    /// Streuung; alle uebrigen Wert-Effekte <c>data1</c>. Der Wert ist das Ergebnis der Formel, ohne
    /// Formel der Grundwert.
    /// </remarks>
    public static class SpellEffectValueRules
    {
        private const int PercentScale = 100;
        // data3 eines WeaponDamage-Slots und required_equipment: Fernkampfwaffe.
        private const long RangedWeaponKind = 12L;

        /// <summary>
        /// True, wenn ein <see cref="SpellEffect.WeaponDamage"/>-Slot mit der Fernkampfwaffe schlaegt:
        /// <c>data3</c> nennt die Waffenart (12 = Fernkampf, auch bei Flame Arrow ohne
        /// <c>required_equipment</c>); ohne Angabe entscheidet <see cref="SpellTemplate.RequiredEquipment"/>.
        /// </summary>
        public static bool UsesRangedWeapon(SpellTemplate spell, SpellTemplateEffect effect)
        {
            return effect.Data3 != 0L ? effect.Data3 == RangedWeaponKind : spell.RequiredEquipment == RangedWeaponKind;
        }

        /// <summary>Feld mit dem Grundwert des Effekts (Token <c>value</c>).</summary>
        public static EffectDataField BaseField(SpellTemplateEffect effect)
        {
            switch (effect.Effect)
            {
                case SpellEffect.ApplyAura:
                case SpellEffect.ApplyAreaAura:
                    return AuraValueLivesInData2((AuraType)effect.Data1) ? EffectDataField.Data2 : EffectDataField.Data3;
                case SpellEffect.SchoolDamage:
                case SpellEffect.WeaponDamage:
                case SpellEffect.MeleeAtk:
                case SpellEffect.RangedAtk:
                    return EffectDataField.Data2;
                default:
                    return EffectDataField.Data1;
            }
        }

        /// <summary>Feld mit der Streuung in Prozent; <see cref="EffectDataField.None"/>, wenn die Daten keine tragen.</summary>
        public static EffectDataField VarianceField(SpellTemplateEffect effect)
        {
            switch (effect.Effect)
            {
                case SpellEffect.SchoolDamage:
                    return EffectDataField.Data3;
                case SpellEffect.Heal:
                    return EffectDataField.Data2;
                default:
                    return EffectDataField.None;
            }
        }

        /// <summary>Liest <paramref name="field"/> aus dem Slot; 0 fuer <see cref="EffectDataField.None"/>.</summary>
        public static long Read(SpellTemplateEffect effect, EffectDataField field)
        {
            return field switch
            {
                EffectDataField.Data1 => effect.Data1,
                EffectDataField.Data2 => effect.Data2,
                EffectDataField.Data3 => effect.Data3,
                _ => 0L,
            };
        }

        /// <summary>Grundwert des Effekts; bei einem Proc, der einen Spell wirkt, die Chance in Prozent (<see cref="SpellProcData"/>).</summary>
        public static int BaseValue(SpellTemplateEffect effect)
        {
            return IsSpellProc(effect) ? effect.ProcChance : (int)Read(effect, BaseField(effect));
        }

        /// <summary>True fuer einen <see cref="AuraType.Proc"/>-Slot mit <see cref="ProcType.CastSpell"/>.</summary>
        public static bool IsSpellProc(SpellTemplateEffect effect)
        {
            return AuraFactory.IsApplyAuraEffect(effect.Effect)
                && (AuraType)effect.Data1 == AuraType.Proc
                && effect.Data3 == (long)ProcType.CastSpell;
        }

        /// <summary>Streuung in Prozent um den Wert (0 = keine).</summary>
        public static int VariancePercent(SpellTemplateEffect effect)
        {
            return Mathf.Max(0, (int)Read(effect, VarianceField(effect)));
        }

        /// <summary>
        /// Wert des Effekts: die <c>scale_formula</c> mit <c>value</c> = Grundwert, ohne Formel der
        /// Grundwert. <paramref name="context"/> liefert Level, Rang und Attribute; sein
        /// <see cref="SpellFormulaContext.Value"/> wird ersetzt.
        /// </summary>
        public static int Evaluate(SpellTemplateEffect effect, in SpellFormulaContext context)
        {
            int baseValue = BaseValue(effect);
            if (string.IsNullOrEmpty(effect.ScaleFormula))
            {
                return baseValue;
            }
            int evaluated = SpellFormulaEvaluator.Evaluate(effect.ScaleFormula, context.WithValue(baseValue));
            return ClampPeriodicAuraMagnitude(effect, evaluated, baseValue);
        }

        /// <summary>
        /// Misc-Wert eines Aura-Effekts (Stat-, Schul- oder Mechanik-Maske): das Feld, das nicht
        /// den Betrag traegt.
        /// </summary>
        public static long AuraMiscValue(SpellTemplateEffect effect)
        {
            if (!AuraFactory.IsApplyAuraEffect(effect.Effect))
            {
                return effect.Data2;
            }
            return AuraValueLivesInData2((AuraType)effect.Data1) ? effect.Data3 : effect.Data2;
        }

        /// <summary>
        /// Zahlen, die der Tooltip fuer <c>$E&lt;N&gt;min</c> / <c>$E&lt;N&gt;max</c> zeigt: bei Schaden und
        /// Heilung die Grenzen des Server-Wurfs vor Minderung und Crit, bei periodischen Auren
        /// Betrag je Tick und Summe ueber die Dauer, sonst zweimal der Wert.
        /// </summary>
        public static void DisplayRange(SpellTemplate spell, SpellTemplateEffect effect, ICombatUnit caster,
            out int min, out int max)
        {
            int value = SpellUtils.CalculateEffectValue(effect, caster);
            min = value;
            max = value;
            IUnitStats stats = caster?.Stats;
            PowerShare share = PowerShareOf(spell, effect);
            switch (effect.Effect)
            {
                case SpellEffect.SchoolDamage:
                {
                    bool magical = SpellSchools.IsMagical(SpellSchools.OfDamageEffect(spell, effect));
                    int rolled = stats != null ? CombatFormulas.GetSpellDamageBase(stats, value, magical, share) : value;
                    CombatFormulas.VarianceBounds(rolled, VariancePercent(effect) / (float)PercentScale, out min, out max);
                    break;
                }
                case SpellEffect.Heal:
                {
                    int rolled = stats != null ? CombatFormulas.GetSpellHealBase(stats, value, share) : value;
                    CombatFormulas.VarianceBounds(rolled, VariancePercent(effect) / (float)PercentScale, out min, out max);
                    break;
                }
                case SpellEffect.ApplyAura:
                case SpellEffect.ApplyAreaAura:
                    if (IsPeriodicPayloadAura((AuraType)effect.Data1))
                    {
                        min = value > 0 ? value + PeriodicPowerBonus(spell, effect, caster) : value;
                        max = min * PeriodicTickCount(spell, caster);
                    }
                    break;
            }
        }

        /// <summary>
        /// Share of the caster's power the slot gets on top of its value: nothing when the spell
        /// carries <see cref="SpellAttributes.NoSpellBonus"/> (damage) or
        /// <see cref="SpellAttributes.NoHealBonus"/> (healing), otherwise what the tokens of its scale
        /// formula say (<see cref="SpellFormulaTokens.PowerShareOf"/>), so no stat counts twice.
        /// </summary>
        public static PowerShare PowerShareOf(SpellTemplate spell, SpellTemplateEffect effect)
        {
            if (spell != null)
            {
                SpellAttributes forbidding = IsHealingEffect(effect) ? SpellAttributes.NoHealBonus : SpellAttributes.NoSpellBonus;
                if ((spell.Attributes & forbidding) != 0)
                {
                    return PowerShare.None;
                }
            }
            return SpellFormulaTokens.PowerShareOf(effect.ScaleFormula);
        }

        private static bool IsHealingEffect(SpellTemplateEffect effect)
        {
            return effect.Effect == SpellEffect.Heal
                || (AuraFactory.IsApplyAuraEffect(effect.Effect) && (AuraType)effect.Data1 == AuraType.PeriodicHeal);
        }

        /// <summary>
        /// Power bonus of one tick of a periodic damage or heal aura: the bonus a direct hit of the
        /// caster gets (spell power on a magic school, attack power on the physical one, healing power
        /// on a heal) spread over the ticks of the duration. 0 for other auras and for auras without
        /// an end.
        /// </summary>
        public static int PeriodicPowerBonus(SpellTemplate spell, SpellTemplateEffect effect, ICombatUnit caster)
        {
            IUnitStats stats = caster?.Stats;
            if (stats == null || spell == null || spell.Interval <= 0 || !AuraFactory.IsApplyAuraEffect(effect.Effect)
                || SpellUtils.CalculateDuration(spell, caster) <= 0)
            {
                return 0;
            }
            PowerShare share = PowerShareOf(spell, effect);
            int directBonus;
            switch ((AuraType)effect.Data1)
            {
                case AuraType.PeriodicDamage:
                    directBonus = SpellSchools.IsMagical(spell.MagicRollSchool)
                        ? PowerRules.MagicDamageBonus(stats, share)
                        : PowerRules.PhysicalDamageBonus(stats, share);
                    break;
                case AuraType.PeriodicMeleeDamage:
                    directBonus = PowerRules.PhysicalDamageBonus(stats, share);
                    break;
                case AuraType.PeriodicHeal:
                    directBonus = PowerRules.HealingBonus(stats, share);
                    break;
                default:
                    return 0;
            }
            return PowerRules.PerTick(directBonus, PeriodicTickCount(spell, caster));
        }

        /// <summary>Anzahl der Ticks einer periodischen Aura ueber ihre Dauer, mindestens 1.</summary>
        public static int PeriodicTickCount(SpellTemplate spell, ICombatUnit caster)
        {
            if (spell == null || spell.Interval <= 0) { return 1; }
            return Mathf.Max(1, SpellUtils.CalculateDuration(spell, caster) / spell.Interval);
        }

        /// <summary>
        /// True fuer Aura-Typen, deren Betrag in <c>data2</c> steht und deren Misc-Feld
        /// <c>data3</c> ist: periodische Auren, Prozent-Auren ohne Maske und Absorb-Schilde
        /// (<c>data3</c> = Schul-Maske 31).
        /// </summary>
        public static bool AuraValueLivesInData2(AuraType auraType)
        {
            return IsPeriodicPayloadAura(auraType)
                || auraType == AuraType.AbsorbDamage
                || auraType == AuraType.ModifyMoveSpeedPct
                || auraType == AuraType.ModifyMeleeSpeedPct
                || auraType == AuraType.ModifyRangedSpeedPct
                || auraType == AuraType.ModifyHealingRecvPct;
        }

        /// <summary>True fuer periodische Aura-Typen mit Betrag je Tick (DoT, HoT, Mana).</summary>
        public static bool IsPeriodicPayloadAura(AuraType auraType)
        {
            return auraType == AuraType.PeriodicDamage
                || auraType == AuraType.PeriodicHeal
                || auraType == AuraType.PeriodicMeleeDamage
                || auraType == AuraType.PeriodicHealPct
                || auraType == AuraType.PeriodicRestoreMana
                || auraType == AuraType.PeriodicBurnMana
                || auraType == AuraType.PeriodicRestoreManaPct;
        }

        /// <summary>
        /// Eine periodische Aura mit positivem Grundwert tickt mit mindestens 1, auch wenn ihre
        /// Formel durch Ganzzahl-Division oder Offsets (Holy Wrath: "... -3") auf 0 faellt.
        /// </summary>
        private static int ClampPeriodicAuraMagnitude(SpellTemplateEffect effect, int evaluated, int baseValue)
        {
            if (evaluated > 0 || baseValue <= 0 || !AuraFactory.IsApplyAuraEffect(effect.Effect))
            {
                return evaluated;
            }
            return IsPeriodicPayloadAura((AuraType)effect.Data1) ? 1 : evaluated;
        }
    }
}
