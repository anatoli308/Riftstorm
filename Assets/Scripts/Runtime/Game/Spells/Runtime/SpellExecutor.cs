using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.World;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>Ergebnis einer <see cref="SpellExecutor.Execute"/>-Auswertung.</summary>
    public readonly struct SpellExecutionResult
    {
        /// <summary>Validierungs-/Ausfuehrungs-Ergebnis.</summary>
        public readonly CastResult Result;
        /// <summary>Summe an Schaden, die diesem Cast zugeordnet ist (0 bei Heals/Auras).</summary>
        public readonly int DamageDealt;
        /// <summary>Summe an Heilung, die diesem Cast zugeordnet ist.</summary>
        public readonly int HealingDone;
        /// <summary>
        /// Boden-Zielpunkt, mit dem der Cast tatsaechlich ausgefuehrt wurde: der uebergebene Punkt,
        /// auf die Spell-Reichweite begrenzt. Clients zeigen ihr Visual an diesem Punkt.
        /// </summary>
        public readonly CastDestination Destination;

        /// <summary>Konstruktor.</summary>
        public SpellExecutionResult(CastResult r, int dmg = 0, int heal = 0, CastDestination destination = default)
        {
            Result = r;
            DamageDealt = dmg;
            HealingDone = heal;
            Destination = destination;
        }

        /// <summary>Convenience-Konstruktor fuer Erfolg ohne Werte.</summary>
        public static SpellExecutionResult Ok() => new(CastResult.Success);
    }

    /// <summary>
    /// Optionaler Boden-Zielpunkt eines Casts. Wird vom Client erzeugt
    /// (Mouse-Pick auf Boden-Ebene), per ServerRpc mitgeschickt und vom
    /// <see cref="SpellExecutor"/> konsumiert, sobald ein Effekt einen
    /// Destination-Punkt braucht (Blink/<see cref="SpellEffect.Teleport"/>,
    /// Boden-AoE-Center bei <c>UnitAreaDst*</c>-Targets).
    /// <para>
    /// <see cref="HasValue"/>=<c>false</c> markiert "keine Position
    /// uebergeben": Flaechen liegen dann um das Primaerziel, ein Teleport fuehrt zu ihm.
    /// </para>
    /// </summary>
    public readonly struct CastDestination
    {
        /// <summary>Welt-Koordinate des Zielpunkts (nur gueltig wenn <see cref="HasValue"/>).</summary>
        public readonly Vector3 Position;
        /// <summary>True, wenn ein Boden-Zielpunkt mitgeschickt wurde.</summary>
        public readonly bool HasValue;

        private CastDestination(Vector3 pos, bool hasValue)
        {
            Position = pos;
            HasValue = hasValue;
        }

        /// <summary>Sentinel: kein Boden-Ziel gesetzt.</summary>
        public static CastDestination None => default;

        /// <summary>Konstruiert einen gueltigen Boden-Zielpunkt.</summary>
        public static CastDestination At(Vector3 position) => new(position, true);
    }

    /// <summary>
    /// Server-autoritative Spell-Ausfuehrung. Pipeline: Validierung, Ressourcen-Abzug, Cooldown/GCD
    /// (Auto-Attacks: Swing-Timer), dann die Effekt-Slots, sofort oder beim Einschlag eines
    /// Projektils.
    /// </summary>
    /// <remarks>
    /// Welche Effekte ausfuehrbar sind, steht in <see cref="SpellEffectSupport"/>; die Handler liegen
    /// in <see cref="SpellEffectHandlers"/>, die Zielwahl in <see cref="SpellTargetResolver"/>, die
    /// Wert-Regeln in <see cref="SpellEffectValueRules"/>. Slots mit anderen Effekten werden
    /// uebersprungen.
    /// </remarks>
    public static class SpellExecutor
    {
        /// <summary>Obergrenze fuer Wiederholungen eines <see cref="SpellEffect.TriggerSpell"/>-Slots.</summary>
        public const int MaxTriggerRepeats = 8;

        /// <summary>Obergrenze fuer den Abstand zwischen zwei Ausloesungen eines <see cref="SpellEffect.TriggerSpell"/>-Slots in ms.</summary>
        public const int MaxTriggerIntervalMs = 2000;

        private const float MsPerSecond = 1000f;

        /// <summary>Fuehrt einen Spell ohne Boden-Zielpunkt vollstaendig aus (NPC-Casts, Casts auf Einheiten).</summary>
        public static SpellExecutionResult Execute(ICombatUnit caster, SpellTemplate spell, ICombatUnit primaryTarget)
            => Execute(caster, spell, primaryTarget, CastDestination.None);

        /// <summary>
        /// Fuehrt einen Spell vollstaendig aus (Validation + Effects), inklusive
        /// optionalem Boden-Zielpunkt fuer Ground-Target-Spells (Blink,
        /// Boden-AoE). Der Punkt wird auf die Spell-Reichweite begrenzt; das Ergebnis nennt den
        /// begrenzten Punkt (<see cref="SpellExecutionResult.Destination"/>).
        /// </summary>
        /// <remarks>
        /// Validiert mit <see cref="SpellCaster.ValidateRelease"/>: der Aufrufer hat den Cast-Beginn
        /// bereits mit <see cref="SpellCaster.Validate"/> geprueft.
        /// </remarks>
        public static SpellExecutionResult Execute(
            ICombatUnit caster,
            SpellTemplate spell,
            ICombatUnit primaryTarget,
            CastDestination destination)
        {
            CastResult validation = SpellCaster.ValidateRelease(caster, spell, primaryTarget);
            if (validation != CastResult.Success)
            {
                return new SpellExecutionResult(validation);
            }

            ConsumeResources(caster, spell);
            StartCooldowns(caster, spell);

            // Skillshot: das Projektil fliegt in Zielrichtung und trifft das erste gueltige Ziel auf der Bahn.
            if (spell.IsSkillshot)
            {
                Projectiles.ServerProjectile.SpawnDirectional(caster, spell, destination);
                return new SpellExecutionResult(CastResult.Success, destination: destination);
            }

            destination = ClampToSpellRange(caster, spell, destination);

            // Projektil auf ein Einzelziel: die Effekte folgen beim Einschlag, Schaden und Heilung sind hier noch 0.
            if (ShouldUseProjectile(spell, primaryTarget))
            {
                Projectiles.ServerProjectile.Spawn(caster, spell, primaryTarget, destination);
                return new SpellExecutionResult(CastResult.Success, destination: destination);
            }

            SpellEffectTotals totals = default;
            ApplyAllEffects(caster, spell, primaryTarget, destination, ref totals);
            return new SpellExecutionResult(CastResult.Success, totals.Damage, totals.Healing, destination);
        }

        /// <summary>
        /// Fuehrt nur die Effekt-Slots aus (kein Validate/Resource/CD). Das
        /// <see cref="Projectiles.ServerProjectile"/> ruft das beim Einschlag auf; Ressourcen wurden
        /// beim Abschuss abgezogen, und ob das Ziel noch gilt, entscheidet das Projektil.
        /// </summary>
        public static SpellExecutionResult ApplyAllEffectsAtImpact(
            ICombatUnit caster,
            SpellTemplate spell,
            ICombatUnit primaryTarget,
            CastDestination destination)
        {
            if (caster == null || spell == null) { return new SpellExecutionResult(CastResult.InternalError); }
            SpellEffectTotals totals = default;
            ApplyAllEffects(caster, spell, primaryTarget, destination, ref totals);
            return new SpellExecutionResult(CastResult.Success, totals.Damage, totals.Healing, destination);
        }

        /// <summary>
        /// Fuehrt einen von einem Proc gewirkten Spell sofort aus: ohne Kosten, Cooldown, GCD, Cast-Zeit,
        /// Reichweite und Flugzeit, aber mit gueltigem Ziel (<see cref="ProcEngine.ValidateTriggeredSpell"/>).
        /// Die <see cref="ProcEngine"/> unterdrueckt waehrenddessen weitere Proc-Ereignisse.
        /// </summary>
        /// <returns><c>true</c>, wenn die Effekte angewandt wurden.</returns>
        public static bool ExecuteTriggeredByProc(ICombatUnit caster, SpellTemplate spell, ICombatUnit target)
        {
            if (ProcEngine.ValidateTriggeredSpell(caster, spell, target) != CastResult.Success)
            {
                return false;
            }
            SpellEffectTotals totals = default;
            ApplyAllEffects(caster, spell, target ?? caster, CastDestination.None, ref totals);
            return true;
        }

        /// <summary>
        /// Wendet jeden ausfuehrbaren Slot auf seine Ziele an. Die Ziel-Liste gehoert dieser
        /// Verschachtelungstiefe (<see cref="SpellTargetBuffers"/>), damit ein Slot, der sofort einen
        /// weiteren Spell ausfuehrt, sie nicht veraendert.
        /// </summary>
        private static void ApplyAllEffects(
            ICombatUnit caster,
            SpellTemplate spell,
            ICombatUnit primaryTarget,
            CastDestination destination,
            ref SpellEffectTotals totals)
        {
            if (!SpellTargetBuffers.TryRent(spell.Entry, out List<ICombatUnit> targets))
            {
                return;
            }
            try
            {
                int effectCount = spell.EffectCount;
                for (int slot = 1; slot <= effectCount; slot++)
                {
                    SpellTemplateEffect eff = spell.GetEffect(slot);
                    SpellEffectHandler handler = SpellEffectHandlers.Find(eff.Effect);
                    if (handler == null) { continue; }

                    SpellTargetResolver.Resolve(eff, caster, spell, primaryTarget, destination, targets);
                    for (int i = 0; i < targets.Count; i++)
                    {
                        ICombatUnit resolved = targets[i];
                        if (resolved == null || !CombatRelations.ServerAdmitEffect(caster, resolved, eff)) { continue; }
                        handler(new SpellEffectContext(caster, spell, resolved, eff, destination), ref totals);
                    }
                }
            }
            finally
            {
                SpellTargetBuffers.Release();
            }
        }

        /// <summary>
        /// True, wenn der Spell als Projektil fliegt statt sofort zu treffen: <c>Speed &gt; 0</c>, ein
        /// lebendes Primaerziel und ein erster Slot, der eine einzelne Einheit adressiert.
        /// </summary>
        private static bool ShouldUseProjectile(SpellTemplate spell, ICombatUnit primaryTarget)
        {
            if (spell == null || spell.Speed <= 0) { return false; }
            if (primaryTarget == null || primaryTarget.IsDead) { return false; }

            SpellTemplateEffect primary = spell.GetEffect(1);
            return primary.IsActive && SpellTargetResolver.IsSingleUnitTargetType(primary.TargetType);
        }

        /// <summary>
        /// Begrenzt einen vom Client gelieferten Boden-Zielpunkt auf die
        /// Reichweite des Casters in Kartenzellen (<see cref="SpellUtils.RangeCells(SpellTemplate, ICombatUnit)"/>),
        /// gemessen ab dem Caster. Ohne
        /// Zielpunkt oder ohne Reichweite bleibt <paramref name="destination"/>
        /// unveraendert.
        /// </summary>
        internal static CastDestination ClampToSpellRange(ICombatUnit caster, SpellTemplate spell, CastDestination destination)
        {
            if (!destination.HasValue || spell.Range <= 0f) { return destination; }

            float maxCells = SpellUtils.RangeCells(spell, caster);
            Vector3 origin = caster.Position;
            Vector3 delta = destination.Position - origin;
            if (CellMapSpace.CellDistance(delta) <= maxCells) { return destination; }

            Vector2 clamped = CellMapSpace.OffsetAlong(delta, maxCells);
            return CastDestination.At(new Vector3(origin.x + clamped.x, origin.y + clamped.y, destination.Position.z));
        }

        private static void ConsumeResources(ICombatUnit caster, SpellTemplate spell)
        {
            int manaCost = SpellUtils.CalculateManaCost(spell, caster);
            if (manaCost > 0)
            {
                caster.SetMana(Mathf.Max(0, caster.Mana - manaCost));
            }
            int healthCost = SpellUtils.CalculateHealthCost(spell, caster);
            if (healthCost > 0)
            {
                caster.TakeDamage(healthCost, null);
            }
        }

        private static void StartCooldowns(ICombatUnit caster, SpellTemplate spell)
        {
            if (!caster.IsPlayer || caster.Cooldowns == null) { return; }
            int cooldownMs = SpellTimings.CooldownMs(spell, caster);
            if (cooldownMs > 0)
            {
                caster.Cooldowns.StartCooldown(spell.Entry, cooldownMs, spell.CooldownCategory);
            }
            if (SpellMechanicRules.IsAutoAttack(spell))
            {
                caster.Cooldowns.StartSwingTimer(AutoAttackCadence.SwingTimerMs(caster, spell));
                return;
            }
            if ((spell.Attributes & SpellAttributes.Triggered) == 0)
            {
                caster.Cooldowns.StartGcd();
            }
        }

        /// <summary>
        /// Handler fuer <see cref="SpellEffect.TriggerSpell"/>: fuehrt den Spell aus <c>data1</c> auf
        /// dasselbe Ziel aus, ohne Kosten und Cooldown. <c>data2</c> ist die Anzahl der Ausloesungen
        /// (0 = eine), <c>data3</c> der Abstand in ms zwischen den Abschuessen, wenn der Spell als
        /// Projektil fliegt (Multi-Shot: drei Pfeile kurz nacheinander).
        /// </summary>
        internal static void TriggerSpell(in SpellEffectContext context, ref SpellEffectTotals totals)
        {
            int triggeredEntry = (int)context.Effect.Data1;
            SpellTemplate triggered = triggeredEntry > 0 ? SpellCatalogLoader.GetTemplateOrNull(triggeredEntry) : null;
            if (triggered == null
                || SpellCaster.ValidateTriggered(context.Caster, triggered, context.Target) != CastResult.Success)
            {
                return;
            }

            int repeats = TriggerRepeatCount(context.Effect);
            float launchInterval = TriggerIntervalMs(context.Effect) / MsPerSecond;
            bool flies = ShouldUseProjectile(triggered, context.Target);
            for (int i = 0; i < repeats; i++)
            {
                if (flies)
                {
                    Projectiles.ServerProjectile.Spawn(
                        context.Caster, triggered, context.Target, context.Destination, i * launchInterval);
                    continue;
                }
                ApplyAllEffects(context.Caster, triggered, context.Target, context.Destination, ref totals);
            }
        }

        /// <summary>Anzahl der Ausloesungen eines <see cref="SpellEffect.TriggerSpell"/>-Slots: <c>data2</c>, mindestens 1.</summary>
        public static int TriggerRepeatCount(SpellTemplateEffect effect)
        {
            return Mathf.Clamp((int)effect.Data2, 1, MaxTriggerRepeats);
        }

        /// <summary>Abstand in ms zwischen den Ausloesungen eines <see cref="SpellEffect.TriggerSpell"/>-Slots: <c>data3</c>, 0 bis <see cref="MaxTriggerIntervalMs"/>.</summary>
        public static int TriggerIntervalMs(SpellTemplateEffect effect)
        {
            return (int)System.Math.Clamp(effect.Data3, 0L, MaxTriggerIntervalMs);
        }
    }
}
