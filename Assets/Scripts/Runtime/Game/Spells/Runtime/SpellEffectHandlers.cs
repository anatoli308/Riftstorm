using Riftstorm.Game.Combat;

namespace Riftstorm.Game.Spells
{
    /// <summary>Alles, was ein Effekt-Handler ueber die laufende Anwendung eines Slots auf ein Ziel wissen muss.</summary>
    public readonly struct SpellEffectContext
    {
        /// <summary>Einheit, die den Spell wirkt.</summary>
        public readonly ICombatUnit Caster;
        /// <summary>Der Spell des Slots.</summary>
        public readonly SpellTemplate Spell;
        /// <summary>Aufgeloestes Ziel dieses Slots.</summary>
        public readonly ICombatUnit Target;
        /// <summary>Der Effekt-Slot.</summary>
        public readonly SpellTemplateEffect Effect;
        /// <summary>Boden-Zielpunkt des Casts, falls vorhanden.</summary>
        public readonly CastDestination Destination;

        /// <summary>Erzeugt den Kontext einer Effekt-Anwendung.</summary>
        public SpellEffectContext(
            ICombatUnit caster, SpellTemplate spell, ICombatUnit target, SpellTemplateEffect effect, CastDestination destination)
        {
            Caster = caster;
            Spell = spell;
            Target = target;
            Effect = effect;
            Destination = destination;
        }
    }

    /// <summary>Summen, die ein Cast an Schaden und Heilung angerichtet hat.</summary>
    public struct SpellEffectTotals
    {
        /// <summary>Summe des Schadens.</summary>
        public int Damage;
        /// <summary>Summe der Heilung.</summary>
        public int Healing;
    }

    /// <summary>Wendet einen Effekt-Slot auf ein Ziel an.</summary>
    public delegate void SpellEffectHandler(in SpellEffectContext context, ref SpellEffectTotals totals);

    /// <summary>
    /// Zuordnung Effekt-Typ zu Handler. Genau die Typen aus <see cref="SpellEffectSupport.Supported"/>
    /// haben einen Handler (per Test abgesichert); alle anderen Effekte fuehrt der Server nicht aus.
    /// </summary>
    public static class SpellEffectHandlers
    {
        private const int TableSize = 64;

        private static readonly SpellEffectHandler[] s_Handlers = BuildTable();

        /// <summary>Handler fuer <paramref name="effect"/> oder <c>null</c>, wenn der Effekt nicht ausfuehrbar ist.</summary>
        public static SpellEffectHandler Find(SpellEffect effect)
        {
            int index = (int)effect;
            return index >= 0 && index < TableSize ? s_Handlers[index] : null;
        }

        private static SpellEffectHandler[] BuildTable()
        {
            SpellEffectHandler[] table = new SpellEffectHandler[TableSize];
            table[(int)SpellEffect.SchoolDamage] = SpellDamageEffects.SchoolDamage;
            table[(int)SpellEffect.WeaponDamage] = SpellDamageEffects.WeaponDamage;
            table[(int)SpellEffect.MeleeAtk] = SpellDamageEffects.WeaponAttack;
            table[(int)SpellEffect.RangedAtk] = SpellDamageEffects.WeaponAttack;
            table[(int)SpellEffect.ManaBurn] = SpellDamageEffects.ManaBurn;
            table[(int)SpellEffect.Heal] = SpellRestoreEffects.Heal;
            table[(int)SpellEffect.HealPct] = SpellRestoreEffects.HealPct;
            table[(int)SpellEffect.RestoreMana] = SpellRestoreEffects.RestoreMana;
            table[(int)SpellEffect.RestoreManaPct] = SpellRestoreEffects.RestoreManaPct;
            table[(int)SpellEffect.Resurrect] = SpellRestoreEffects.Resurrect;
            table[(int)SpellEffect.ApplyAura] = SpellAuraEffects.ApplyAura;
            table[(int)SpellEffect.ApplyAreaAura] = SpellAuraEffects.ApplyAura;
            table[(int)SpellEffect.Dispel] = SpellAuraEffects.Dispel;
            table[(int)SpellEffect.InterruptCast] = SpellAuraEffects.InterruptCast;
            table[(int)SpellEffect.Threat] = SpellAuraEffects.Threat;
            table[(int)SpellEffect.Teleport] = SpellMovementEffects.Teleport;
            table[(int)SpellEffect.TeleportForward] = SpellMovementEffects.TeleportForward;
            table[(int)SpellEffect.KnockBack] = SpellMovementEffects.KnockBack;
            table[(int)SpellEffect.PullTo] = SpellMovementEffects.PullTo;
            table[(int)SpellEffect.Charge] = SpellMovementEffects.Charge;
            table[(int)SpellEffect.SlideFrom] = SpellMovementEffects.SlideFrom;
            table[(int)SpellEffect.TriggerSpell] = SpellExecutor.TriggerSpell;
            ReportDisagreement(table);
            return table;
        }

        /// <summary>Meldet jeden Unterschied zwischen der Handler-Tabelle und <see cref="SpellEffectSupport.Supported"/>.</summary>
        private static void ReportDisagreement(SpellEffectHandler[] table)
        {
            for (int index = 0; index < table.Length; index++)
            {
                SpellEffect effect = (SpellEffect)index;
                if ((table[index] != null) != SpellEffectSupport.IsSupported(effect))
                {
                    UnityEngine.Debug.LogError(
                        $"[SpellEffectHandlers] Effekt {effect}: Handler-Tabelle und SpellEffectSupport.Supported stimmen nicht ueberein.");
                }
            }
        }
    }
}
