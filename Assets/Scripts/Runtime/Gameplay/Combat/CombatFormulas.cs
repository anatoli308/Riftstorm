using UnityEngine;

namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Server-seitige Schadens- und Hit-Resolution-Formeln. Portiert aus dem
    /// C++-Vorbild (SoF/Steam-Server, <c>CombatFormulas::Config</c>) auf die
    /// Riftstorm-Datenstruktur. Die Chancen stehen als reine <c>Get*Chance</c>-
    /// Funktionen bereit (testbar, auch vom HUD genutzt); nur die <c>Roll*</c>-
    /// und <c>Calculate*</c>-Funktionen wuerfeln.
    ///
    /// <para>
    /// Reine Static-Klasse, keine Allokationen pro Hit. Würfelt mit
    /// <see cref="UnityEngine.Random"/> (server-only, kein Determinismus
    /// erforderlich für Phase 4).
    /// </para>
    /// </summary>
    public static class CombatFormulas
    {
        // ---------------------------------------------------------------------
        // Config-Konstanten (1:1 aus C++ CombatFormulas::Config übernommen)
        // ---------------------------------------------------------------------

        /// <summary>Schaden-Multiplikator bei Crit (C++: <c>CRIT_MULTIPLIER</c>).</summary>
        public const float CritMultiplier = 2f;

        /// <summary>Schaden-Multiplikator bei Glancing Blow (C++: <c>GLANCING_MULTIPLIER</c>).</summary>
        public const float GlancingMultiplier = 0.7f;

        /// <summary>± Streuung um den Grundschaden (C++: <c>DAMAGE_VARIANCE</c>).</summary>
        public const float DamageVariance = 0.10f;

        /// <summary>Konstante in der Armor-Reduktionsformel (C++: <c>ARMOR_CONSTANT</c>).</summary>
        public const float ArmorConstant = 400f;

        /// <summary>Obergrenze für Armor-Schadensreduktion in Prozent.</summary>
        public const int MaxArmorReductionPercent = 75;

        /// <summary>Basis-Trefferchance in Prozent (C++: <c>BASE_HIT_CHANCE</c>).</summary>
        public const int BaseHitChance = 95;

        /// <summary>Basis-Crit-Chance in Prozent (C++: <c>BASE_CRIT_CHANCE</c>).</summary>
        public const int BaseCritChance = 5;

        /// <summary>Basis-Dodge-Chance in Prozent (C++: <c>BASE_DODGE_CHANCE</c>).</summary>
        public const int BaseDodgeChance = 5;

        /// <summary>Basis-Parry-Chance in Prozent (C++: <c>BASE_PARRY_CHANCE</c>,
        /// <c>CombatFormulas.h</c> L95). Wird in <see cref="GetParryChance"/>
        /// nur addiert, wenn der Verteidiger überhaupt eine Waffe trägt.</summary>
        public const int BaseParryChance = 5;

        /// <summary>Cap fuer Parry- bzw. Block-Chance (Source: <c>clamp(0, 75)</c>).</summary>
        public const int MaxAvoidanceChance = 75;

        /// <summary>Maximale Level-Differenz, die Hit/Crit/Resist beeinflusst (C++: <c>MAX_LEVEL_DIFF</c>).</summary>
        public const int MaxLevelDiff = 10;

        /// <summary>Trefferchance-Malus pro Level Rueckstand des Angreifers (C++: <c>MISS_PER_LEVEL</c>).</summary>
        public const int MissPerLevel = 5;

        /// <summary>Crit-Malus pro Level Rueckstand des Angreifers (C++: <c>getCritChance</c>).</summary>
        public const int CritPenaltyPerLevel = 2;

        /// <summary>Resist-Chance pro Level Rueckstand des Casters (C++: <c>RESIST_PER_LEVEL</c>).</summary>
        public const int ResistPerLevel = 3;

        /// <summary>Resistenz-Punkte pro 1 % Resist-Chance (C++: <c>resistance / 10</c>).</summary>
        public const int ResistancePerResistPercent = 10;

        /// <summary>Schaden-Multiplikator bei Block (C++: <c>0.7f</c>, also 30 % weniger Schaden).</summary>
        public const float BlockMultiplier = 0.7f;

        /// <summary>Schaden-Multiplikator bei teilweisem Resist (C++: die Haelfte wird resistet).</summary>
        public const float PartialResistMultiplier = 0.5f;

        /// <summary>
        /// Skill-Punkte pro 1 % Trefferchance-Bonus (Riftstorm-Erweiterung). Die
        /// NPC-Templates fuehren <c>melee_skill</c>/<c>ranged_skill</c> (5..125), die
        /// im Original-Server zwar geladen, aber nie in die Hit-Formel verrechnet
        /// wurden (<c>// TODO: Add hit rating</c>). Mit Faktor 25 ergibt sich ein
        /// moderater Bonus von 0..5 %, der exakt in den Headroom bis zum 100 %-Cap
        /// passt und vor allem den Level-Malus gegen hoehere Ziele abfedert.
        /// Einheiten liefern den fertigen Bonus ueber
        /// <see cref="IUnitStats.MeleeHitBonus"/>/<see cref="IUnitStats.RangedHitBonus"/>.
        /// </summary>
        public const int SkillPerHitPercent = 25;

        /// <summary>Schadens-Untergrenze (C++: <c>MIN_DAMAGE</c>).</summary>
        public const int MinDamage = 1;

        // ---------------------------------------------------------------------
        // Hit-Resolution
        // ---------------------------------------------------------------------

        /// <summary>
        /// Level-Rueckstand des Angreifers auf das Ziel, begrenzt auf
        /// <see cref="MaxLevelDiff"/>. 0, wenn der Angreifer gleichauf oder hoeher
        /// ist: wie im C++-Vorbild bestraft nur ein Rueckstand, ein Vorsprung
        /// bringt keinen Bonus.
        /// </summary>
        public static int GetLevelDeficit(IUnitStats attacker, IUnitStats victim)
        {
            if (attacker == null || victim == null) { return 0; }
            return Mathf.Clamp(victim.Level - attacker.Level, 0, MaxLevelDiff);
        }

        /// <summary>
        /// Trefferchance in Prozent (C++: <c>getHitChance</c>):
        /// <see cref="BaseHitChance"/> minus <see cref="MissPerLevel"/> pro Level
        /// Rueckstand, plus <paramref name="hitBonus"/> (Riftstorm-Erweiterung aus
        /// Waffen-Skill). Immer mindestens 1 %.
        /// </summary>
        public static int GetHitChance(IUnitStats attacker, IUnitStats victim, int hitBonus = 0)
        {
            int chance = BaseHitChance
                         - (GetLevelDeficit(attacker, victim) * MissPerLevel)
                         + Mathf.Max(0, hitBonus);
            return Mathf.Clamp(chance, 1, 100);
        }

        /// <summary>
        /// Crit-Chance in Prozent (C++: <c>getCritChance</c>):
        /// <see cref="BaseCritChance"/> plus <paramref name="critRating"/> der
        /// passenden Schule, minus <see cref="CritPenaltyPerLevel"/> pro Level Rueckstand.
        /// </summary>
        public static int GetCritChance(IUnitStats attacker, IUnitStats victim, int critRating)
        {
            int chance = BaseCritChance
                         + critRating
                         - (GetLevelDeficit(attacker, victim) * CritPenaltyPerLevel);
            return Mathf.Clamp(chance, 0, 100);
        }

        /// <summary>
        /// Dodge-Chance in Prozent (C++: <c>getDodgeChance</c>):
        /// <see cref="BaseDodgeChance"/> + <c>AGI/20</c> + DodgeRating +
        /// DodgeChanceBonus, Cap <see cref="MaxAvoidanceChance"/>.
        /// </summary>
        public static int GetDodgeChance(IUnitStats victim)
        {
            if (victim == null) { return 0; }
            int raw = BaseDodgeChance
                      + (victim.Agility / 20)
                      + victim.DodgeChance
                      + victim.DodgeChanceBonus;
            return Mathf.Clamp(raw, 0, MaxAvoidanceChance);
        }

        /// <summary>
        /// Chance in Prozent, dass ein magischer Treffer teilweise resistet wird
        /// (C++: <c>getResistChance</c>): <see cref="ResistPerLevel"/> pro Level
        /// Rueckstand plus 1 % je <see cref="ResistancePerResistPercent"/> Punkte
        /// Schul-Resistenz, Cap <see cref="MaxAvoidanceChance"/>.
        /// </summary>
        public static int GetResistChance(IUnitStats attacker, IUnitStats victim, int resistValue)
        {
            int raw = (GetLevelDeficit(attacker, victim) * ResistPerLevel)
                      + (Mathf.Max(0, resistValue) / ResistancePerResistPercent);
            return Mathf.Clamp(raw, 0, MaxAvoidanceChance);
        }

        /// <summary>
        /// Crit-Chance eines Heals in Prozent: <see cref="BaseCritChance"/> +
        /// SpellCrit + <c>WIL/40</c> (Riftstorm-Erweiterung, nur im Heal-Pfad).
        /// </summary>
        public static int GetHealCritChance(IUnitStats caster)
        {
            if (caster == null) { return 0; }
            return Mathf.Clamp(BaseCritChance + caster.SpellCritChance + (caster.Willpower / 40), 0, 100);
        }

        /// <summary>
        /// Würfelt das Hit-Ergebnis für einen physischen Angriff (Auto-Attack oder
        /// physische Fähigkeit). Reihenfolge wie im C++-Vorbild (<c>rollToHit</c>):
        /// Miss → Dodge → Parry → Block → Glancing → Crit → Hit.
        /// </summary>
        /// <param name="attacker">Angreifer.</param>
        /// <param name="victim">Verteidiger.</param>
        /// <param name="ranged">
        /// True für Fernkampf: Trefferbonus und Crit kommen dann aus
        /// <see cref="IUnitStats.RangedHitBonus"/>/<see cref="IUnitStats.RangedCritChance"/>
        /// statt aus den Melee-Werten.
        /// </param>
        /// <param name="flags">Einschraenkungen des Angriffs, z. B. nicht ausweichbar.</param>
        public static HitResult RollPhysicalHit(
            IUnitStats attacker, IUnitStats victim, bool ranged = false, AttackFlags flags = AttackFlags.None)
        {
            int hitBonus = ranged ? attacker.RangedHitBonus : attacker.MeleeHitBonus;
            if ((flags & AttackFlags.CantMiss) == 0 && Roll100() >= GetHitChance(attacker, victim, hitBonus))
            {
                return HitResult.Miss;
            }

            if ((flags & AttackFlags.CantDodge) == 0 && Roll100() < GetDodgeChance(victim))
            {
                return HitResult.Dodge;
            }

            // Parry erfordert eine Waffe (Source: Player-Pfad checkt hasWeaponEquipped,
            // NPC-Pfad lässt es zu). <see cref="GetParryChance"/> kapselt Base+Rating+Bonus+
            // CRG/30 und Cap 75 %. Liefert 0, wenn keine Waffe vorhanden.
            int parryChance = (flags & AttackFlags.CantParry) == 0 ? GetParryChance(victim, victim.HasWeapon) : 0;
            if (parryChance > 0 && Roll100() < parryChance)
            {
                return HitResult.Parry;
            }

            // Block erfordert ein Schild — siehe Source <c>hasShieldEquipped</c> bzw.
            // <c>ShieldSkill > 0</c> für NPCs. Aggregat aus BlockRating+Bonus+SLD/5+FRT/30,
            // Cap 75 %. Block setzt den Angriff nicht ab, reduziert ihn aber um
            // <see cref="BlockMultiplier"/>.
            int blockChance = (flags & AttackFlags.CantBlock) == 0 ? GetBlockChance(victim, victim.HasShield) : 0;
            if (blockChance > 0 && Roll100() < blockChance)
            {
                return HitResult.Block;
            }

            // Glancing Blow: gegen Ziele, die 3+ Level ueber dem Angreifer liegen,
            // streift der Schlag nur. Source-Parity zu CombatFormulas.cpp:
            // 10 % pro Level jenseits der ersten 2. Der Schaden sinkt dann auf
            // GlancingMultiplier.
            int levelDeficit = GetLevelDeficit(attacker, victim);
            if (levelDeficit > 2 && Roll100() < (levelDeficit - 2) * 10)
            {
                return HitResult.GlancingBlow;
            }

            int critRating = ranged ? attacker.RangedCritChance : attacker.MeleeCritChance;
            if ((flags & AttackFlags.CantCrit) == 0 && Roll100() < GetCritChance(attacker, victim, critRating))
            {
                return HitResult.Crit;
            }

            return HitResult.Hit;
        }

        // ---------------------------------------------------------------------
        // Parry/Block — Avoidance-Helpers (Phase 16D, Source-faithful + FRT/CRG)
        // ---------------------------------------------------------------------

        /// <summary>
        /// Aggregierte Parry-Chance fuer einen Verteidiger. Source-Pipeline aus
        /// <c>CombatFormulas.cpp</c> L162-184 (<c>getParryChance</c>):
        /// <c>BASE_PARRY_CHANCE + ParryRating + ParryChanceBonus</c>, geclamped auf 0..75.
        /// Riftstorm-Erweiterung: zusaetzlich <c>CRG/30 %</c>, damit das Courage-
        /// Attribut Combat-relevant wird.
        /// </summary>
        /// <param name="victim">Der potentielle Parrier.</param>
        /// <param name="hasWeapon">
        /// Ob der Verteidiger eine Waffe traegt. Falls <c>false</c>, liefert die
        /// Methode 0 (Source: Player-Pfad checkt <c>hasWeaponEquipped</c>; NPCs
        /// rufen die Methode nur mit <c>true</c> auf).
        /// </param>
        /// <returns>Parry-Chance in Prozent, 0..75.</returns>
        public static int GetParryChance(IUnitStats victim, bool hasWeapon)
        {
            if (victim == null || !hasWeapon) { return 0; }
            int raw = BaseParryChance
                      + victim.ParryRating
                      + victim.ParryChanceBonus
                      + (victim.Courage / 30);
            return Mathf.Clamp(raw, 0, MaxAvoidanceChance);
        }

        /// <summary>
        /// Aggregierte Block-Chance fuer einen Verteidiger. Source-Pipeline aus
        /// <c>CombatFormulas.cpp</c> L186-222 (<c>getBlockChance</c>):
        /// <c>BlockRating + BlockChanceBonus + ShieldSkill/5</c>, geclamped auf 0..75.
        /// Source hat <em>kein</em> Base-Block — Schild ist Pflicht (Player:
        /// <c>hasShieldEquipped</c>, NPC: <c>ShieldSkill > 0</c>). Riftstorm-
        /// Erweiterung: <c>FRT/30 %</c>, damit Fortitude jenseits des HP-Pools
        /// einen Defense-Nutzen hat.
        /// </summary>
        /// <param name="victim">Der potentielle Blocker.</param>
        /// <param name="hasShield">Ob ein Schild verfuegbar ist.</param>
        /// <returns>Block-Chance in Prozent, 0..75.</returns>
        public static int GetBlockChance(IUnitStats victim, bool hasShield)
        {
            if (victim == null || !hasShield) { return 0; }
            int raw = victim.BlockRating
                      + victim.BlockChanceBonus
                      + (victim.ShieldSkill / 5)
                      + (victim.Fortitude / 30);
            return Mathf.Clamp(raw, 0, MaxAvoidanceChance);
        }

        // ---------------------------------------------------------------------
        // Schaden
        // ---------------------------------------------------------------------

        /// <summary>
        /// Berechnet kompletten Melee-Schaden inkl. Hit-Roll, Strength-Skalierung,
        /// Variance, Armor-Reduktion und Crit-Bonus.
        /// </summary>
        /// <param name="attacker">Angreifer.</param>
        /// <param name="victim">Verteidiger.</param>
        /// <param name="weapon">Transiente Waffen-Definition (Base-Damage/Range).</param>
        public static DamageInfo CalculateMeleeDamage(IUnitStats attacker, IUnitStats victim, Riftstorm.Gameplay.Combat.WeaponDefinition weapon)
        {
            HitResult hit = RollPhysicalHit(attacker, victim, weapon.IsRanged);

            // Bei Miss/Dodge/Parry/Resist/Immune → kein Schaden.
            if (hit is HitResult.Miss or HitResult.Dodge or HitResult.Parry or HitResult.Resist or HitResult.Immune)
            {
                return new DamageInfo
                {
                    HitResult = hit,
                    BaseDamage = 0,
                    FinalDamage = 0,
                    Absorbed = 0,
                };
            }

            // 1) Grundschaden: Waffe + WeaponDamage-Bonus aus Item-Stats
            //    (Original 'WeaponValue' / StatId.WeaponValue, Phase 16C) +
            //    halber Strength-Bonus (vereinfachte Source-Parity-Formel).
            //    <see cref="IUnitStats.WeaponDamage"/> wird bei Spielern aus
            //    <c>PlayerStats.GetTotal(StatId.WeaponValue)</c> aggregiert
            //    (UnitStats-Routing) — damit fliessen Waffen- und Ruestungs-
            //    Item-Boni hier in den Melee-Schaden.
            int baseDamage = weapon.BaseDamage + attacker.WeaponDamage + (attacker.Strength / 2);

            // 2) Variance (± DamageVariance).
            float varianceMul = 1f + Random.Range(-DamageVariance, DamageVariance);
            int afterVariance = Mathf.RoundToInt(baseDamage * varianceMul);

            // 3) Armor-Reduktion.
            int afterArmor = ApplyArmorReduction(afterVariance, victim.Armor, victim.Level);
            int absorbedByArmor = Mathf.Max(0, afterVariance - afterArmor);

            // 4) Crit-/Glancing-Multiplier.
            int finalDamage = hit switch
            {
                HitResult.Crit => Mathf.RoundToInt(afterArmor * CritMultiplier),
                HitResult.GlancingBlow => Mathf.RoundToInt(afterArmor * GlancingMultiplier),
                HitResult.Block => Mathf.RoundToInt(afterArmor * BlockMultiplier),
                _ => afterArmor,
            };

            // 4b) Aura-Modifier (ModifyDamageDealtPct / ModifyDamageReceivedPct).
            //     Melee ist immer physisch (Schul-Index 0).
            finalDamage = ApplyDamageAuraModifiers(finalDamage, attacker, victim, 0);

            // 5) Floor.
            finalDamage = Mathf.Max(MinDamage, finalDamage);

            return new DamageInfo
            {
                HitResult = hit,
                BaseDamage = baseDamage,
                FinalDamage = finalDamage,
                Absorbed = absorbedByArmor,
            };
        }

        /// <summary>
        /// Reduziert Schaden anhand Armor und Opfer-Level. Formel:
        /// <c>reduction = armor / (armor + ArmorConstant * level)</c>, capped auf
        /// <see cref="MaxArmorReductionPercent"/>.
        /// </summary>
        public static int ApplyArmorReduction(int damage, int armor, int level)
        {
            if (armor <= 0 || damage <= 0)
            {
                return damage;
            }
            float effectiveLevel = Mathf.Max(1, level);
            float reduction = armor / (armor + ArmorConstant * effectiveLevel);
            float cap = MaxArmorReductionPercent / 100f;
            if (reduction > cap)
            {
                reduction = cap;
            }
            return Mathf.RoundToInt(damage * (1f - reduction));
        }

        // ---------------------------------------------------------------------
        // Würfel-Helfer
        // ---------------------------------------------------------------------

        /// <summary>Würfelt einen Wert in [0,100). Server-only.</summary>
        public static int Roll100() => Random.Range(0, 100);

        /// <summary>True, wenn ein Roll-100 die Chance unterschreitet.</summary>
        public static bool RollChance(int percent) => Roll100() < percent;

        // ---------------------------------------------------------------------
        // Spell-Hit / Spell-Damage / Spell-Heal
        // ---------------------------------------------------------------------

        /// <summary>± Streuung um den Heal-Grundwert.</summary>
        public const float HealVariance = 0.05f;

        /// <summary>
        /// Konstante in der Resist-Reduktionsformel (C++: <c>resistConstant = 100</c>).
        /// Bewusst nicht level-skaliert: 100 Resistenz halbieren den Schaden.
        /// </summary>
        public const float ResistConstant = 100f;

        /// <summary>Obergrenze fuer Resist-Schadensreduktion in Prozent.</summary>
        public const int MaxResistReductionPercent = 75;

        /// <summary>
        /// Reduziert magischen Schaden anhand der Schul-Resistenz des Opfers
        /// (C++: <c>calculateResistReduction</c>):
        /// <c>reduction = resist / (resist + ResistConstant)</c>, capped auf
        /// <see cref="MaxResistReductionPercent"/>.
        /// </summary>
        public static int ApplyResistReduction(int damage, int resist)
        {
            if (resist <= 0 || damage <= 0)
            {
                return damage;
            }
            float reduction = resist / (resist + ResistConstant);
            float cap = MaxResistReductionPercent / 100f;
            if (reduction > cap)
            {
                reduction = cap;
            }
            return Mathf.RoundToInt(damage * (1f - reduction));
        }

        /// <summary>
        /// Wuerfelt das Hit-Ergebnis fuer einen magischen Spell. Reihenfolge wie im
        /// C++-Vorbild (<c>rollToHit</c>): Miss → Resist → Crit → Hit. Kein
        /// Dodge/Parry/Block — die gelten nur fuer physische Angriffe
        /// (<see cref="RollPhysicalHit"/>). <see cref="HitResult.Resist"/> ist ein
        /// teilweiser Resist (<see cref="PartialResistMultiplier"/>), kein Fehlschlag.
        /// </summary>
        /// <param name="attacker">Caster.</param>
        /// <param name="victim">Ziel.</param>
        /// <param name="resistValue">Resistenz des Ziels gegen die Schule des Spells.</param>
        /// <param name="flags">Einschraenkungen des Angriffs, z. B. kein Crit.</param>
        public static HitResult RollSpellHit(
            IUnitStats attacker, IUnitStats victim, int resistValue = 0, AttackFlags flags = AttackFlags.None)
        {
            if ((flags & AttackFlags.CantMiss) == 0 && Roll100() >= GetHitChance(attacker, victim))
            {
                return HitResult.Miss;
            }

            if (Roll100() < GetResistChance(attacker, victim, resistValue))
            {
                return HitResult.Resist;
            }

            if ((flags & AttackFlags.CantCrit) == 0
                && Roll100() < GetCritChance(attacker, victim, attacker.SpellCritChance))
            {
                return HitResult.Crit;
            }

            return HitResult.Hit;
        }

        /// <summary>
        /// Berechnet Spell-Schaden. <paramref name="effectValue"/> ist der bereits
        /// per <c>ScaleFormula</c> evaluierte Effekt-Wert (Source-Datentabelle).
        /// <paramref name="isMagical"/> entscheidet zwischen Intelligence-Bonus +
        /// Resist-Reduktion (magisch) und Strength-Bonus + Armor-Reduktion
        /// (physikalisch, z.B. <c>WeaponDamage</c>-Effekt). <paramref name="resistValue"/>
        /// ist die schul-spezifische Resistenz des Opfers (z.B. <c>ResistFire</c>).
        /// <paramref name="weaponPercent"/> aktiviert die FLARE-kanonische
        /// <c>WeaponDamage</c>-Semantik: <paramref name="effectValue"/> ist dann
        /// ein <b>Prozent-Multiplier</b> auf den effektiven Waffenschaden
        /// (<c>weapon.BaseDamage + WeaponValue-Stat</c>), nicht ein flacher Bonus.
        /// <paramref name="useRangedWeapon"/> kennzeichnet einen Fernkampf-Angriff:
        /// die Ranged-Waffe (Bow/Crossbow/Gun) skaliert den Schaden (Aimed Shot
        /// vs. Sinister Strike), und Trefferbonus sowie Crit kommen aus den
        /// Ranged-Werten.
        /// <para>
        /// Die Schule bestimmt den Hit-Roll wie im Source (<c>rollToHit</c>):
        /// physische Angriffe — Auto-Attacks genauso wie physische Fähigkeiten —
        /// koennen ausgewichen, pariert, geblockt und gestreift werden
        /// (<see cref="RollPhysicalHit"/>); magische koennen teilweise resistet
        /// werden (<see cref="RollSpellHit"/>).
        /// </para>
        /// <paramref name="flags"/> traegt die Einschraenkungen aus den
        /// Spell-Attributen (nicht ausweichbar, ignoriert Ruestung usw.).
        /// </summary>
        public static DamageInfo CalculateSpellDamage(
            IUnitStats attacker,
            IUnitStats victim,
            int effectValue,
            bool isMagical,
            int resistValue,
            bool weaponPercent = false,
            bool useRangedWeapon = false,
            int damageSchoolIndex = 0,
            AttackFlags flags = AttackFlags.None)
        {
            if ((flags & AttackFlags.IgnoreResistances) != 0)
            {
                resistValue = 0;
            }

            HitResult hit = isMagical
                ? RollSpellHit(attacker, victim, resistValue, flags)
                : RollPhysicalHit(attacker, victim, useRangedWeapon, flags);

            if (hit is HitResult.Miss or HitResult.Immune or HitResult.Dodge or HitResult.Parry)
            {
                return new DamageInfo
                {
                    HitResult = hit,
                    BaseDamage = effectValue,
                    FinalDamage = 0,
                    Absorbed = 0,
                };
            }

            // 1) Grundschaden.
            //    a) WeaponDamage-Spell (weaponPercent=true): effectValue ist %
            //       auf den effektiven Waffenschaden (BaseDamage des Items +
            //       WeaponValue/RangedWeaponValue-Stat), plus halbierter
            //       STR-Bonus (Skill-Anteil).
            //    b) Magic-Spell:        flat effectValue + INT/20.
            //    c) Phys-Flat-Spell:    flat effectValue + STR/10 + Waffenschaden.
            int baseDamage;
            if (weaponPercent && !isMagical)
            {
                int weaponBase = useRangedWeapon ? attacker.BaseRangedWeaponDamage : attacker.BaseWeaponDamage;
                int weaponStat = useRangedWeapon ? attacker.RangedWeaponDamage : attacker.WeaponDamage;
                int totalWeapon = weaponBase + weaponStat;
                int weaponContribution = (int)((long)totalWeapon * effectValue / 100);
                // Skill-Bonus: Melee skaliert mit STR/10 (Original CombatFormulas.cpp L417),
                // Ranged mit AGI/14 (Riftstorm-Erweiterung, Classic-Hunter-RAP-Faktor).
                // Im Source-Original gab es keinen Ranged-eigenen Stat-Pfad — Bogenschuetzen
                // skalierten ueber dieselbe STR-Formel. Wir trennen das hier bewusst, damit
                // AGI-Builds mechanisch sinnvoll sind.
                int skillBonus = useRangedWeapon ? (attacker.Agility / 14) : (attacker.Strength / 10);
                baseDamage = Mathf.Max(0, weaponContribution + skillBonus);
            }
            else
            {
                int attributeBonus = isMagical
                    ? (attacker.Intelligence / 20)
                    : (attacker.Strength / 10) + attacker.WeaponDamage;
                baseDamage = Mathf.Max(0, effectValue + attributeBonus);
            }

            // 2) Variance (± DamageVariance).
            float varianceMul = 1f + Random.Range(-DamageVariance, DamageVariance);
            int afterVariance = Mathf.RoundToInt(baseDamage * varianceMul);

            // 3) Mitigation (Armor fuer phys, Resist fuer magisch).
            int victimArmor = (flags & AttackFlags.IgnoreArmor) != 0 ? 0 : victim.Armor;
            int afterMitigation = isMagical
                ? ApplyResistReduction(afterVariance, resistValue)
                : ApplyArmorReduction(afterVariance, victimArmor, victim.Level);
            int absorbed = Mathf.Max(0, afterVariance - afterMitigation);

            // 4) Hit-Mods.
            int finalDamage = hit switch
            {
                HitResult.Crit => Mathf.RoundToInt(afterMitigation * CritMultiplier),
                HitResult.GlancingBlow => Mathf.RoundToInt(afterMitigation * GlancingMultiplier),
                HitResult.Block => Mathf.RoundToInt(afterMitigation * BlockMultiplier),
                HitResult.Resist => Mathf.RoundToInt(afterMitigation * PartialResistMultiplier),
                _ => afterMitigation,
            };

            // 4b) Aura-Modifier (ModifyDamageDealtPct / ModifyDamageReceivedPct).
            finalDamage = ApplyDamageAuraModifiers(finalDamage, attacker, victim, damageSchoolIndex);

            // 5) Floor.
            finalDamage = Mathf.Max(MinDamage, finalDamage);

            return new DamageInfo
            {
                HitResult = hit,
                BaseDamage = baseDamage,
                FinalDamage = finalDamage,
                Absorbed = absorbed,
            };
        }

        /// <summary>
        /// Berechnet Heal-Betrag. <paramref name="effectValue"/> ist der bereits
        /// per <c>ScaleFormula</c> evaluierte Effekt-Wert. Skaliert mit Willpower
        /// (haupt) und Intelligence (sekundaer), rollt Crit
        /// (<c>SpellCritChance</c> inkl. <c>INT/30</c> + <c>WIL/40</c> aus diesem
        /// Heal-Pfad — Heal-only, damit WIL nicht auf Spell-Damage-Crit leakt),
        /// addiert Variance. <paramref name="victim"/> wird nur fuer
        /// <c>ModifyHealingRecvPct</c>-Auren benoetigt — darf <c>null</c> sein
        /// (Self-Heal, Tests). Overheal-Cap erfolgt im Caller (<c>Heal</c>-Pfad).
        /// </summary>
        public static int CalculateSpellHeal(IUnitStats caster, IUnitStats victim, int effectValue)
        {
            if (effectValue <= 0) { return 0; }

            int attributeBonus = (caster.Willpower / 15) + (caster.Intelligence / 30);
            int baseHeal = Mathf.Max(0, effectValue + attributeBonus);

            float varianceMul = 1f + Random.Range(-HealVariance, HealVariance);
            int afterVariance = Mathf.RoundToInt(baseHeal * varianceMul);

            if (Roll100() < GetHealCritChance(caster))
            {
                afterVariance = Mathf.RoundToInt(afterVariance * CritMultiplier);
            }

            // Aura-Modifier (ModifyHealingDealtPct / ModifyHealingRecvPct).
            afterVariance = ApplyHealingAuraModifiers(afterVariance, caster, victim);

            return Mathf.Max(0, afterVariance);
        }

        /// <summary>
        /// Wendet <c>ModifyDamageDealtPct</c> (Caster) und
        /// <c>ModifyDamageReceivedPct</c> (Opfer) multiplikativ an. Beide
        /// Modifier sind ganzzahlige Prozentwerte (z.B. <c>+25</c> = +25 %).
        /// Stacking ist <em>multiplikativ</em> (Caster-Mod × Opfer-Mod), wie
        /// im C++-Vorbild (<c>AuraSystem::getAuraModifier</c>). Der
        /// <paramref name="damageSchoolIndex"/> filtert die
        /// <c>ModifyDamageReceivedPct</c>-Auren des Opfers schul-genau (0 =
        /// Physical), damit z. B. Fortification (Maske 1) nur physischen Schaden
        /// reduziert.
        /// </summary>
        public static int ApplyDamageAuraModifiers(int damage, IUnitStats attacker, IUnitStats victim, int damageSchoolIndex)
        {
            if (damage <= 0) { return damage; }
            float mul = 1f;
            if (attacker != null) { mul *= 1f + (attacker.DamageDealtPctMod / 100f); }
            if (victim != null) { mul *= 1f + (victim.GetDamageReceivedPctMod(damageSchoolIndex) / 100f); }
            if (mul < 0f) { mul = 0f; }
            return Mathf.RoundToInt(damage * mul);
        }

        /// <summary>
        /// Wendet <c>ModifyHealingDealtPct</c> (Heiler) und
        /// <c>ModifyHealingRecvPct</c> (Ziel) multiplikativ an. Beide
        /// Modifier sind ganzzahlige Prozentwerte.
        /// </summary>
        public static int ApplyHealingAuraModifiers(int amount, IUnitStats caster, IUnitStats victim)
        {
            if (amount <= 0) { return amount; }
            float mul = 1f;
            if (caster != null) { mul *= 1f + (caster.HealingDealtPctMod / 100f); }
            if (victim != null) { mul *= 1f + (victim.HealingReceivedPctMod / 100f); }
            if (mul < 0f) { mul = 0f; }
            return Mathf.RoundToInt(amount * mul);
        }
    }
}
