namespace Riftstorm.Gameplay.Combat
{
    /// <summary>
    /// Lese-Schnittstelle für Einheit-Stats. Wird vom <see cref="CombatFormulas"/>
    /// genutzt, damit die Formel-Schicht (Gameplay-Assembly) nichts über die
    /// konkrete NetworkBehaviour-Implementierung (Game-Assembly) wissen muss.
    /// </summary>
    public interface IUnitStats
    {
        /// <summary>Aktuelle Hit-Points (server-autoritativ).</summary>
        int CurrentHp { get; }

        /// <summary>Maximale Hit-Points.</summary>
        int MaxHp { get; }

        /// <summary>Stärke-Attribut (skaliert Melee-Grundschaden).</summary>
        int Strength { get; }

        /// <summary>Agility-Attribut — skaliert Ranged-Grundschaden (AGI/14),
        /// Ranged-Crit (+1 % pro 53 AGI) und Dodge (+1 % pro 20 AGI,
        /// Original-Formel aus <c>CombatFormulas.cpp</c> L149-150).</summary>
        int Agility => 0;

        /// <summary>Rüstungswert (siehe <c>CombatFormulas.ApplyArmorReduction</c>).</summary>
        int Armor { get; }

        /// <summary>Charakter-Level (skaliert Hit-Chance, Crit, Resist).</summary>
        int Level { get; }

        /// <summary>
        /// Radius der Trefferhuelle in Worldunits. Die NPC-AI rechnet ihn in ihre
        /// Reichweiten-Pruefung ein; der owner-seitige Selection-Ring zeichnet ihn.
        /// </summary>
        float HitRadius { get; }

        // ---------------------------------------------------------------------
        // Magic-/Spell-Stats (Phase-3-Erweiterung).
        // Default-Implementierungen liefern 0, damit bestehende Test-/Mock-
        // Implementationen nicht angefasst werden muessen. Konkrete Einheiten
        // (z.B. UnitStats) ueberschreiben das.
        // ---------------------------------------------------------------------

        /// <summary>Intelligenz — skaliert magische Grundschaeden und Heals.</summary>
        int Intelligence => 0;

        /// <summary>Willenskraft — skaliert Heals und Mana-Regeneration.</summary>
        int Willpower => 0;

        /// <summary>Waffenschaden — Grundschaden fuer WeaponDamage-Effekte
        /// wenn kein konkretes <c>WeaponDefinition</c>-Asset vorliegt.</summary>
        int WeaponDamage => 0;

        /// <summary>Ranged-Waffenschaden — analog zu <see cref="WeaponDamage"/>,
        /// aber fuer Fernkampf-Effekte (Bow/Crossbow/Gun). Im Spell-Pfad
        /// konsumiert von <see cref="CombatFormulas.CalculateSpellDamage"/>
        /// wenn <c>useRangedWeapon=true</c>.</summary>
        int RangedWeaponDamage => 0;

        /// <summary>Basis-Schaden der aktuell ausgeruesteten Melee-Waffe
        /// (<c>weapon.BaseDamage</c>). 0, wenn keine Melee-Waffe equipped
        /// oder keine <c>WeaponDefinition</c> aufgeloest werden konnte.
        /// Wird im <see cref="CombatFormulas.CalculateSpellDamage"/>-Pfad
        /// fuer <c>WeaponDamage</c>-Spells (z.B. Sinister Strike) zur
        /// echten Waffenskalierung konsumiert.</summary>
        int BaseWeaponDamage => 0;

        /// <summary>Basis-Schaden der aktuell ausgeruesteten Ranged-Waffe
        /// (Bow/Crossbow/Gun). 0, wenn keine Ranged-Waffe equipped ist.
        /// Pendant zu <see cref="BaseWeaponDamage"/> fuer Ranged-Spells
        /// (z.B. Aimed Shot).</summary>
        int BaseRangedWeaponDamage => 0;

        /// <summary>
        /// Intervall zwischen zwei Nahkampf-Auto-Attacks in Millisekunden, inklusive Waffe,
        /// Stats und Auren (<see cref="SwingTimerRules"/>).
        /// </summary>
        int MeleeAttackIntervalMs => SwingTimerRules.FallbackIntervalMs;

        /// <summary>Intervall zwischen zwei Fernkampf-Auto-Attacks in Millisekunden, analog zu <see cref="MeleeAttackIntervalMs"/>.</summary>
        int RangedAttackIntervalMs => SwingTimerRules.FallbackIntervalMs;

        /// <summary>Melee-Crit-Chance in Prozent (additiv auf <see cref="CombatTuning.CritBaseChancePercent"/>),
        /// konsumiert von <see cref="CombatFormulas.RollPhysicalHit"/> fuer Nahkampf.</summary>
        int MeleeCritChance => 0;

        /// <summary>Ranged-Crit-Chance in Prozent (additiv auf <see cref="CombatTuning.CritBaseChancePercent"/>),
        /// konsumiert von <see cref="CombatFormulas.RollPhysicalHit"/> fuer Fernkampf.</summary>
        int RangedCritChance => 0;

