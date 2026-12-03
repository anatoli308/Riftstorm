using Riftstorm.Game.Combat;
using Riftstorm.Game.World;
using UnityEngine;

namespace Riftstorm.Game.Spells.Projectiles
{
    /// <summary>
    /// Server-seitige Projectile-Simulation fuer Single-Target-Spells mit
    /// <c>Speed &gt; 0</c>. Verzoegert die SpellEffect-Anwendung um die
    /// Travel-Zeit (<c>Distanz / Speed</c>), so dass der serverseitige
    /// Schaden zeitlich zum Client-Visual passt (Travel-Phase aus
    /// <c>WorldSpellAnimation</c>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Server-only: keine <c>NetworkObject</c>-Komponente. Der Client kennt
    /// das Projectile nicht; die visuelle Travel-Phase laeuft separat ueber
    /// <c>PlaySpellCastClientRpc</c> → <c>SpellVisualSpawner</c>. Damage-
    /// Timing und Visual-Timing leben auf zwei Kanaelen, die naehrungsweise
    /// uebereinstimmen — fuer Singleplayer-Wahrnehmung ausreichend, kein
    /// Anspruch auf frame-genaue Synchronitaet.
    /// </para>
    /// <para>
    /// Lebenszyklus: per <see cref="Spawn"/> direkt von
    /// <c>SpellExecutor.Execute</c> erzeugt. Folgt dem Ziel ("homing")
    /// und detoniert, sobald die Ziel-Distanz unterschritten ist (Hit). Ist die
    /// maximale Flugzeit ueberschritten (Ziel ausser Reichweite gerannt), verfaellt
    /// es ohne Wirkung. Stirbt das Ziel oder wird das Objekt von Caster oder Ziel
    /// zerstoert, endet das Projektil ohne Hit.
    /// </para>
    /// <para>
    /// Waende: gegen Hindernisse zaehlt nur der schmale Kern (<see cref="ObstacleRadius"/>, wie der
    /// Fuss-Kreis einer Einheit), der breite Treffer-Fussabdruck gilt allein fuer Einheiten. Ein
    /// Projektil stirbt deshalb nicht, weil der Caster neben einer Wand steht, kommt aber nie durch
    /// eine Wand. Die NPC-AI prueft ihre Schusslinie mit derselben Regel (<see cref="IsFlightPathClear"/>).
    /// </para>
    /// <para>
    /// Kein Pooling — wenige gleichzeitige Projectiles pro Match erwartet
    /// (Spielerzahl x Cast-Frequenz). Bei Performance-Bedarf spaeter
    /// nachruesten (siehe Performance-First-Philosophy).
    /// </para>
    /// </remarks>
    public sealed class ServerProjectile : MonoBehaviour
    {
        const float k_HitRadiusCells = 0.6f;
        const float k_FallbackFlightSeconds = 5f;
        const float k_SkillshotHitRadiusCells = 0.75f;
        const float k_FallbackSkillshotRangeCells = 20f;

        /// <summary>Radius des Kerns, mit dem ein Projektil an Waenden haengen bleibt (Welt-Units).</summary>
        public const float ObstacleRadius = Riftstorm.Game.Movement.WorldCollision2D.DefaultFootRadius;

        static readonly Vector2 s_SkillshotHitFootprint = CellDiscFootprint(k_SkillshotHitRadiusCells);

        // Reusable Physics-Query-Buffer fuer den Skillshot-Hit-Test —
        // vermeidet Per-Frame-Allocs in OverlapSphereNonAlloc.
        static readonly RaycastHit2D[] s_SkillshotHitBuffer = new RaycastHit2D[64];

        ICombatUnit m_Caster;
        ICombatUnit m_Target;
        SpellTemplate m_Spell;
        CastDestination m_Destination;
        float m_SpeedMps;
        float m_MaxFlightSeconds;
        float m_ElapsedSeconds;
        float m_LaunchDelaySeconds;
        bool m_Detonated;

