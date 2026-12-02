using Riftstorm.Game.Combat;
using Riftstorm.Game.World;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Handler der Bewegungs-Effekte: Teleport, TeleportForward, KnockBack, PullTo, Charge,
    /// SlideFrom. Distanzen (<c>data1</c>) stehen in Kartenzellen, <c>data2</c> ist die Dauer in ms.
    /// </summary>
    internal static class SpellMovementEffects
    {
        private const float MinDistanceSqr = 1e-4f;
        private const float DefaultPushSeconds = 0.25f;
        private const float DefaultPullSeconds = 0.3f;
        private const float DefaultChargeSeconds = 0.35f;
        private const float MsPerSecond = 1000f;

        /// <summary><see cref="SpellEffect.Teleport"/>: Caster springt zum Boden-Zielpunkt (auf die Spell-Reichweite begrenzt), sonst zum Ziel.</summary>
        internal static void Teleport(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            ICombatUnit caster = context.Caster;
            Vector3 destination = context.Destination.HasValue
                ? SpellExecutor.ClampToSpellRange(caster, context.Spell, context.Destination).Position
                : context.Target.Position;
            if ((destination - caster.Position).sqrMagnitude < MinDistanceSqr) { return; }
            caster.ServerTeleportTo(destination);
        }

        /// <summary><see cref="SpellEffect.TeleportForward"/>: Caster blinkt <c>data1</c> Zellen in Blickrichtung.</summary>
        internal static void TeleportForward(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            ICombatUnit caster = context.Caster;
            float cells = SpellUtils.TilesToCells(context.Effect.Data1);
            if (cells <= 0f) { return; }
            Vector3 offset = CellMapSpace.OffsetAlong(caster.Forward, cells);
            caster.ServerTeleportTo(caster.Position + offset);
        }

        /// <summary><see cref="SpellEffect.KnockBack"/>: Ziel wird <c>data1</c> Zellen vom Caster weggeschoben.</summary>
        internal static void KnockBack(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            float cells = SpellUtils.TilesToCells(context.Effect.Data1);
            if (cells <= 0f) { return; }
            Vector3 direction = context.Target.Position - context.Caster.Position;
            if (direction.sqrMagnitude < MinDistanceSqr) { direction = context.Caster.Forward; }
            ApplyImpulse(context.Target, direction, cells, DurationSeconds(context.Effect, DefaultPushSeconds));
        }

        /// <summary><see cref="SpellEffect.PullTo"/>: Ziel wird <c>data1</c> Zellen zum Caster gezogen.</summary>
        internal static void PullTo(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            float cells = SpellUtils.TilesToCells(context.Effect.Data1);
            Vector3 direction = context.Caster.Position - context.Target.Position;
            if (cells <= 0f || direction.sqrMagnitude < MinDistanceSqr) { return; }
            ApplyImpulse(context.Target, direction, cells, DurationSeconds(context.Effect, DefaultPullSeconds));
        }

        /// <summary><see cref="SpellEffect.Charge"/>: Caster stuermt zum Ziel, mit <c>data1</c> &gt; 0 hoechstens so viele Zellen.</summary>
        internal static void Charge(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            Vector3 direction = context.Target.Position - context.Caster.Position;
            float distanceCells = CellMapSpace.CellDistance(direction);
            if (distanceCells < MinDistanceSqr) { return; }
            float cells = context.Effect.Data1 > 0
                ? Mathf.Min(distanceCells, SpellUtils.TilesToCells(context.Effect.Data1))
                : distanceCells;
            ApplyImpulse(context.Caster, direction, cells, DurationSeconds(context.Effect, DefaultChargeSeconds));
        }

        /// <summary><see cref="SpellEffect.SlideFrom"/>: Caster gleitet <c>data1</c> Zellen in Blickrichtung.</summary>
        internal static void SlideFrom(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            float cells = SpellUtils.TilesToCells(context.Effect.Data1);
            if (cells <= 0f) { return; }
            ApplyImpulse(context.Caster, context.Caster.Forward, cells, DurationSeconds(context.Effect, DefaultPushSeconds));
        }

        /// <summary>True, wenn ein aktiver Slot von <paramref name="spell"/> ein <see cref="SpellEffect.Charge"/> ist.</summary>
        internal static bool HasChargeEffect(SpellTemplate spell)
        {
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                if (spell.GetEffect(slot).Effect == SpellEffect.Charge) { return true; }
            }
            return false;
        }

        private static float DurationSeconds(SpellTemplateEffect effect, float fallbackSeconds)
        {
            return effect.Data2 > 0 ? effect.Data2 / MsPerSecond : fallbackSeconds;
        }

        /// <summary>Bewegt <paramref name="unit"/> per Impuls um <paramref name="cells"/> Kartenzellen entlang <paramref name="direction"/>.</summary>
        private static void ApplyImpulse(ICombatUnit unit, Vector3 direction, float cells, float durationSeconds)
        {
            Vector2 offset = CellMapSpace.OffsetAlong(direction, cells);
            unit.ServerApplyImpulse(offset, offset.magnitude, durationSeconds);
        }
    }
}
