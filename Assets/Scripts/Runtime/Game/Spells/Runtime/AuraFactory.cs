using Riftstorm.Game.Combat;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Baut <see cref="Aura"/>n aus den Effekt-Slots eines <see cref="SpellTemplate"/>. Jede
    /// gebaute Aura traegt genau den angefragten Slot; <see cref="AuraManager.ApplyAura"/>
    /// fuehrt die Slots desselben Spells am Traeger zu einer Aura zusammen.
    /// </summary>
    public static class AuraFactory
    {
        /// <summary>True fuer die Effekte, die eine Aura anlegen.</summary>
        public static bool IsApplyAuraEffect(SpellEffect effect)
            => effect == SpellEffect.ApplyAura || effect == SpellEffect.ApplyAreaAura;

        /// <summary>
        /// Baut die Aura fuer Slot <paramref name="oneBasedEffectIndex"/> von
        /// <paramref name="spell"/>. Liefert <c>null</c>, wenn der Slot keine Aura anlegt.
        /// </summary>
        /// <param name="caster">Caster; <c>null</c> fuer Auren ohne Quelle.</param>
        /// <param name="spell">Quell-Spell.</param>
        /// <param name="oneBasedEffectIndex">Effekt-Slot (1-basiert).</param>
        public static Aura Create(ICombatUnit caster, SpellTemplate spell, int oneBasedEffectIndex)
        {
            SpellTemplateEffect eff = spell.GetEffect(oneBasedEffectIndex);
            if (!eff.IsActive || !IsApplyAuraEffect(eff.Effect))
            {
                return null;
            }

            Aura aura = new()
            {
                SourceSpellEntry = spell.Entry,
                CasterGuid = caster != null ? caster.Guid : 0UL,
                CachedCaster = caster as UnitStats,
                School = SpellSchools.Normalize(spell.MagicRollSchool),
                MaxDurationMs = SpellUtils.CalculateDuration(spell, caster),
                MaxStacks = spell.StackAmount > 0 ? spell.StackAmount : 1,
                DispelType = spell.Dispel,
                InterruptFlags = (AuraInterruptFlag)spell.AuraInterruptFlags,
                Flags = FlagsOf(spell, eff),
            };

            AuraEffect effect = CreateEffect(caster, spell, eff);
            aura.Effects.Add(effect);
            AuraAbsorbPool.Refill(aura);
            aura.InterruptFlags |= AuraInterruptRules.ImpliedBy(MechanicMasks.MechanicOf(effect));
            return aura;
        }

        private static AuraFlags FlagsOf(SpellTemplate spell, SpellTemplateEffect eff)
        {
            AuraFlags flags = AuraFlags.None;
            if (eff.Positive)
            {
                flags |= AuraFlags.Positive;
            }
            if (spell.IsPassive)
            {
                flags |= AuraFlags.Passive;
            }
            if ((spell.Attributes & SpellAttributes.PersistsThroughDeath) != 0)
            {
                flags |= AuraFlags.Persistent;
            }
            return flags;
        }

        private static AuraEffect CreateEffect(ICombatUnit caster, SpellTemplate spell, SpellTemplateEffect eff)
        {
            // Welches Datenfeld den Betrag traegt, haengt vom Aura-Typ ab (SpellEffectValueRules).
            int baseValue = SpellUtils.CalculateEffectValue(eff, caster);
            if (baseValue > 0)
            {
                baseValue += SpellEffectValueRules.PeriodicPowerBonus(spell, eff, caster);
            }
            AuraType auraType = (AuraType)eff.Data1;
            bool isProc = auraType == AuraType.Proc;
            int rank = SpellRankRules.RankOf(caster, spell.Entry);
            return new AuraEffect
            {
                Slot = eff.Index,
                Effect = eff.Effect,
                AuraType = auraType,
                BaseValue = baseValue,
                MiscValue = SpellUtils.GetAuraMiscValue(eff),
                // Jeder Stack addiert den vollen Wert: BaseValue + PerStackValue * (Stacks - 1).
                PerStackValue = baseValue,
                PeriodicIntervalMs = spell.Interval,
                ProcType = isProc ? (ProcType)eff.Data3 : ProcType.None,
                Proc = isProc ? spell.GetProc(eff.Index).AtRank(spell, rank) : SpellProcData.None,
                SourceRank = rank,
            };
        }
    }
}