        /// <summary>Spell-Crit-Chance in Prozent (additiv auf <see cref="CombatTuning.CritBaseChancePercent"/>),
        /// konsumiert von <see cref="CombatFormulas.RollSpellHit"/> und
        /// <see cref="CombatFormulas.CalculateSpellHeal"/>.</summary>
        int SpellCritChance => 0;

        /// <summary>Trefferchance-Bonus fuer Nahkampf in Prozent (Riftstorm-Erweiterung:
        /// Waffen-Skill / <see cref="CombatTuning.HitWeaponSkillPerPercent"/>).</summary>
        int MeleeHitBonus => 0;

        /// <summary>Trefferchance-Bonus fuer Fernkampf in Prozent, analog zu
        /// <see cref="MeleeHitBonus"/>.</summary>
        int RangedHitBonus => 0;

        /// <summary>Dodge-Rating in Prozent (Source <c>Stat::DodgeRating=18</c>),
        /// additiv auf <c>BaseDodgeChance</c>.</summary>
        int DodgeChance => 0;

        /// <summary>Direkter Dodge-Chance-Bonus aus Gear/Auras
        /// (Source <c>Stat::DodgeChanceBonus=39</c>), additiv auf <see cref="DodgeChance"/>.</summary>
        int DodgeChanceBonus => 0;

        /// <summary>Parry-Chance in Prozent (additiv auf Basis 0).</summary>
        int ParryChance => 0;

        /// <summary>Block-Chance in Prozent (additiv auf Basis 0).</summary>
        int BlockChance => 0;

        // ---------------------------------------------------------------------
        // Parry/Block-Rating + Bonus-Stats (Source-Parity Phase 16D).
        // Werden von <see cref="CombatFormulas.GetParryChance"/> /
        // <see cref="CombatFormulas.GetBlockChance"/> konsumiert und im
        // <see cref="CombatFormulas.RollPhysicalHit"/>-Pfad gewürfelt.
        // Default 0 → bestehende Mocks/Tests bleiben unberührt.
        // ---------------------------------------------------------------------

        /// <summary>Parry-Rating aus Gear/Talenten (Source <c>Stat::ParryRating=40</c>).
        /// Wird zur <c>BASE_PARRY_CHANCE</c> addiert.</summary>
        int ParryRating => 0;

        /// <summary>Direkter Parry-Chance-Bonus aus Gear/Auras
        /// (Source <c>Stat::ParryChanceBonus=37</c>). Wird zusätzlich zur
        /// <see cref="ParryRating"/> addiert.</summary>
        int ParryChanceBonus => 0;

        /// <summary>Block-Rating aus Gear/Talenten (Source <c>Stat::BlockRating=19</c>).
        /// Bildet die Basis der Block-Chance — Source addiert <em>kein</em>
        /// <c>BASE_BLOCK_CHANCE</c>, Schild ist Pflicht.</summary>
        int BlockRating => 0;

        /// <summary>Direkter Block-Chance-Bonus aus Gear/Auras
        /// (Source <c>Stat::BlockChanceBonus=38</c>).</summary>
        int BlockChanceBonus => 0;

        /// <summary>Schild-Skill (Source <c>Stat::ShieldSkill=34</c>). Trägt
        /// <c>ShieldSkill/5 %</c> zur Block-Chance bei. Für NPCs gleichzeitig
        /// das Proxy-Signal "hat Schild" (siehe <see cref="HasShield"/>).</summary>
        int ShieldSkill => 0;

        /// <summary>Fortitude (FRT): Leben und Regeneration eines Spielers
        /// (<see cref="DerivedStatRules"/>) und <c>FRT/30 %</c> Block-Chance.</summary>
        int Fortitude => 0;

        /// <summary>Courage (CRG): <c>CRG/30 %</c> Parry-Chance, Widerstand gegen
        /// Kontroll-Mechaniken und Resistenz gegen alle Schulen (<see cref="DerivedStatRules"/>).</summary>
        int Courage => 0;

        /// <summary>True, wenn die Einheit überhaupt parieren <em>könnte</em>
        /// (Waffe equipped). NPCs default <c>true</c> (Source erlaubt NPC-
        /// Parry ohne Equipment-Check), Spieler-Pfad prüft <c>CurrentWeapon</c>.</summary>
        bool HasWeapon => true;

        /// <summary>True, wenn die Einheit blocken <em>könnte</em> (Schild).
        /// Default <c>false</c>: Source verlangt explizit Schild-Equip; NPCs
        /// nutzen <see cref="ShieldSkill"/> als Proxy, Spieler ihren Offhand-Slot.</summary>
        bool HasShield => false;

        /// <summary>Resistenz gegen Fire-Schule.</summary>
        int ResistFire => 0;

        /// <summary>Resistenz gegen Frost-Schule.</summary>
        int ResistFrost => 0;

        /// <summary>Resistenz gegen Arcane-Schule.</summary>
        int ResistArcane => 0;

        /// <summary>Resistenz gegen Nature-Schule.</summary>
        int ResistNature => 0;

        /// <summary>Resistenz gegen Shadow-Schule.</summary>
        int ResistShadow => 0;