        // -- Directional / Skillshot-Modus --
        bool m_Directional;
        Vector3 m_Direction;
        Vector3 m_Origin;
        float m_MaxRangeCells;
        bool m_WantHostile;
        bool m_WantFriendly;

        /// <summary>
        /// Reichweite eines Skillshots von <paramref name="caster"/> in Kartenzellen, auf dessen Rang;
        /// Fallback, wenn der Spell keine verwertbare Range traegt.
        /// </summary>
        public static float SkillshotRangeCells(SpellTemplate spell, ICombatUnit caster)
        {
            float cells = SpellUtils.RangeCells(spell, caster);
            return cells > 0f ? cells : k_FallbackSkillshotRangeCells;
        }

        /// <summary>
        /// Punkt, an dem ein Skillshot ohne Treffer verfaellt: die Reichweite von
        /// <paramref name="caster"/> in Kartenzellen entlang <paramref name="direction"/> ab
        /// <paramref name="origin"/>. Der Server begrenzt damit die Flugbahn und sendet den Punkt
        /// den Peers, die ihr Flug-Visual darauf ausrichten.
        /// </summary>
        public static Vector3 SkillshotEndPoint(Vector3 origin, Vector3 direction, SpellTemplate spell, ICombatUnit caster)
        {
            Vector2 travel = CellMapSpace.OffsetAlong(direction, SkillshotRangeCells(spell, caster));
            return origin + (Vector3)travel;
        }

        /// <summary>
        /// Groesse der liegenden Physics2D-Kapsel um einen Kreis von
        /// <paramref name="cells"/> Kartenzellen Radius. Auf dem Bildschirm ist der
        /// Kreis eine Ellipse; die Kapsel schliesst sie ein und stimmt auf beiden
        /// Achsen exakt.
        /// </summary>
        static Vector2 CellDiscFootprint(float cells)
        {
            return new Vector2(
                2f * cells * CellMapSpace.WorldUnitsPerCellHorizontal,
                2f * cells * CellMapSpace.WorldUnitsPerCellVertical);
        }

        /// <summary>
        /// True, wenn der Kern eines Projektils die gerade Strecke von <paramref name="from"/> nach
        /// <paramref name="to"/> fliegen kann, ohne auf eine Wand zu treffen. Eine Wand, die der
        /// Kern am Start nur beruehrt, zaehlt nur, wenn die Strecke in sie hinein fuehrt.
        /// </summary>
        public static bool IsFlightPathClear(Vector3 from, Vector3 to)
        {
            return Riftstorm.Game.Movement.WorldCollision2D.IsPathClear(from, to, ObstacleRadius);
        }

        /// <summary>True, wenn die Einheit fehlt oder ihr Unity-Objekt zerstoert wurde (Despawn, Disconnect).</summary>
        static bool IsGone(ICombatUnit unit)
        {
            return unit == null || (unit is Object unityObject && unityObject == null);
        }

        /// <summary>
        /// Erstellt und initialisiert eine neue Projectile-Instanz am Caster.
        /// Server-Only — Aufruf nur aus <see cref="SpellExecutor"/>.
        /// </summary>
        /// <param name="caster">Schuetze.</param>
        /// <param name="spell">Spell, dessen Effekte beim Einschlag wirken.</param>
        /// <param name="target">Verfolgtes Ziel.</param>
        /// <param name="destination">Boden-Zielpunkt des Casts, falls vorhanden.</param>
        /// <param name="launchDelaySeconds">Wartezeit bis zum Abflug; das Projektil startet dann an der aktuellen Position des Casters.</param>
        public static ServerProjectile Spawn(
            ICombatUnit caster,
            SpellTemplate spell,
            ICombatUnit target,
            CastDestination destination,
            float launchDelaySeconds = 0f)
        {
            if (caster == null || spell == null || target == null) { return null; }

            Vector3 origin = caster.Position;
            GameObject go = new($"ServerProjectile_{spell.Entry}");
            go.transform.position = origin;

            ServerProjectile p = go.AddComponent<ServerProjectile>();
            p.Initialize(caster, spell, target, destination, origin);
            p.m_LaunchDelaySeconds = Mathf.Max(0f, launchDelaySeconds);
            return p;
        }

