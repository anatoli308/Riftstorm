using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.World;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Bestimmt die Ziele eines Effekt-Slots aus seinem <see cref="SpellTargetType"/>: Caster,
    /// Primaerziel oder alle passenden Einheiten einer Flaeche um Caster bzw. Zielpunkt.
    /// </summary>
    public static class SpellTargetResolver
    {
        // Kandidaten der Flaechen-Abfrage; innerhalb von Resolve gefuellt und wieder geleert.
        private static readonly Collider2D[] s_OverlapBuffer = new Collider2D[64];
        private static readonly DistanceToCenter s_ByDistance = new();

        /// <summary>
        /// Befuellt <paramref name="outBuffer"/> mit den Zielen des Slots:
        /// <list type="bullet">
        ///   <item><description>Self/None: der Caster.</description></item>
        ///   <item><description>Einzelziel-Typen und Flaechen ohne Radius: <paramref name="primary"/>.</description></item>
        ///   <item><description>UnitAreaSrc*: Einheiten bis zum Radius des Slots um den Caster.</description></item>
        ///   <item><description>UnitAreaDst*: dasselbe um den Boden-Zielpunkt, sonst um das Primaerziel, sonst um den Caster.</description></item>
        /// </list>
        /// Tote Einheiten fallen heraus; nur ein <see cref="SpellEffect.Resurrect"/>-Slot erhaelt
        /// sein totes Primaerziel. Flaechen filtern ueber <see cref="CombatRelations"/>; Radius und
        /// Obergrenze der Ziele gelten auf dem Rang des Casters (<see cref="SpellUtils.RadiusCells(SpellTemplate, SpellTemplateEffect, ICombatUnit)"/>,
        /// <see cref="SpellUtils.MaxTargets(SpellTemplate, ICombatUnit)"/>: 0 = unbegrenzt, sonst die naechsten am Zentrum).
        /// </summary>
        public static void Resolve(
            SpellTemplateEffect eff,
            ICombatUnit caster,
            SpellTemplate spell,
            ICombatUnit primary,
            CastDestination destination,
            List<ICombatUnit> outBuffer)
        {
            outBuffer.Clear();

            if (eff.TargetType == SpellTargetType.None || eff.TargetType == SpellTargetType.UnitCaster)
            {
                if (caster != null && !caster.IsDead) { outBuffer.Add(caster); }
                return;
            }

            if (!IsAreaTargetType(eff.TargetType) || eff.Radius <= 0)
            {
                if (primary != null && (!primary.IsDead || eff.Effect == SpellEffect.Resurrect)) { outBuffer.Add(primary); }
                return;
            }

            bool dstCentered = IsDstAreaTargetType(eff.TargetType);
            Vector3 centerPos;
            if (dstCentered && destination.HasValue)
            {
                centerPos = destination.Position;
            }
            else
            {
                ICombatUnit center = dstCentered ? (primary ?? caster) : caster;
                if (center == null) { return; }
                centerPos = center.Position;
            }

            // Ein ausdruecklich gewaehltes Ziel ist kein Versehen: fuer es gilt die Regel des gezielten Angriffs.
            ICombatUnit chosen = spell != null && !spell.IsSkillshot && SpellUtils.RequiresTarget(spell) ? primary : null;
            CollectArea(eff, caster, chosen, centerPos, SpellUtils.RadiusCells(spell, eff, caster), outBuffer);

            int cap = SpellUtils.MaxTargets(spell, caster);
            if (cap > 0 && outBuffer.Count > cap)
            {
                s_ByDistance.Center = centerPos;
                outBuffer.Sort(s_ByDistance);
                outBuffer.RemoveRange(cap, outBuffer.Count - cap);
            }
        }

        /// <summary>
        /// Sammelt die lebenden Einheiten, die der Caster laut <see cref="CombatRelations"/> mit einer
        /// Flaeche treffen darf und deren Position hoechstens
        /// <paramref name="radiusCells"/> Kartenzellen von <paramref name="centerPos"/> entfernt ist.
        /// </summary>
        private static void CollectArea(
            SpellTemplateEffect eff, ICombatUnit caster, ICombatUnit chosen, Vector3 centerPos, float radiusCells,
            List<ICombatUnit> outBuffer)
        {
            ContactFilter2D filter = new();
            filter.SetLayerMask(Physics2D.AllLayers);
            filter.useTriggers = true;
            // Der Overlap sammelt nur Kandidaten; die Reichweite wird in Zellen gemessen.
            int hits = Physics2D.OverlapCircle(
                centerPos, CellMapSpace.EnclosingWorldRadius(radiusCells), filter, s_OverlapBuffer);
            CandidateBufferWarning.ReportIfFull("Spell area targets", hits, s_OverlapBuffer.Length);
            bool wantFriendly = IsFriendlyAreaTargetType(eff.TargetType);
            bool wantHostile = IsHostileAreaTargetType(eff.TargetType);

            for (int i = 0; i < hits; i++)
            {
                Collider2D col = s_OverlapBuffer[i];
                s_OverlapBuffer[i] = null;
                if (col == null) { continue; }

                UnitStats stats = col.GetComponentInParent<UnitStats>();
                if (stats == null) { continue; }
                ICombatUnit candidate = stats;
                if (candidate.IsDead) { continue; }

                bool isChosen = ReferenceEquals(candidate, chosen);
                if (wantFriendly && !CombatRelations.MayHelpByArea(caster, candidate)) { continue; }
                if (wantHostile && !(isChosen ? CombatRelations.MayHarm(caster, candidate) : CombatRelations.MayHarmByArea(caster, candidate))) { continue; }
                if (CellMapSpace.CellDistance(candidate.Position - centerPos) > radiusCells) { continue; }

                if (!outBuffer.Contains(candidate)) { outBuffer.Add(candidate); }
            }
        }

        /// <summary>True fuer Ziel-Typen, die genau eine gewaehlte Einheit treffen.</summary>
        public static bool IsSingleUnitTargetType(SpellTargetType t)
            => t == SpellTargetType.UnitFriendly
            || t == SpellTargetType.UnitHostile
            || t == SpellTargetType.UnitAny;

        /// <summary>True fuer Flaechen um den Caster (<c>*AreaSrc*</c>) oder den Zielpunkt (<c>*AreaDst*</c>).</summary>
        public static bool IsAreaTargetType(SpellTargetType t)
            => t == SpellTargetType.UnitAreaSrcFriendly
            || t == SpellTargetType.UnitAreaSrcHostile
            || IsDstAreaTargetType(t);

        /// <summary>True fuer Flaechen um den Zielpunkt.</summary>
        public static bool IsDstAreaTargetType(SpellTargetType t)
            => t == SpellTargetType.UnitAreaDstFriendly
            || t == SpellTargetType.UnitAreaDstHostile
            || t == SpellTargetType.UnitAreaDstFriendlyFromDst
            || t == SpellTargetType.UnitAreaDstHostileFromDst;

        /// <summary>True fuer Ziel-Typen, die nur Gegner treffen (Einzelziel oder Flaeche).</summary>
        public static bool IsHostileTargetType(SpellTargetType t)
            => t == SpellTargetType.UnitHostile || IsHostileAreaTargetType(t);

        /// <summary>True fuer Ziel-Typen, die nur den Caster oder Verbuendete treffen (Einzelziel oder Flaeche).</summary>
        public static bool IsFriendlyTargetType(SpellTargetType t)
            => t == SpellTargetType.UnitFriendly || t == SpellTargetType.UnitCaster || IsFriendlyAreaTargetType(t);

        private static bool IsFriendlyAreaTargetType(SpellTargetType t)
            => t == SpellTargetType.UnitAreaSrcFriendly
            || t == SpellTargetType.UnitAreaDstFriendly
            || t == SpellTargetType.UnitAreaDstFriendlyFromDst;

        private static bool IsHostileAreaTargetType(SpellTargetType t)
            => t == SpellTargetType.UnitAreaSrcHostile
            || t == SpellTargetType.UnitAreaDstHostile
            || t == SpellTargetType.UnitAreaDstHostileFromDst;

        /// <summary>
        /// Groesster Flaechen-Radius in Kartenzellen, den der Spell fuer <paramref name="caster"/> um
        /// seinen Zielpunkt wirkt (<c>UnitAreaDst*</c>-Slots, auf dem Rang des Casters). 0, wenn kein
        /// Slot eine solche Flaeche hat. Clients zeichnen damit das Boden-Reticle.
        /// </summary>
        public static float DestinationAreaRadiusCells(SpellTemplate spell, ICombatUnit caster)
        {
            if (spell == null) { return 0f; }
            int rank = SpellRankRules.RankOf(caster, spell.Entry);
            float radius = 0f;
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                SpellTemplateEffect eff = spell.GetEffect(slot);
                if (eff.IsActive && IsDstAreaTargetType(eff.TargetType))
                {
                    radius = Mathf.Max(radius, SpellUtils.RadiusCells(spell, eff, rank));
                }
            }
            return radius;
        }

        /// <summary>Sortiert Einheiten aufsteigend nach Zell-Distanz zu <see cref="Center"/>.</summary>
        private sealed class DistanceToCenter : IComparer<ICombatUnit>
        {
            public Vector3 Center;

            public int Compare(ICombatUnit a, ICombatUnit b)
            {
                float da = CellMapSpace.CellDistance(a.Position - Center);
                float db = CellMapSpace.CellDistance(b.Position - Center);
                return da.CompareTo(db);
            }
        }
    }
}
