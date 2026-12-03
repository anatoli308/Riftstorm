using Riftstorm.Game.Combat;
using Riftstorm.Game.World;
using Riftstorm.Gameplay.Combat;
using UnityEngine;

namespace Riftstorm.Game.Spells
{
    /// <summary>
    /// Server-autoritative Cast-Validierung. Stateless. Vor jedem
    /// <see cref="SpellExecutor.Execute"/> aufrufen.
    /// </summary>
    /// <remarks>
    /// Reihenfolge der Checks: ausfuehrbarer Effekt vorhanden → Caster-State
    /// (lebt, keine verhindernde Mechanik laut <see cref="SpellMechanicRules"/>, Kampf-Zustand)
    /// → Voraussetzungen am Caster (<c>req_caster_*</c>, nur beim Cast-Beginn)
    /// → Resources (Mana, Cooldown, GCD bzw. Swing-Timer bei Auto-Attacks)
    /// → Equipment → Target (typ, lebendig, friendly/hostile, Kampf-Zustand)
    /// → Voraussetzungen am Ziel (<c>req_tar_*</c>) → Range.
    /// </remarks>
    public static class SpellCaster
    {
        // Werte von SpellTemplate.RequiredEquipment.
        const long RequiredEquipmentMelee = 10L;
        const long RequiredEquipmentShield = 11L;
        const long RequiredEquipmentRanged = 12L;

        /// <summary>
        /// Validiert den Beginn eines Casts vollstaendig, einschliesslich der Voraussetzungen am
        /// Caster (<c>req_caster_aura</c>, <c>req_caster_mechanic</c>).
        /// </summary>
        public static CastResult Validate(ICombatUnit caster, SpellTemplate spell, ICombatUnit target)
        {
            return ValidateCast(caster, spell, target, checkCasterRequirements: true, checkCooldowns: true);
        }

        /// <summary>
        /// <see cref="Validate"/> ohne Cooldown, GCD und Swing-Timer. Die Action-Bar des Owners
        /// faerbt damit ihre Slots (Mana, Ziel, Reichweite, Zustand); die Timer zeigt sie getrennt.
        /// </summary>
        public static CastResult ValidateIgnoringCooldowns(ICombatUnit caster, SpellTemplate spell, ICombatUnit target)
        {
            return ValidateCast(caster, spell, target, checkCasterRequirements: true, checkCooldowns: false);
        }

        /// <summary>
        /// Validiert die Aufloesung eines Casts, dessen Beginn <see cref="Validate"/> bestanden hat.
        /// Wie <see cref="Validate"/>, aber ohne die Voraussetzungen am Caster: der Cast-Beginn
        /// selbst hebt sie auf (Sabotage verlangt Stealth, und der Cast beendet Stealth).
        /// </summary>
        public static CastResult ValidateRelease(ICombatUnit caster, SpellTemplate spell, ICombatUnit target)
        {
            return ValidateCast(caster, spell, target, checkCasterRequirements: false, checkCooldowns: true);
        }

        private static CastResult ValidateCast(
            ICombatUnit caster, SpellTemplate spell, ICombatUnit target, bool checkCasterRequirements, bool checkCooldowns)
        {
            if (caster == null) { return CastResult.InternalError; }
            if (spell == null) { return CastResult.UnknownSpell; }
            if (!SpellEffectSupport.HasSupportedEffect(spell)) { return CastResult.NotAvailableYet; }
            if (!PassiveAbilities.CanBeCast(spell)) { return CastResult.PassiveSpell; }

            CastResult r = CheckCasterState(caster, spell);
            if (r != CastResult.Success) { return r; }

            if (checkCasterRequirements)
            {
                r = CheckCasterRequirements(caster, spell);
                if (r != CastResult.Success) { return r; }
            }

            r = checkCooldowns ? CheckResources(caster, spell) : CheckCosts(caster, spell);
            if (r != CastResult.Success) { return r; }

            r = CheckEquipment(caster, spell);
            if (r != CastResult.Success) { return r; }

            r = CheckRangedAgainstDeadTarget(spell, target);
            if (r != CastResult.Success) { return r; }

            r = CheckTarget(caster, spell, target);
            if (r != CastResult.Success) { return r; }

            r = CheckTargetRequirements(spell, target);
            if (r != CastResult.Success) { return r; }

            r = CheckRange(caster, spell, target);
            if (r != CastResult.Success) { return r; }

            return CastResult.Success;
        }