        /// <summary>Resistenz gegen Holy-Schule.</summary>
        int ResistHoly => 0;

        // ---------------------------------------------------------------------
        // Aura-Modifier-Hooks (Phase-4-Erweiterung).
        // Werden vom <see cref="CombatFormulas"/> multiplikativ auf den
        // Endschaden / End-Heal angewendet. Default 0 → kein Modifier.
        // Konkrete Implementationen (z.B. UnitStats) aggregieren ihre
        // AuraManager-Werte fuer <c>AuraType.ModifyDamageDealtPct</c> etc.
        // ---------------------------------------------------------------------

        /// <summary>Summe aller <c>ModifyDamageDealtPct</c>-Auren auf dem Caster.</summary>
        int DamageDealtPctMod => 0;

        /// <summary>
        /// Wie <see cref="DamageDealtPctMod"/>, aber nur Auren, deren Schul-Maske die Schule
        /// <paramref name="schoolIndex"/> abdeckt (Index wie bei <see cref="GetDamageReceivedPctMod"/>).
        /// </summary>
        int GetDamageDealtPctMod(int schoolIndex) => DamageDealtPctMod;

        /// <summary>Summe aller <c>ModifyDamageReceivedPct</c>-Auren auf dem Opfer.</summary>
        int DamageReceivedPctMod => 0;

        /// <summary>
        /// Wie <see cref="DamageReceivedPctMod"/>, aber gefiltert auf die
        /// Schadens-Schule (<paramref name="schoolIndex"/>: 0 oder 1 = Physical, 2 = Frost,
        /// 3 = Fire, 4 = Shadow, 5 = Holy). Auren mit Schul-Maske 0 gelten fuer alle Schulen, sonst
        /// nur bei passendem Masken-Bit (z. B. Fortification Maske 1 = nur
        /// Physical). Default reicht die schul-agnostische Summe durch.
        /// </summary>
        int GetDamageReceivedPctMod(int schoolIndex) => DamageReceivedPctMod;

        /// <summary>Summe aller <c>ModifyHealingDealtPct</c>-Auren auf dem Heiler.</summary>
        int HealingDealtPctMod => 0;

        /// <summary>Summe aller <c>ModifyHealingRecvPct</c>-Auren auf dem Heilziel.</summary>
        int HealingReceivedPctMod => 0;

        // ---------------------------------------------------------------------
        // Power- und Zusatz-Stats. Die Vorgaben leiten die Power-Werte aus den
        // Attributen ab; alles andere ist ohne Quelle 0.
        // ---------------------------------------------------------------------

        /// <summary>Attack power: physischer Schadensbonus (<see cref="PowerRules.PhysicalDamageBonus"/>).</summary>
        int AttackPower => DerivedStatRules.AttackPower(Strength);

        /// <summary>Ranged power: Schadensbonus mit der Fernkampfwaffe (<see cref="PowerRules.RangedDamageBonus"/>).</summary>
        int RangedPower => DerivedStatRules.RangedPower(Agility);

        /// <summary>Spell power: magischer Schadensbonus (<see cref="PowerRules.MagicDamageBonus"/>).</summary>
        int SpellPower => DerivedStatRules.SpellPower(Intelligence);

        /// <summary>Healing power: Heilbonus (<see cref="PowerRules.HealingBonus"/>).</summary>
        int HealingPower => DerivedStatRules.HealingPower(Intelligence, Willpower);

        /// <summary>Prozentpunkte auf den Crit-Faktor fuer Schaden und Heilung (<see cref="PowerRules.CriticalFactor"/>).</summary>
        int CriticalDamage => 0;

        /// <summary>Prozentpunkte Trefferchance, physisch wie magisch, innerhalb der Grenzen der Trefferchance.</summary>
        int HitRating => 0;

        /// <summary>Prozent kuerzere Zauberzeiten (<see cref="SpeedRules.CastTimeMs"/>).</summary>
        int CastSpeed => 0;

        /// <summary>Prozent kuerzere Spell-Cooldowns (<see cref="SpeedRules.CooldownMs"/>).</summary>
        int CooldownReduction => 0;

        /// <summary>Prozent des direkten physischen Schadens, die der Angreifer als Leben zurueckbekommt.</summary>
        int LifeSteal => 0;

        /// <summary>Prozent des direkten physischen Schadens, die der Angreifer als Mana zurueckbekommt.</summary>
        int ManaSteal => 0;

        /// <summary>Flacher physischer Schaden an einen Nahkampf-Angreifer je erlittenem Waffentreffer.</summary>
        int Thorns => 0;

        /// <summary>Resistenz gegen jede magische Schule, zusaetzlich zur Resistenz der Schule.</summary>
        int ResistAll => 0;

        /// <summary>Prozent, um die Gegenstaende hoeherer Qualitaet wahrscheinlicher fallen.</summary>
        int MagicFind => 0;

        /// <summary>Prozent mehr Gold aus Drops, die fuer diese Einheit reserviert sind.</summary>
        int GoldFind => 0;

        /// <summary>Prozent mehr Erfahrung aus Kills.</summary>
        int ExperienceBonus => 0;
    }
}