        /// <summary>
        /// Erstellt ein gerichtetes Skillshot-Projektil (FLARE-Stil). Fliegt
        /// geradlinig vom Caster in Richtung des Cast-Destinationspunkts
        /// (Cursor) bzw. der Blickrichtung und trifft das erste valide Ziel
        /// auf der Bahn. Server-Only — Aufruf nur aus <see cref="SpellExecutor"/>.
        /// </summary>
        public static ServerProjectile SpawnDirectional(
            ICombatUnit caster,
            SpellTemplate spell,
            CastDestination destination)
        {
            if (caster == null || spell == null) { return null; }

            Vector3 origin = caster.Position;

            // Richtung: bevorzugt zum Cast-Destinationspunkt (Cursor),
            // ansonsten Blickrichtung des Casters. Topdown → Y ignorieren.
            Vector3 dir = destination.HasValue ? destination.Position - origin : caster.Forward;
            dir.z = 0f;
            if (dir.sqrMagnitude < 0.0001f) { dir = caster.Forward; dir.z = 0f; }
            if (dir.sqrMagnitude < 0.0001f) { dir = Vector3.down; }
            dir.Normalize();

            GameObject go = new($"ServerProjectile_{spell.Entry}");
            go.transform.position = origin;

            ServerProjectile p = go.AddComponent<ServerProjectile>();
            p.InitializeDirectional(caster, spell, destination, origin, dir);
            return p;
        }

        void Initialize(
            ICombatUnit caster,
            SpellTemplate spell,
            ICombatUnit target,
            CastDestination destination,
            Vector3 origin)
        {
            m_Caster = caster;
            m_Spell = spell;
            m_Target = target;
            m_Destination = destination;

            m_SpeedMps = SpellUtils.ProjectileSpeedToMps(spell.Speed);

            // Fail-Safe-Flugzeit: laengste Weltstrecke der Reichweite / Speed,
            // plus 50% Toleranz fuer kite-bewegte Ziele. Bei degeneriertem
            // Speed=0 (sollte ShouldUseProjectile bereits filtern) faellt
            // ein konservativer Default greift.
            if (m_SpeedMps > 0f)
            {
                float maxRangeUnits = CellMapSpace.EnclosingWorldRadius(SpellUtils.RangeCells(spell, caster));
                m_MaxFlightSeconds = maxRangeUnits > 0f ? (maxRangeUnits / m_SpeedMps) * 1.5f : k_FallbackFlightSeconds;
            }
            else
            {
                m_MaxFlightSeconds = k_FallbackFlightSeconds;
            }
        }

