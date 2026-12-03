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
    /// <para>
    /// Die Struktur der Formeln steht hier, alle Koeffizienten kommen aus
    /// <see cref="CombatTuning.Current"/> (<c>StreamingAssets/combat/formulas.json</c>).
    /// Die Zahlen in den Kommentaren sind die Standardwerte.
    /// </para>
    /// </summary>
    public static class CombatFormulas
    {
        private const int k_PercentMax = 100;

        private static CombatTuning Tuning => CombatTuning.Current;

        // ---------------------------------------------------------------------
        // Hit-Resolution
        // ---------------------------------------------------------------------

        /// <summary>
        /// Level-Rueckstand des Angreifers auf das Ziel, begrenzt auf
        /// <see cref="CombatTuning.MaxCountedLevelDeficit"/>. 0, wenn der Angreifer gleichauf oder hoeher
        /// ist: wie im C++-Vorbild bestraft nur ein Rueckstand, ein Vorsprung
        /// bringt keinen Bonus.
        /// </summary>
        public static int GetLevelDeficit(IUnitStats attacker, IUnitStats victim)
        {
            if (attacker == null || victim == null) { return 0; }
            return Mathf.Clamp(victim.Level - attacker.Level, 0, Tuning.MaxCountedLevelDeficit);
        }

        /// <summary>
        /// Trefferchance in Prozent (C++: <c>getHitChance</c>):
        /// <see cref="CombatTuning.HitBaseChancePercent"/> minus
        /// <see cref="CombatTuning.HitMissPercentPerLevelDeficit"/> pro Level
        /// Rueckstand, plus <paramref name="hitBonus"/> (Riftstorm-Erweiterung aus
        /// Waffen-Skill) und <see cref="IUnitStats.HitRating"/>. Immer mindestens
        /// <see cref="CombatTuning.HitMinChancePercent"/>.
        /// </summary>
        public static int GetHitChance(IUnitStats attacker, IUnitStats victim, int hitBonus = 0)
        {
            CombatTuning tuning = Tuning;
            int chance = tuning.HitBaseChancePercent
                         - (GetLevelDeficit(attacker, victim) * tuning.HitMissPercentPerLevelDeficit)
                         + Mathf.Max(0, hitBonus)
                         + (attacker != null ? Mathf.Max(0, attacker.HitRating) : 0);
            return Mathf.Clamp(chance, tuning.HitMinChancePercent, tuning.HitMaxChancePercent);
        }

        /// <summary>
        /// Trefferbonus in Prozent aus einem Waffen-Skill (Riftstorm-Erweiterung): 1 % je
        /// <see cref="CombatTuning.HitWeaponSkillPerPercent"/> Punkte. Die NPC-Templates fuehren
        /// <c>melee_skill</c>/<c>ranged_skill</c> (5..125); mit 25 ergibt das 0..5 %.
        /// </summary>
        /// <param name="weaponSkill">Skill der gefuehrten Waffenart.</param>
        public static int GetHitBonusFromSkill(int weaponSkill)
        {
            return weaponSkill / Tuning.HitWeaponSkillPerPercent;
        }

        /// <summary>
        /// Crit-Chance in Prozent (C++: <c>getCritChance</c>):
        /// <see cref="CombatTuning.CritBaseChancePercent"/> plus <paramref name="critRating"/> der
        /// passenden Schule, minus <see cref="CombatTuning.CritPenaltyPercentPerLevelDeficit"/> pro Level Rueckstand.
        /// </summary>
        public static int GetCritChance(IUnitStats attacker, IUnitStats victim, int critRating)
        {
            CombatTuning tuning = Tuning;
            int chance = tuning.CritBaseChancePercent
                         + critRating
                         - (GetLevelDeficit(attacker, victim) * tuning.CritPenaltyPercentPerLevelDeficit);
            return Mathf.Clamp(chance, 0, k_PercentMax);
        }

        /// <summary>
        /// Dodge-Chance in Prozent (C++: <c>getDodgeChance</c>):
        /// <see cref="CombatTuning.DodgeBaseChancePercent"/> + <c>AGI/20</c> + DodgeRating +
        /// DodgeChanceBonus, Cap <see cref="CombatTuning.DodgeMaxChancePercent"/>.
        /// </summary>
        public static int GetDodgeChance(IUnitStats victim)
        {
            if (victim == null) { return 0; }
            CombatTuning tuning = Tuning;
            int raw = tuning.DodgeBaseChancePercent
                      + (victim.Agility / tuning.DodgeAgilityPerPercent)
                      + victim.DodgeChance
                      + victim.DodgeChanceBonus;
            return Mathf.Clamp(raw, 0, tuning.DodgeMaxChancePercent);
        }

        /// <summary>
        /// Chance in Prozent, dass ein magischer Treffer teilweise resistet wird
        /// (C++: <c>getResistChance</c>): <see cref="CombatTuning.ResistChancePercentPerLevelDeficit"/> pro Level
        /// Rueckstand plus 1 % je <see cref="CombatTuning.ResistResistancePerChancePercent"/> Punkte
        /// Schul-Resistenz, Cap <see cref="CombatTuning.ResistMaxChancePercent"/>.
        /// </summary>
        public static int GetResistChance(IUnitStats attacker, IUnitStats victim, int resistValue)
        {
            CombatTuning tuning = Tuning;
            int raw = (GetLevelDeficit(attacker, victim) * tuning.ResistChancePercentPerLevelDeficit)
                      + (Mathf.Max(0, resistValue) / tuning.ResistResistancePerChancePercent);
            return Mathf.Clamp(raw, 0, tuning.ResistMaxChancePercent);
        }

        /// <summary>
        /// Crit-Chance eines Heals in Prozent: <see cref="CombatTuning.CritBaseChancePercent"/> +
        /// SpellCrit + <c>WIL/40</c> (Riftstorm-Erweiterung, nur im Heal-Pfad).
        /// </summary>
        public static int GetHealCritChance(IUnitStats caster)
        {
            if (caster == null) { return 0; }
            CombatTuning tuning = Tuning;
            int raw = tuning.CritBaseChancePercent
                      + caster.SpellCritChance
                      + (caster.Willpower / tuning.WillpowerPerHealCritPercent);
            return Mathf.Clamp(raw, 0, k_PercentMax);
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
            // den Block-Multiplikator.
            int blockChance = (flags & AttackFlags.CantBlock) == 0 ? GetBlockChance(victim, victim.HasShield) : 0;
            if (blockChance > 0 && Roll100() < blockChance)
            {
                return HitResult.Block;
            }

            // Glancing Blow: gegen Ziele, die 3+ Level ueber dem Angreifer liegen,
            // streift der Schlag nur. Source-Parity zu CombatFormulas.cpp:
            // 10 % pro Level jenseits der ersten 2. Der Schaden sinkt dann auf
            // den Glancing-Multiplikator.
            int levelDeficit = GetLevelDeficit(attacker, victim);
            int glancingLevels = levelDeficit - Tuning.GlancingFreeLevelDeficit;
            if (glancingLevels > 0 && Roll100() < glancingLevels * Tuning.GlancingChancePercentPerLevel)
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
            CombatTuning tuning = Tuning;
            int raw = tuning.ParryBaseChancePercent
                      + victim.ParryRating
                      + victim.ParryChanceBonus
                      + (victim.Courage / tuning.ParryCouragePerPercent);
            return Mathf.Clamp(raw, 0, tuning.ParryMaxChancePercent);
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
            CombatTuning tuning = Tuning;
            int raw = victim.BlockRating
                      + victim.BlockChanceBonus
                      + (victim.ShieldSkill / tuning.BlockShieldSkillPerPercent)
                      + (victim.Fortitude / tuning.BlockFortitudePerPercent);
            return Mathf.Clamp(raw, 0, tuning.BlockMaxChancePercent);
        }

        // ---------------------------------------------------------------------
        // Schaden
        // ---------------------------------------------------------------------

        /// <summary>
        /// Reduziert Schaden anhand Armor und Angreifer-Level. Formel:
        /// <c>reduction = armor / (armor + ArmorConstantBase + ArmorConstantPerLevel * attackerLevel)</c>,
        /// capped auf <see cref="CombatTuning.MaxArmorReductionPercent"/>.
        /// </summary>
        /// <param name="damage">Schaden vor der Reduktion.</param>
        /// <param name="armor">Ruestung des Getroffenen.</param>
        /// <param name="attackerLevel">Level der Einheit, die den Schaden verursacht.</param>
        public static int ApplyArmorReduction(int damage, int armor, int attackerLevel)
        {
            if (armor <= 0 || damage <= 0)
            {
                return damage;
            }
            float effectiveLevel = Mathf.Max(1, attackerLevel);
            float reduction = armor / (armor + Tuning.ArmorConstantBase + Tuning.ArmorConstantPerLevel * effectiveLevel);
            float cap = Tuning.MaxArmorReductionPercent / 100f;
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

        /// <summary>
        /// Reduziert magischen Schaden anhand der Schul-Resistenz des Opfers
        /// (C++: <c>calculateResistReduction</c>):
        /// <c>reduction = resist / (resist + ResistConstant)</c>, capped auf
        /// <see cref="CombatTuning.MaxResistReductionPercent"/>. Bewusst nicht level-skaliert:
        /// 100 Resistenz halbieren den Schaden.
        /// </summary>
        public static int ApplyResistReduction(int damage, int resist)
        {
            if (resist <= 0 || damage <= 0)
            {
                return damage;
            }
            float reduction = resist / (resist + Tuning.ResistConstant);
            float cap = Tuning.MaxResistReductionPercent / 100f;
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
        /// teilweiser Resist (<see cref="CombatTuning.PartialResistMultiplier"/>), kein Fehlschlag.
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
        /// Berechnet Spell-Schaden aus dem bereits evaluierten <paramref name="effectValue"/>.
        /// <paramref name="isMagical"/> waehlt Resistenz (<paramref name="resistValue"/>) statt
        /// Ruestung als Minderung. Mit <paramref name="weaponPercent"/> ist der Wert ein Prozentsatz
        /// des Waffenschadens (<paramref name="useRangedWeapon"/>: der Fernkampfwaffe); so ein
        /// Waffenschlag wird immer wie ein physischer Angriff gewuerfelt (<see cref="RollPhysicalHit"/>),
        /// auch wenn sein Schaden einer magischen Schule gehoert. Alle uebrigen magischen Treffer
        /// wuerfeln ueber <see cref="RollSpellHit"/>. <paramref name="flags"/> traegt die
        /// Einschraenkungen aus den Spell-Attributen, <paramref name="variance"/> die Streuung um
        /// den Grundschaden (Anteil, z. B. 0.08); ohne Angabe gilt
        /// <see cref="CombatTuning.DamageVarianceFraction"/>. <paramref name="powerShare"/> ist der Anteil
        /// der Power des Angreifers, der auf den Wert kommt.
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
            AttackFlags flags = AttackFlags.None,
            float? variance = null,
            PowerShare powerShare = PowerShare.Full)
        {
            CombatTuning tuning = Tuning;
            if ((flags & AttackFlags.IgnoreResistances) != 0)
            {
                resistValue = 0;
            }

            HitResult hit = isMagical && !weaponPercent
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

            // 1) Grundschaden: Prozent des Waffenschadens oder flacher Wert, je plus Power-Bonus.
            int baseDamage;
            if (weaponPercent)
            {
                int weaponBase = useRangedWeapon ? attacker.BaseRangedWeaponDamage : attacker.BaseWeaponDamage;
                int weaponStat = useRangedWeapon ? attacker.RangedWeaponDamage : attacker.WeaponDamage;
                int totalWeapon = weaponBase + weaponStat;
                int weaponContribution = (int)((long)totalWeapon * effectValue / 100);
                int powerBonus = useRangedWeapon
                    ? PowerRules.RangedDamageBonus(attacker, powerShare)
                    : PowerRules.PhysicalDamageBonus(attacker, powerShare);
                baseDamage = Mathf.Max(0, weaponContribution + powerBonus);
            }
            else
            {
                baseDamage = GetSpellDamageBase(attacker, effectValue, isMagical, powerShare);
            }

            // 2) Variance.
            float spread = variance ?? tuning.DamageVarianceFraction;
            float varianceMul = 1f + Random.Range(-spread, spread);
            int afterVariance = Mathf.RoundToInt(baseDamage * varianceMul);

            // 3) Mitigation (Armor fuer phys, Resist fuer magisch).
            int victimArmor = (flags & AttackFlags.IgnoreArmor) != 0 ? 0 : victim.Armor;
            int afterMitigation = isMagical
                ? ApplyResistReduction(afterVariance, resistValue)
                : ApplyArmorReduction(afterVariance, victimArmor, attacker.Level);
            int absorbed = Mathf.Max(0, afterVariance - afterMitigation);

            // 4) Hit-Mods.
            int finalDamage = hit switch
            {
                HitResult.Crit => Mathf.RoundToInt(afterMitigation * PowerRules.CriticalFactor(attacker)),
                HitResult.GlancingBlow => Mathf.RoundToInt(afterMitigation * tuning.GlancingMultiplier),
                HitResult.Block => Mathf.RoundToInt(afterMitigation * tuning.BlockMultiplier),
                HitResult.Resist => Mathf.RoundToInt(afterMitigation * tuning.PartialResistMultiplier),
                _ => afterMitigation,
            };

            // 4b) Aura-Modifier (ModifyDamageDealtPct / ModifyDamageReceivedPct).
            finalDamage = ApplyDamageAuraModifiers(finalDamage, attacker, victim, damageSchoolIndex);

            // 5) Floor.
            finalDamage = Mathf.Max(tuning.MinDamage, finalDamage);

            return new DamageInfo
            {
                HitResult = hit,
                BaseDamage = baseDamage,
                FinalDamage = finalDamage,
                Absorbed = absorbed,
            };
        }

        /// <summary>
        /// Grundschaden eines Spells mit flachem Wert vor Streuung und Minderung:
        /// <paramref name="effectValue"/> plus <c>SpellPower/20</c> (magisch) bzw. <c>AttackPower/10</c> +
        /// Waffenwert (physisch). Der Tooltip rechnet damit dieselbe Zahl wie der Server.
        /// <paramref name="powerShare"/> begrenzt den Power-Anteil (<see cref="PowerShare"/>).
        /// </summary>
        public static int GetSpellDamageBase(
            IUnitStats attacker, int effectValue, bool isMagical, PowerShare powerShare = PowerShare.Full)
        {
            int powerBonus = isMagical
                ? PowerRules.MagicDamageBonus(attacker, powerShare)
                : PowerRules.PhysicalDamageBonus(attacker, powerShare) + attacker.WeaponDamage;
            return Mathf.Max(0, effectValue + powerBonus);
        }

        /// <summary>Grundwert eines Heals vor Streuung und Crit: <paramref name="effectValue"/> plus <c>HealingPower/30</c>, begrenzt durch <paramref name="powerShare"/>.</summary>
        public static int GetSpellHealBase(IUnitStats caster, int effectValue, PowerShare powerShare = PowerShare.Full)
        {
            return Mathf.Max(0, effectValue + PowerRules.HealingBonus(caster, powerShare));
        }

        /// <summary>
        /// Schaden eines Ticks einer periodischen Aura: der bei der Anwendung festgelegte Wert, gemindert
        /// durch Ruestung (physisch) bzw. Resistenz (magisch) und veraendert durch die Schadens-Auren
        /// beider Seiten. Ein Tick wuerfelt nicht: kein Verfehlen, kein Crit, kein teilweiser Resist.
        /// </summary>
        /// <param name="attacker">Verursacher der Aura; <c>null</c>, wenn er nicht mehr existiert.</param>
        /// <param name="victim">Traeger der Aura.</param>
        /// <param name="tickValue">Wert des Ticks aus der Aura.</param>
        /// <param name="isMagical">True fuer eine magische Schule.</param>
        /// <param name="resistValue">Resistenz des Traegers gegen die Schule.</param>
        /// <param name="damageSchoolIndex">Schule fuer die Schadens-Auren.</param>
        public static int CalculatePeriodicDamage(
            IUnitStats attacker, IUnitStats victim, int tickValue, bool isMagical, int resistValue, int damageSchoolIndex)
        {
            if (tickValue <= 0)
            {
                return 0;
            }
            if (victim == null)
            {
                return tickValue;
            }
            int attackerLevel = attacker != null ? attacker.Level : victim.Level;
            int mitigated = isMagical
                ? ApplyResistReduction(tickValue, resistValue)
                : ApplyArmorReduction(tickValue, victim.Armor, attackerLevel);
            int modified = ApplyDamageAuraModifiers(mitigated, attacker, victim, damageSchoolIndex);
            return Mathf.Max(Tuning.MinDamage, modified);
        }

        /// <summary>Kleinster und groesster Wert, den ein Wurf mit <paramref name="variance"/> um <paramref name="baseValue"/> ergibt.</summary>
        public static void VarianceBounds(int baseValue, float variance, out int min, out int max)
        {
            min = Mathf.RoundToInt(baseValue * (1f - variance));
            max = Mathf.RoundToInt(baseValue * (1f + variance));
        }

        /// <summary>
        /// Berechnet Heal-Betrag. <paramref name="effectValue"/> ist der bereits
        /// per <c>ScaleFormula</c> evaluierte Effekt-Wert. Skaliert mit Willpower
        /// (haupt) und Intelligence (sekundaer), rollt Crit
        /// (<c>SpellCritChance</c> inkl. <c>INT/30</c> + <c>WIL/40</c> aus diesem
        /// Heal-Pfad — Heal-only, damit WIL nicht auf Spell-Damage-Crit leakt),
        /// addiert <paramref name="variance"/> (ohne Angabe
        /// <see cref="CombatTuning.HealVarianceFraction"/>). <paramref name="victim"/> wird nur fuer
        /// <c>ModifyHealingRecvPct</c>-Auren benoetigt — darf <c>null</c> sein
        /// (Self-Heal, Tests). Overheal-Cap erfolgt im Caller (<c>Heal</c>-Pfad).
        /// </summary>
        public static int CalculateSpellHeal(
            IUnitStats caster, IUnitStats victim, int effectValue, float? variance = null,
            PowerShare powerShare = PowerShare.Full)
        {
            if (effectValue <= 0) { return 0; }

            int baseHeal = GetSpellHealBase(caster, effectValue, powerShare);

            float spread = variance ?? Tuning.HealVarianceFraction;
            float varianceMul = 1f + Random.Range(-spread, spread);
            int afterVariance = Mathf.RoundToInt(baseHeal * varianceMul);

            if (Roll100() < GetHealCritChance(caster))
            {
                afterVariance = Mathf.RoundToInt(afterVariance * PowerRules.CriticalFactor(caster));
            }

            // Aura-Modifier (ModifyHealingDealtPct / ModifyHealingRecvPct).
            afterVariance = ApplyHealingAuraModifiers(afterVariance, caster, victim);

            return Mathf.Max(0, afterVariance);
        }

        /// <summary>
        /// Wendet <c>ModifyDamageDealtPct</c> (Caster) und
        /// <c>ModifyDamageReceivedPct</c> (Opfer) multiplikativ an. Beide
        /// Modifier sind ganzzahlige Prozentwerte (z.B. <c>+25</c> = +25 %) und nach
        /// <paramref name="damageSchoolIndex"/> gefiltert (0 oder 1 = Physical), damit z. B.
        /// Fortification (Maske 1) nur physischen Schaden mindert und Warmth nur Feuerschaden erhoeht.
        /// </summary>
        public static int ApplyDamageAuraModifiers(int damage, IUnitStats attacker, IUnitStats victim, int damageSchoolIndex)
        {
            if (damage <= 0) { return damage; }
            float mul = 1f;
            if (attacker != null) { mul *= 1f + (attacker.GetDamageDealtPctMod(damageSchoolIndex) / 100f); }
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