        /// <summary>
        /// Validierung fuer intern ausgeloëste Triggered-Spells. Behaelt
        /// Caster-/Equipment-/Target-/Range-Gates bei, skippt aber explizit
        /// Resource-, Cooldown- und GCD-Pruefungen, weil diese bereits am
        /// ausloesenden Wrapper-Spell haengen.
        /// </summary>
        public static CastResult ValidateTriggered(ICombatUnit caster, SpellTemplate spell, ICombatUnit target)
        {
            if (caster == null) { return CastResult.InternalError; }
            if (spell == null) { return CastResult.UnknownSpell; }

            CastResult r = CheckCasterState(caster, spell);
            if (r != CastResult.Success) { return r; }

            r = CheckEquipment(caster, spell);
            if (r != CastResult.Success) { return r; }

            r = CheckRangedAgainstDeadTarget(spell, target);
            if (r != CastResult.Success) { return r; }

            r = CheckTarget(caster, spell, target);
            if (r != CastResult.Success) { return r; }

            r = CheckTargetRequirements(spell, target);
            if (r != CastResult.Success) { return r; }

            r = CheckRange(caster, spell, target);
            if (r != CastResult.Success) { return r; }

            return CastResult.Success;
        }

        /// <summary>
        /// Prueft nur die Gates des Casters (Zustand, Ressourcen, Ausruestung), ohne Ziel und
        /// Reichweite. Die NPC-AI entscheidet damit, ob ein Angriffs-Spell ueberhaupt in Frage kommt.
        /// </summary>
        public static CastResult ValidateCaster(ICombatUnit caster, SpellTemplate spell)
        {
            if (caster == null) { return CastResult.InternalError; }
            if (spell == null) { return CastResult.UnknownSpell; }

            CastResult r = CheckCasterState(caster, spell);
            if (r != CastResult.Success) { return r; }

            r = CheckResources(caster, spell);
            if (r != CastResult.Success) { return r; }

            return CheckEquipment(caster, spell);
        }

        // ---------------------------------------------------------------------

        static CastResult CheckCasterState(ICombatUnit caster, SpellTemplate spell)
        {
            if (caster.IsDead) { return CastResult.CasterDead; }

            CastResult prevented = SpellMechanicRules.CheckCaster(spell, caster.MechanicMask);
            if (prevented != CastResult.Success) { return prevented; }

            bool notInCombat = (spell.Attributes & SpellAttributes.NotInCombat) != 0;
            if (notInCombat && caster.IsInCombat) { return CastResult.OutOfCombat; }
            return CastResult.Success;
        }

        /// <summary>
        /// Voraussetzungen am Caster: <see cref="SpellTemplate.RequiredCasterAura"/> ist der Entry
        /// eines Spells, dessen Aura er tragen muss; <see cref="SpellTemplate.RequiredCasterMechanic"/>
        /// eine Mechanik-Maske, von der eine aktiv sein muss (Sabotage: 4096 = Stealth).
        /// </summary>
        static CastResult CheckCasterRequirements(ICombatUnit caster, SpellTemplate spell)
        {
            if (spell.RequiredCasterAura > 0 && !HasAuraOf(caster, spell.RequiredCasterAura))
            {
                return CastResult.CasterAuraRequired;
            }
            if (spell.RequiredCasterMechanic != 0 && (caster.MechanicMask & spell.RequiredCasterMechanic) == 0)
            {
                return CastResult.CasterStateRequired;
            }
            return CastResult.Success;
        }

        /// <summary>
        /// Voraussetzungen am Ziel: <see cref="SpellTemplate.RequiredTargetAura"/> ist der Entry eines
        /// Spells, dessen Aura es tragen muss (Explosive Arrow: Flame Arrow, Ice Shard: Chains of
        /// Ice); <see cref="SpellTemplate.RequiredTargetMechanic"/> eine Mechanik-Maske, von der eine
        /// aktiv sein muss (Kidney Shot: 256 = Incapacitated). Ohne Ziel sind sie nicht erfuellt.
        /// </summary>
        static CastResult CheckTargetRequirements(SpellTemplate spell, ICombatUnit target)
        {
            if (spell.RequiredTargetAura > 0 && !HasAuraOf(target, spell.RequiredTargetAura))
            {
                return CastResult.TargetAuraRequired;
            }
            if (spell.RequiredTargetMechanic != 0
                && (target == null || (target.MechanicMask & spell.RequiredTargetMechanic) == 0))
            {
                return CastResult.TargetStateRequired;
            }
            return CastResult.Success;
        }

        static bool HasAuraOf(ICombatUnit unit, int spellEntry)
        {
            return unit != null && unit.Auras != null && unit.Auras.HasAura(spellEntry);
        }

        static CastResult CheckResources(ICombatUnit caster, SpellTemplate spell)
        {
            CastResult costs = CheckCosts(caster, spell);
            return costs != CastResult.Success ? costs : CheckCooldowns(caster, spell);
        }