        /// <summary>
        /// Initialisiert den gerichteten Skillshot-Modus: feste Flugrichtung,
        /// Reichweiten-Limit und Faction-Filter (aus dem primaeren Effekt-Slot).
        /// </summary>
        void InitializeDirectional(
            ICombatUnit caster,
            SpellTemplate spell,
            CastDestination destination,
            Vector3 origin,
            Vector3 direction)
        {
            m_Caster = caster;
            m_Spell = spell;
            m_Target = null;
            m_Destination = destination;
            m_Directional = true;
            m_Origin = origin;
            m_Direction = direction;

            m_SpeedMps = SpellUtils.ProjectileSpeedToMps(spell.Speed);

            m_MaxRangeCells = SkillshotRangeCells(spell, caster);

            // Faction-Filter aus dem primaeren Effekt-Ziel-Typ ableiten.
            SpellTemplateEffect primary = spell.GetEffect(1);
            SpellTargetType tt = primary.TargetType;
            m_WantHostile = tt == SpellTargetType.UnitHostile
                || tt == SpellTargetType.UnitAny
                || tt == SpellTargetType.UnitAreaSrcHostile
                || tt == SpellTargetType.UnitAreaDstHostile
                || tt == SpellTargetType.UnitAreaDstHostileFromDst;
            m_WantFriendly = tt == SpellTargetType.UnitFriendly
                || tt == SpellTargetType.UnitAny
                || tt == SpellTargetType.UnitAreaSrcFriendly
                || tt == SpellTargetType.UnitAreaDstFriendly
                || tt == SpellTargetType.UnitAreaDstFriendlyFromDst;
            // Default: Hostile, falls der Slot keine eindeutige Faction vorgibt.
            if (!m_WantHostile && !m_WantFriendly) { m_WantHostile = true; }

            // Fail-Safe-Flugzeit aus der Flugstrecke + 50% Toleranz.
            float travelUnits = CellMapSpace.OffsetAlong(direction, m_MaxRangeCells).magnitude;
            m_MaxFlightSeconds = m_SpeedMps > 0f
                ? (travelUnits / m_SpeedMps) * 1.5f
                : k_FallbackFlightSeconds;
        }

        void Update()
        {
            if (m_Detonated) { return; }

            if (IsGone(m_Caster))
            {
                Destroy(gameObject);
                return;
            }
            if (m_LaunchDelaySeconds > 0f)
            {
                m_LaunchDelaySeconds -= Time.deltaTime;
                if (m_LaunchDelaySeconds > 0f) { return; }
                transform.position = m_Caster.Position;
            }

            m_ElapsedSeconds += Time.deltaTime;

            if (m_Directional)
            {
                UpdateDirectional();
                return;
            }

            // Ziel verloren → Projectile verfaellt ohne Hit.
            if (IsGone(m_Target) || m_Target.IsDead)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 targetPos = m_Target.Position;
            Vector3 currentPos = transform.position;
            Vector3 toTarget = targetPos - currentPos;
            float distance = toTarget.magnitude;
            float step = m_SpeedMps * Time.deltaTime;

            if (distance > 0.0001f
                && !IsFlightPathClear(currentPos, currentPos + toTarget / distance * Mathf.Min(step, distance)))
            {
                Destroy(gameObject);
                return;
            }

            // Hit-Test: Schritt-Distanz >= Restdistanz, oder bereits in Hit-Radius.
            if (CellMapSpace.CellDistance(toTarget) <= k_HitRadiusCells || step >= distance)
            {
                transform.position = targetPos;
                Detonate();
                return;
            }

            // Fail-Safe: Flugzeit ueberschritten → das Ziel ist entkommen, das Projektil verfaellt ohne Wirkung.
            if (m_ElapsedSeconds >= m_MaxFlightSeconds)
            {
                Destroy(gameObject);
                return;
            }

            transform.position = currentPos + toTarget.normalized * step;
        }

