using System;
using System.Collections.Generic;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Die Effekt-Typen, die der Server ausfuehren kann. Einzige Liste dafuer: der
    /// <see cref="SpellExecutor"/> fuehrt nur diese Typen aus (<see cref="SpellEffectHandlers"/>
    /// haelt zu jedem einen Handler), <see cref="SpellCaster"/> lehnt Spells ohne einen solchen
    /// Effekt ab und das Spellbook blendet sie aus.
    /// </summary>
    public static class SpellEffectSupport
    {
        private static readonly SpellEffect[] s_Supported =
        {
            SpellEffect.SchoolDamage,
            SpellEffect.Teleport,
            SpellEffect.ApplyAura,
            SpellEffect.ApplyAreaAura,
            SpellEffect.Heal,
            SpellEffect.Resurrect,
            SpellEffect.RestoreMana,
            SpellEffect.Dispel,
            SpellEffect.WeaponDamage,
            SpellEffect.ManaBurn,
            SpellEffect.Threat,
            SpellEffect.InterruptCast,
            SpellEffect.TriggerSpell,
            SpellEffect.KnockBack,
            SpellEffect.HealPct,
            SpellEffect.RestoreManaPct,
            SpellEffect.TeleportForward,
            SpellEffect.MeleeAtk,
            SpellEffect.RangedAtk,
            SpellEffect.Charge,
            SpellEffect.SlideFrom,
            SpellEffect.PullTo,
        };

        /// <summary>Alle ausfuehrbaren Effekt-Typen.</summary>
        public static IReadOnlyList<SpellEffect> Supported => s_Supported;

        /// <summary>True, wenn der Server <paramref name="effect"/> ausfuehren kann.</summary>
        public static bool IsSupported(SpellEffect effect)
        {
            return Array.IndexOf(s_Supported, effect) >= 0;
        }

        /// <summary>
        /// True, wenn mindestens ein Effekt-Slot von <paramref name="spell"/> ausfuehrbar ist. Ein
        /// Spell ohne solchen Slot (Illusion Gate, Loot, Platzhalter ohne Effekt) bewirkt nichts
        /// und wird deshalb weder gecastet noch im Spellbook gezeigt.
        /// </summary>
        public static bool HasSupportedEffect(SpellTemplate spell)
        {
            if (spell == null) { return false; }
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                if (IsSupported(spell.GetEffect(slot).Effect)) { return true; }
            }
            return false;
        }
    }
}