        static CastResult CheckCosts(ICombatUnit caster, SpellTemplate spell)
        {
            // Mana
            int manaCost = SpellUtils.CalculateManaCost(spell, caster);
            if (manaCost > 0 && caster.Mana < manaCost) { return CastResult.NotEnoughMana; }

            // HP
            int hpCost = SpellUtils.CalculateHealthCost(spell, caster);
            if (hpCost > 0 && caster.Health <= hpCost) { return CastResult.NotEnoughHealth; }
            return CastResult.Success;
        }

        static CastResult CheckCooldowns(ICombatUnit caster, SpellTemplate spell)
        {
            // Cooldowns nur fuer Players (Mob-AI ignoriert CDs)
            if (caster.IsPlayer && caster.Cooldowns != null)
            {
                if (caster.Cooldowns.IsOnCooldown(spell.Entry)) { return CastResult.OnCooldown; }
                // Auto-Attacks warten auf ihren Swing-Timer, alle anderen Spells auf den GCD.
                if (SpellMechanicRules.IsAutoAttack(spell))
                {
                    if (caster.Cooldowns.IsOnSwingTimer()) { return CastResult.OnCooldown; }
                }
                else if (caster.Cooldowns.IsOnGcd())
                {
                    return CastResult.OnGlobalCooldown;
                }
                if (spell.CooldownCategory != 0
                    && caster.Cooldowns.IsCategoryOnCooldown(spell.CooldownCategory))
                {
                    return CastResult.OnCooldown;
                }
            }
            return CastResult.Success;
        }

        /// <summary>
        /// Validiert die Ausruestung gegen <see cref="SpellTemplate.RequiredEquipment"/>.
        /// Werte aus <c>_templates.json</c> (FLARE/MaNGOS-Konvention):
        /// <list type="bullet">
        ///   <item><description><c>0</c> — keine Anforderung.</description></item>
        ///   <item><description><c>10</c> — Melee-Waffe (Sinister Strike, Blindside, ...).</description></item>
        ///   <item><description><c>11</c> — Schild (Shield Block, Aegis of Valor).</description></item>
        ///   <item><description><c>12</c> — Ranged-Waffe (Aimed Shot, Multi-Shot, ...).</description></item>
        /// </list>
        /// Waffen-Detektion ueber <see cref="IUnitStats.BaseWeaponDamage"/> / <see cref="IUnitStats.BaseRangedWeaponDamage"/>:
        /// <c>UnitStats</c> liefert hier den BaseDamage der aktuell equippten Waffe
        /// nur dann zurueck, wenn die Waffenkategorie passt (siehe Fix Round 1).
        /// Damit erkennt der Check sowohl "gar keine Waffe" als auch "falsche
        /// Kategorie" (z. B. Aimed Shot mit blossen Faeusten — Unarmed-Fallback
        /// liefert BaseWeaponDamage&gt;0 aber BaseRangedWeaponDamage=0).
        /// NPCs erfuellen Waffen-Anforderungen immer: ihr Template kennt keine
        /// ausgeruestete Waffe. Das Schild folgt <see cref="IUnitStats.HasShield"/>,
        /// derselben Quelle wie die Block-Chance.
        /// </summary>
        static CastResult CheckEquipment(ICombatUnit caster, SpellTemplate spell)
        {
            long req = spell.RequiredEquipment;
            if (req == 0L) { return CastResult.Success; }

            IUnitStats stats = caster.Stats;
            if (stats == null) { return CastResult.Success; }

            switch (req)
            {
                case RequiredEquipmentMelee:
                    if (caster.IsPlayer && stats.BaseWeaponDamage <= 0) { return CastResult.NoMeleeWeapon; }
                    break;
                case RequiredEquipmentShield:
                    if (!stats.HasShield) { return CastResult.NoShield; }
                    break;
                case RequiredEquipmentRanged:
                    if (caster.IsPlayer && stats.BaseRangedWeaponDamage <= 0) { return CastResult.NoRangedWeapon; }
                    break;
                default:
                    break;
            }
            return CastResult.Success;
        }

        /// <summary>
        /// Harter Guard fuer Ranged-Spells (Aimed Shot / Multi-Shot / ...) auf
        /// tote Ziele: ein Bogenschuss auf eine Leiche ergibt nie Sinn,
        /// unabhaengig vom <see cref="SpellAttributes.CanTargetDead"/>-Flag in
        /// den Source-Daten. Der allgemeine <c>CheckTarget</c>-Pfad blockt das
        /// zwar schon \u2014 aber nur, wenn das Flag fehlt; <c>CanTargetDead</c>
        /// existiert fuer Effekte wie Resurrect/Loot und darf bei Ranged nicht
        /// versehentlich Schusswaffen freischalten.
        /// </summary>
        static CastResult CheckRangedAgainstDeadTarget(SpellTemplate spell, ICombatUnit target)
        {
            if (spell.RequiredEquipment != RequiredEquipmentRanged) { return CastResult.Success; }
            if (target == null) { return CastResult.Success; }
            if (target.IsDead) { return CastResult.TargetDead; }
            return CastResult.Success;
        }