        /// <summary>
        /// Geradlinige Skillshot-Simulation: bewegt das Projektil pro Frame in
        /// <see cref="m_Direction"/>, hoechstens bis zur Reichweite, testet die Strecke
        /// auf das erste valide Ziel und detoniert dort. Verfaellt ohne Hit am Ende der
        /// Reichweite oder der Fail-Safe-Flugzeit.
        /// </summary>
        void UpdateDirectional()
        {
            Vector3 currentPos = transform.position;
            float wantedStep = m_SpeedMps * Time.deltaTime;
            float step = ProjectileRangeRules.ClampStepToRange(wantedStep,
                CellMapSpace.CellDistance(currentPos - m_Origin), m_MaxRangeCells, CellMapSpace.CellDistance(m_Direction));
            if (wantedStep > 0f && step <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 nextPos = currentPos + m_Direction * step;
            ICombatUnit hit = FindFirstHit(currentPos, nextPos, out Vector3 impactPos, out bool blocked);
            if (blocked)
            {
                Destroy(gameObject);
                return;
            }
            if (hit != null)
            {
                transform.position = impactPos;
                DetonateDirectional(hit, impactPos);
                return;
            }
            transform.position = nextPos;

            // Reichweite/Flugzeit ueberschritten → ohne Hit verfallen.
            if (step < wantedStep || m_ElapsedSeconds >= m_MaxFlightSeconds)
            {
                Destroy(gameObject);
            }
        }

        /// <summary>
        /// Sucht auf der Strecke von <paramref name="from"/> nach <paramref name="pos"/> das erste
        /// valide Ziel (ueber <see cref="CombatRelations"/> gefiltert, lebendig, nicht der Caster) im Treffer-Fussabdruck.
        /// Liegt vor ihm bzw. auf der Strecke eine Wand im Weg des Kerns, ist das Projektil
        /// blockiert. Allokationsfrei ueber <see cref="s_SkillshotHitBuffer"/>.
        /// </summary>
        ICombatUnit FindFirstHit(Vector3 from, Vector3 pos, out Vector3 impactPos, out bool blocked)
        {
            ContactFilter2D filter = new();
            filter.SetLayerMask(Physics2D.AllLayers);
            filter.useTriggers = true;
            Vector2 displacement = pos - from;
            int hits = Physics2D.CapsuleCast(
                from,
                s_SkillshotHitFootprint,
                CapsuleDirection2D.Horizontal,
                0f,
                displacement.normalized,
                filter,
                s_SkillshotHitBuffer,
                displacement.magnitude);
            CandidateBufferWarning.ReportIfFull("Skillshot hit test", hits, s_SkillshotHitBuffer.Length);

            ICombatUnit best = null;
            float bestDistance = float.MaxValue;
            impactPos = pos;
            blocked = false;

            for (int i = 0; i < hits; i++)
            {
                RaycastHit2D sweep = s_SkillshotHitBuffer[i];
                Collider2D col = sweep.collider;
                if (col == null) { continue; }
                if (sweep.distance >= bestDistance) { continue; }

                UnitStats stats = col.GetComponentInParent<UnitStats>();
                if (stats == null) { continue; }
                ICombatUnit candidate = stats;
                if (candidate.IsDead) { continue; }
                if (ReferenceEquals(candidate, m_Caster)) { continue; }

                if (m_WantHostile && !m_WantFriendly && !CombatRelations.MayHarmByArea(m_Caster, candidate)) { continue; }
                if (m_WantFriendly && !m_WantHostile && !CombatRelations.MayHelpByArea(m_Caster, candidate)) { continue; }

                bestDistance = sweep.distance;
                best = candidate;
                impactPos = new Vector3(sweep.centroid.x, sweep.centroid.y, from.z);
            }
            if (!IsFlightPathClear(from, impactPos))
            {
                blocked = true;
                return null;
            }
            return best;
        }

        /// <summary>
        /// Wendet die Spell-Effekte am getroffenen Ziel an; der Impact-Punkt
        /// dient als AoE-Center fuer <c>UnitAreaDst*</c>-Effekte.
        /// </summary>
        void DetonateDirectional(ICombatUnit hit, Vector3 impactPos)
        {
            m_Detonated = true;
            if (!IsGone(m_Caster) && hit != null && !hit.IsDead)
            {
                SpellExecutor.ApplyAllEffectsAtImpact(m_Caster, m_Spell, hit, CastDestination.At(impactPos));
            }
            Destroy(gameObject);
        }

        void Detonate()
        {
            m_Detonated = true;

            if (!IsGone(m_Caster) && !IsGone(m_Target) && !m_Target.IsDead)
            {
                SpellExecutor.ApplyAllEffectsAtImpact(m_Caster, m_Spell, m_Target, m_Destination);
            }
            Destroy(gameObject);
        }
    }
}
