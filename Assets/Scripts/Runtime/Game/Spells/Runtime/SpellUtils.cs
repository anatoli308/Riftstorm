using Riftstorm.Game.Combat;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Progression;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Klassifikations-Helfer auf <see cref="SpellTemplate"/>. Stateless,
    /// allokationsfrei. Bewusst minimal — Formel-Evaluator und Mana-Berechnung
    /// kommen erst, wenn ein konkreter Spell sie wirklich braucht (YAGNI).
    /// </summary>
    public static class SpellUtils
    {
        /// <summary>Source-Pixel pro Unity-Weltunit.</summary>
        /// <remarks>
        /// 64 px / m (gleiche Konvention wie <c>NpcController</c>-Movement).
        /// </remarks>
        public const float PixelsPerMeter = 64f;

        /// <summary>
        /// Source-Pixel-Range zu Kartenzellen. Entlang der Bildschirm-Horizontalen
        /// entspricht die Reichweite weiterhin <c>rangePixels / 64</c> Weltunits.
        /// </summary>
        public static float RangeToCells(float rangePixels)
            => rangePixels / PixelsPerMeter / CellMapSpace.WorldUnitsPerCellHorizontal;

        /// <summary>
        /// Groesste Reichweite von <paramref name="spell"/> fuer <paramref name="caster"/> in Kartenzellen,
        /// auf dem Rang des Casters; 0 fuer einen Spell ohne Reichweite. Server-Validierung, Projektile,
        /// Zielpunkt-Begrenzung und die Anzeigen des Owners lesen diesen Wert. <c>range_min</c> skaliert nicht.
        /// </summary>
        public static float RangeCells(SpellTemplate spell, ICombatUnit caster)
        {
            return spell == null ? 0f : RangeCells(spell, SpellRankRules.RankOf(caster, spell.Entry));
        }

        /// <summary>
        /// Reichweite wie <see cref="RangeCells(SpellTemplate, ICombatUnit)"/>, auf dem Rang <paramref name="rank"/>:
        /// <see cref="SpellTemplate.Range"/> mal Rang-Schritt <see cref="RankProperty.Range"/>.
        /// </summary>
        public static float RangeCells(SpellTemplate spell, int rank)
        {
            if (spell == null || spell.Range <= 0f) { return 0f; }
            return RangeToCells(spell.Range) * SpellRankScaling.Factor(spell, RankProperty.Range, rank);
        }

        /// <summary>
        /// Flaechen-Radius des Slots <paramref name="effect"/> fuer <paramref name="caster"/> in Kartenzellen,
        /// auf dem Rang des Casters; 0 fuer einen Slot ohne Radius.
        /// </summary>
        public static float RadiusCells(SpellTemplate spell, SpellTemplateEffect effect, ICombatUnit caster)
        {
            int rank = spell != null ? SpellRankRules.RankOf(caster, spell.Entry) : SpellRankRules.DefaultRank;
            return RadiusCells(spell, effect, rank);
        }

        /// <summary>
        /// Radius wie <see cref="RadiusCells(SpellTemplate, SpellTemplateEffect, ICombatUnit)"/>, auf dem Rang
        /// <paramref name="rank"/>: <see cref="SpellTemplateEffect.Radius"/> mal Rang-Schritt <see cref="RankProperty.Radius"/>.
        /// </summary>
        public static float RadiusCells(SpellTemplate spell, SpellTemplateEffect effect, int rank)
        {
            if (effect.Radius <= 0) { return 0f; }
            return effect.Radius * SpellRankScaling.Factor(spell, RankProperty.Radius, rank);
        }

        /// <summary>
        /// Obergrenze der Ziele einer Flaeche fuer <paramref name="caster"/> auf dessen Rang; 0 = unbegrenzt.
        /// </summary>
        public static int MaxTargets(SpellTemplate spell, ICombatUnit caster)
        {
            return spell == null ? 0 : MaxTargets(spell, SpellRankRules.RankOf(caster, spell.Entry));
        }

        /// <summary>
        /// Obergrenze wie <see cref="MaxTargets(SpellTemplate, ICombatUnit)"/>, auf dem Rang <paramref name="rank"/>:
        /// <see cref="SpellTemplate.MaxTargets"/> plus <see cref="SpellRankScaling.AdditionalTargets"/>. Ein Spell
        /// ohne Obergrenze (0) bleibt unbegrenzt.
        /// </summary>
        public static int MaxTargets(SpellTemplate spell, int rank)
        {
            if (spell == null || spell.MaxTargets <= 0) { return 0; }
            return spell.MaxTargets + SpellRankScaling.AdditionalTargets(spell, rank);
        }

        /// <summary>
        /// Kartenzellen pro FLARE-Tile. Movement-Effekte
        /// (KnockBack/PullTo/Charge/SlideFrom/TeleportForward) fuehren ihr
        /// <c>Data1</c> in der Source-Datentabelle in Tiles (kleine Ganzzahlen
        /// 1-4), nicht in Pixeln. Ein Tile ist eine Kartenzelle.
        /// </summary>
        public const float CellsPerTile = 1f;

        /// <summary>FLARE-Tile-Distanz zu Kartenzellen (1 Tile = 1 Zelle).</summary>
        public static float TilesToCells(float tiles) => tiles * CellsPerTile;

        /// <summary>
        /// Logische Source-Engine-Framerate, gegen die Projectile-Speeds
        /// kalibriert sind. FLARE und vergleichbare 2D-Engines speichern
        /// <c>speed</c> als <i>Pixel pro logischem Frame</i> bei 60 fps.
        /// </summary>
        public const float SourceFramesPerSecond = 60f;

        /// <summary>
        /// Konvertiert eine Source-Projectile-Geschwindigkeit
        /// (<see cref="SpellTemplate.Speed"/>, Einheit: Pixel pro 60-fps-Frame)
        /// in Unity-Meter/Sekunde. Liefert <c>0</c>, wenn der Eingabewert
        /// nicht positiv ist (Spell ist dann nicht als Projectile zu behandeln).
        /// </summary>
        public static float ProjectileSpeedToMps(float speedPixelsPerFrame)
        {
            if (speedPixelsPerFrame <= 0f) { return 0f; }
            return speedPixelsPerFrame * SourceFramesPerSecond / PixelsPerMeter;
        }

        /// <summary>True wenn <see cref="SpellTemplate.CastTime"/> == 0.</summary>
        public static bool IsInstant(SpellTemplate spell) => spell != null && spell.CastTime <= 0;

        /// <summary>True wenn mindestens ein Effekt-Slot einen Radius > 0 hat.</summary>
        public static bool IsAoE(SpellTemplate spell)
        {
            if (spell == null) { return false; }
            return spell.Effect1Radius > 0 || spell.Effect2Radius > 0 || spell.Effect3Radius > 0;
        }

        /// <summary>True wenn der Spell ausschliesslich auf den Caster wirkt.</summary>
        public static bool IsSelfOnly(SpellTemplate spell)
        {
            if (spell == null) { return false; }
            return AllActiveTargetsAre(spell, SpellTargetType.UnitCaster);
        }

        /// <summary>True wenn der Spell ein explizites Ziel benoetigt.</summary>
        public static bool RequiresTarget(SpellTemplate spell)
        {
            if (spell == null) { return false; }
            return AnyActiveTargetMatches(spell, IsExplicitTargetType);
        }

        /// <summary>True wenn der Spell auf verbuendete Einheiten wirken kann.</summary>
        public static bool CanTargetFriendly(SpellTemplate spell)
        {
            if (spell == null) { return false; }
            return AnyActiveTargetMatches(spell, IsFriendlyTarget);
        }

        /// <summary>True wenn der Spell auf feindliche Einheiten wirken kann.</summary>
        public static bool CanTargetHostile(SpellTemplate spell)
        {
            if (spell == null) { return false; }
            return AnyActiveTargetMatches(spell, IsHostileTarget);
        }

        /// <summary>True wenn mindestens ein Effekt-Slot Schaden verursacht.</summary>
        public static bool IsDamageSpell(SpellTemplate spell)
            => spell != null && spell.IsOffensive;

        /// <summary>True wenn mindestens ein Effekt-Slot heilt.</summary>
        public static bool IsHealSpell(SpellTemplate spell)
        {
            if (spell == null) { return false; }
            return spell.Effect1 == SpellEffect.Heal || spell.Effect1 == SpellEffect.HealPct
                || spell.Effect2 == SpellEffect.Heal || spell.Effect2 == SpellEffect.HealPct
                || spell.Effect3 == SpellEffect.Heal || spell.Effect3 == SpellEffect.HealPct;
        }

        /// <summary>True wenn mindestens ein Effekt-Slot eine Aura appliziert.</summary>
        public static bool IsAuraSpell(SpellTemplate spell)
        {
            if (spell == null) { return false; }
            return IsApplyAura(spell.Effect1) || IsApplyAura(spell.Effect2) || IsApplyAura(spell.Effect3);
        }

        /// <summary>
        /// Bestimmt die Mana-Kosten auf dem Rang des Casters. Wertet <see cref="SpellTemplate.ManaFormula"/>
        /// per <see cref="SpellFormulaEvaluator"/> aus (Variablen <c>clvl</c>,
        /// <c>splvl</c>, plus Caster-Stats falls in der Formel referenziert).
        /// Addiert <see cref="SpellTemplate.ManaPct"/> Prozent des Mana-Maximums; auf die Summe wirkt
        /// der Rang-Schritt <see cref="RankProperty.ManaCost"/> (<see cref="SpellRankScaling"/>). Der
        /// Grundangriff einer Einheit (<see cref="ICombatUnit.IsFreeBasicAttack"/>) kostet nichts.
        /// </summary>
        public static int CalculateManaCost(SpellTemplate spell, ICombatUnit caster)
        {
            return spell == null ? 0 : CalculateManaCost(spell, caster, SpellRankRules.RankOf(caster, spell.Entry));
        }

        /// <summary>Mana-Kosten wie <see cref="CalculateManaCost(SpellTemplate, ICombatUnit)"/>, auf dem Rang <paramref name="rank"/>.</summary>
        public static int CalculateManaCost(SpellTemplate spell, ICombatUnit caster, int rank)
        {
            if (spell == null) { return 0; }
            if (caster != null && caster.IsFreeBasicAttack(spell.Entry)) { return 0; }
            int flat = 0;
            if (!string.IsNullOrEmpty(spell.ManaFormula))
            {
                flat = SpellFormulaEvaluator.Evaluate(spell.ManaFormula, BuildContextAtRank(caster, rank));
            }
            if (spell.ManaPct > 0f && caster != null)
            {
                flat += Mathf.RoundToInt(caster.MaxMana * (spell.ManaPct / 100f));
            }
            return SpellRankScaling.Scale(spell, RankProperty.ManaCost, rank, Mathf.Max(0, flat));
        }

        /// <summary>
        /// Lebens-Kosten eines Casts: <see cref="SpellTemplate.HealthCost"/> plus
        /// <see cref="SpellTemplate.HealthPctCost"/> Prozent des maximalen Lebens.
        /// </summary>
        public static int CalculateHealthCost(SpellTemplate spell, ICombatUnit caster)
        {
            if (spell == null) { return 0; }
            int cost = spell.HealthCost;
            if (spell.HealthPctCost > 0f && caster != null && caster.MaxHealth > 0)
            {
                cost += Mathf.RoundToInt(caster.MaxHealth * (spell.HealthPctCost / 100f));
            }
            return Mathf.Max(0, cost);
        }

        /// <summary>
        /// Wert eines Effekt-Slots fuer <paramref name="caster"/>: Level, Spell-Rang und Attribute
        /// des Casters gehen in die <c>scale_formula</c> ein. Welches Datenfeld der Grundwert ist
        /// und was ohne Formel gilt, steht in <see cref="SpellEffectValueRules"/>. Streuung und
        /// Minderung kommen erst in <c>CombatFormulas</c> dazu.
        /// </summary>
        public static int CalculateEffectValue(SpellTemplateEffect eff, ICombatUnit caster)
        {
            return SpellEffectValueRules.Evaluate(eff, BuildContext(caster, eff.SpellEntry));
        }

        /// <summary>Wert eines Effekt-Slots wie <see cref="CalculateEffectValue(SpellTemplateEffect, ICombatUnit)"/>, auf dem Rang <paramref name="rank"/>.</summary>
        public static int CalculateEffectValue(SpellTemplateEffect eff, ICombatUnit caster, int rank)
        {
            return SpellEffectValueRules.Evaluate(eff, BuildContextAtRank(caster, rank));
        }

        /// <summary>Misc-Wert eines Aura-Effekts, siehe <see cref="SpellEffectValueRules.AuraMiscValue"/>.</summary>
        public static long GetAuraMiscValue(SpellTemplateEffect eff) => SpellEffectValueRules.AuraMiscValue(eff);

        /// <summary>
        /// Liefert die Aura-/Effekt-Dauer in Millisekunden auf dem Rang des Casters. Bevorzugt
        /// <see cref="SpellTemplate.DurationFormula"/> (mit Caster-Kontext, <c>value</c> =
        /// <see cref="SpellTemplate.Duration"/>); faellt sonst auf den statischen
        /// <see cref="SpellTemplate.Duration"/> zurueck. Auf das Ergebnis wirkt der Rang-Schritt
        /// <see cref="RankProperty.Duration"/> (<see cref="SpellRankScaling"/>). Rueckgabe <c>0</c>
        /// bedeutet permanent (kein Ablauf).
        /// </summary>
        public static int CalculateDuration(SpellTemplate spell, ICombatUnit caster)
        {
            return spell == null ? 0 : CalculateDuration(spell, caster, SpellRankRules.RankOf(caster, spell.Entry));
        }

        /// <summary>Dauer wie <see cref="CalculateDuration(SpellTemplate, ICombatUnit)"/>, auf dem Rang <paramref name="rank"/>.</summary>
        public static int CalculateDuration(SpellTemplate spell, ICombatUnit caster, int rank)
        {
            if (spell == null) { return 0; }
            int duration = Mathf.Max(0, spell.Duration);
            if (!string.IsNullOrEmpty(spell.DurationFormula))
            {
                int evaluated = SpellFormulaEvaluator.Evaluate(
                    spell.DurationFormula, BuildContextAtRank(caster, rank, duration));
                if (evaluated > 0) { duration = evaluated; }
            }
            return SpellRankScaling.Scale(spell, RankProperty.Duration, rank, duration);
        }

        // ---------------------------------------------------------------------

        /// <summary>
        /// Baut den Formel-Kontext aus dem Caster: Level, Rang von <paramref name="spellEntry"/>,
        /// Attribute und Power-Werte. Ohne Caster gelten Level 0, <see cref="SpellRankRules.DefaultRank"/>
        /// und Werte 0.
        /// </summary>
        internal static SpellFormulaContext BuildContext(ICombatUnit caster, int spellEntry, int value = 0)
        {
            return BuildContextAtRank(caster, SpellRankRules.RankOf(caster, spellEntry), value);
        }

        /// <summary>
        /// Formel-Kontext wie <see cref="BuildContext"/>, mit <paramref name="rank"/> als <c>splvl</c>.
        /// Die Werte sind die effektiven des Casters (Basis, verteilte Punkte, Ausruestung, Auren).
        /// </summary>
        internal static SpellFormulaContext BuildContextAtRank(ICombatUnit caster, int rank, int value = 0)
        {
            int splvl = SpellRankRules.Clamp(rank);
            IUnitStats s = caster?.Stats;
            if (s == null) { return new SpellFormulaContext(caster?.Level ?? 0, splvl, value); }
            return new SpellFormulaContext(
                clvl: caster.Level,
                splvl: splvl,
                value: value,
                str: s.Strength,
                intStat: s.Intelligence,
                wil: s.Willpower,
                // Das Formel-Token CUR ist das Attribut Courage.
                cur: s.Courage,
                agi: s.Agility,
                frt: s.Fortitude,
                ap: s.AttackPower,
                rp: s.RangedPower,
                sp: s.SpellPower,
                healP: s.HealingPower);
        }

        // ---------------------------------------------------------------------

        static bool IsApplyAura(SpellEffect e)
            => e == SpellEffect.ApplyAura || e == SpellEffect.ApplyAreaAura;

        static bool AllActiveTargetsAre(SpellTemplate spell, SpellTargetType type)
        {
            bool anyActive = false;
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                SpellTemplateEffect e = spell.GetEffect(slot);
                if (!e.IsActive) { continue; }
                anyActive = true;
                if (e.TargetType != type) { return false; }
            }
            return anyActive;
        }

        delegate bool TargetTypePredicate(SpellTargetType t);

        static bool AnyActiveTargetMatches(SpellTemplate spell, TargetTypePredicate predicate)
        {
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                SpellTemplateEffect e = spell.GetEffect(slot);
                if (!e.IsActive) { continue; }
                if (predicate(e.TargetType)) { return true; }
            }
            return false;
        }

        static bool IsExplicitTargetType(SpellTargetType t)
            => t == SpellTargetType.UnitFriendly
            || t == SpellTargetType.UnitHostile
            || t == SpellTargetType.UnitAny
            || t == SpellTargetType.TargetGameObject
            || t == SpellTargetType.TargetItem;

        static bool IsFriendlyTarget(SpellTargetType t)
            => t == SpellTargetType.UnitFriendly
            || t == SpellTargetType.UnitAreaSrcFriendly
            || t == SpellTargetType.UnitAreaDstFriendly
            || t == SpellTargetType.UnitAreaDstFriendlyFromDst
            || t == SpellTargetType.UnitCaster
            || t == SpellTargetType.UnitAny;

        static bool IsHostileTarget(SpellTargetType t)
            => t == SpellTargetType.UnitHostile
            || t == SpellTargetType.UnitAreaSrcHostile
            || t == SpellTargetType.UnitAreaDstHostile
            || t == SpellTargetType.UnitAreaDstHostileFromDst
            || t == SpellTargetType.UnitAny;
    }
}