        static CastResult CheckTarget(ICombatUnit caster, SpellTemplate spell, ICombatUnit target)
        {
            // Skillshots zielen gerichtet (Cursor/Blickrichtung), nicht auf ein
            // vorab gewaehltes Unit-Ziel. Die Faction-Pruefung erfolgt erst beim
            // Treffer (ServerProjectile). Daher hier kein Unit-Ziel-Zwang.
            if (spell.IsSkillshot) { return CastResult.Success; }

            bool selfOnly = SpellUtils.IsSelfOnly(spell);
            if (selfOnly)
            {
                return CastResult.Success;
            }

            bool requiresTarget = SpellUtils.RequiresTarget(spell);
            if (requiresTarget && (target == null || ReferenceEquals(target, caster)
                                   && (spell.Attributes & SpellAttributes.CantTargetSelf) != 0))
            {
                return CastResult.NoTarget;
            }
            if (target == null) { return CastResult.Success; }

            bool targetIsCaster = ReferenceEquals(target, caster);
            bool canFriendly = SpellUtils.CanTargetFriendly(spell);
            bool canHostile = SpellUtils.CanTargetHostile(spell);

            // Self ist nur erlaubt wenn der Spell explizit Friendly-Targets traegt
            // (z.B. Heal/Buff) oder als Self-Only deklariert ist. Hostile-only Spells
            // (Fireball, Snare, etc.) duerfen NIE auf den Caster selbst landen,
            // auch wenn das CantTargetSelf-Attribute in den Source-Daten fehlt.
            if (targetIsCaster)
            {
                if ((spell.Attributes & SpellAttributes.CantTargetSelf) != 0)
                {
                    return CastResult.TargetSelf;
                }
                if (!canFriendly)
                {
                    return CastResult.TargetSelf;
                }
            }

            bool targetDead = target.IsDead;
            bool resurrects = HasResurrectEffect(spell);
            bool allowDead = resurrects || (spell.Attributes & SpellAttributes.CanTargetDead) != 0;
            if (targetDead && !allowDead) { return CastResult.TargetDead; }
            // Die Resurrect-Spells tragen kein CanTargetDead; ihr Effekt verlangt einen toten Spieler.
            if (resurrects && (!targetDead || !target.IsPlayer)) { return CastResult.InvalidTarget; }

            // Ein angreifbarer Spieler ist zugleich ein gueltiges freundliches Ziel; ein Spell passt, wenn eine Seite passt.
            bool friendly = CombatRelations.IsFriendlyTarget(caster, target);
            bool usable = (canFriendly && friendly) || (canHostile && CombatRelations.MayHarm(caster, target));
            if (!targetIsCaster && !usable) { return friendly ? CastResult.TargetFriendly : CastResult.TargetHostile; }
            if (CombatRelations.AttacksProtectedPlayer(caster, target, spell)) { return CastResult.TargetFriendly; }

            bool targetNotInCombat = (spell.Attributes & SpellAttributes.TargetNotInCombat) != 0;
            if (targetNotInCombat && !targetIsCaster && target.IsInCombat) { return CastResult.TargetInCombat; }
            return CastResult.Success;
        }

        /// <summary>True, wenn ein aktiver Effekt-Slot des Spells wiederbelebt.</summary>
        static bool HasResurrectEffect(SpellTemplate spell)
        {
            int effectCount = spell.EffectCount;
            for (int slot = 1; slot <= effectCount; slot++)
            {
                if (spell.GetEffect(slot).Effect == SpellEffect.Resurrect) { return true; }
            }
            return false;
        }

        static CastResult CheckRange(ICombatUnit caster, SpellTemplate spell, ICombatUnit target)
        {
            // Skillshots haben kein Unit-Ziel — die Reichweite begrenzt das
            // Projektil ueber seine Flugbahn, nicht eine Distanz zum Ziel.
            if (spell.IsSkillshot) { return CastResult.Success; }

            if (spell.Range <= 0f || target == null || ReferenceEquals(target, caster))
            {
                return CastResult.Success;
            }
            float maxCells = SpellUtils.RangeToCells(spell.Range);
            float minCells = SpellUtils.RangeToCells(spell.RangeMin);
            float cells = CellMapSpace.CellDistance(target.Position - caster.Position);
            if (cells > maxCells) { return CastResult.OutOfRange; }
            if (minCells > 0f && cells < minCells) { return CastResult.TooClose; }
            return CastResult.Success;
        }
    }
}
