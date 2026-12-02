# Kampfregeln, Formeln Und Stat-Auswertung

Owner der Formeln ist
[CombatFormulas](../Assets/Scripts/Runtime/Gameplay/Combat/CombatFormulas.cs);
die Werte liefern [UnitStats](../Assets/Scripts/Runtime/Game/Combat/UnitStats.Stats.cs)
und [PlayerStats](../Assets/Scripts/Runtime/Game/Combat/PlayerStats.cs); Name, Gruppe
und Beschreibung jedes Stats stehen nur im
[StatCatalog](../Assets/Scripts/Runtime/Game/Combat/StatCatalog.cs). Casts prüft
[SpellCaster](../Assets/Scripts/Runtime/Game/Spells/Runtime/SpellCaster.cs), Effekte
führt [SpellExecutor](../Assets/Scripts/Runtime/Game/Spells/Runtime/SpellExecutor.cs)
aus, Auren hält [AuraManager](../Assets/Scripts/Runtime/Game/Spells/Runtime/AuraManager.cs).
Vorbild ist der Dreadmyst-Server
(`backup_stuff/dreadmyst_stuff/source_server/Server/src/Combat/CombatFormulas.cpp`).
Der Server würfelt und rechnet; Clients zeigen nur das Ergebnis.

Stand 2026-12-02: Alles hier Beschriebene ist implementiert und durch Kompilierung
und EditMode-Tests geprüft. Am Abend desselben Tages kamen das Stat-Modell
(abgeleitete Werte, Stats 42..62), die neue Rüstungsregel und die korrigierten
Stat-Ids hinzu; sie sind in keinem laufenden Kampf gemessen. Was im Spiel
gesehen wurde, steht im Nachweis.

## Wo Die Zahlen Liegen

Die Koeffizienten stehen nicht mehr im Code. Beide Dateien haben die Form
`{ "gruppe": { "schlüssel": zahl } }`; Schlüssel mit `_` sind Kommentare und
beschreiben jeden Wert. Fehlende, unbekannte oder ungültige Werte werden beim
Start einmal gemeldet und behalten die Vorgabe. Geladen wird vor der ersten Szene
([CombatTuningLoader](../Assets/Scripts/Runtime/Gameplay/Combat/CombatTuningLoader.cs),
[NpcTuningLoader](../Assets/Scripts/Runtime/Game/Npc/NpcTuningLoader.cs)); Zugriff
nur über `CombatTuning.Current` und `NpcTuning.Current`. Server und Clients lesen
jeweils ihre eigene Kopie; abweichende Dateien ergeben abweichende Anzeigen.

[combat/formulas.json](../Assets/StreamingAssets/combat/formulas.json), 62 Werte
in 16 Gruppen:

| Gruppe | Inhalt (Vorgabe) |
|---|---|
| level_difference | höchster gezählter Level-Rückstand 10 |
| hit | Basis 95 %, −5 je Level Rückstand, 25 Skill je +1 %, Grenzen 1..100 |
| critical | Basis 5 %, −2 je Level Rückstand, STR 20 / AGI 53 / INT 30 je +1 % |
| dodge, parry, block | Basis 5 / 5 / 0 %, AGI 20, CRG 30, ShieldSkill 5 und FRT 30 je +1 %, Kappung je 75 % |
| glancing | bis 2 Level Rückstand keine, danach 10 % je Level |
| resist | 3 % je Level Rückstand, 10 Resistenz je +1 %, Kappung 75 % |
| mitigation | Rüstungskonstante 40 + 15 je Level des Angreifers, Resist-Konstante 100, Kappung je 75 % |
| damage | Streuung 0,1, Mindestschaden 1, Attack Power 10 / Ranged Power 14 / Spell Power 20 je Schadenspunkt |
| healing | Streuung 0,05, Healing Power 30 je Heilpunkt, WIL 40 je +1 % Heal-Crit |
| multipliers | Crit 2,0, Glancing 0,7, Block 0,7, teilweiser Resist 0,5 |
| combat_state | Kampfzustand 6 s |
| swing_timer | Intervall ohne Waffe 2000 ms, Minimum 500 ms, kleinster Tempofaktor 0,1 |
| attributes | was ein Punkt eines Hauptwerts außer den Chancen oben gibt (12 Werte, siehe Hauptwerte) |
| stats | Grenzen: kürzeste beschleunigte Zauberzeit 250 ms, Cooldown-Reduktion höchstens 40 %, Lauftempo-Bonus höchstens 50 %, Magic-Find-Teiler 4 |

Die Schlüssel der Gruppe `damage` für STR, AGI und INT und die der Gruppe
`healing` für WIL und INT gibt es nicht mehr; eine ältere Datei meldet sie einmal
als unbekannt und läuft mit den Vorgaben.

[npc/_scaling.json](../Assets/StreamingAssets/npc/_scaling.json), 29 Werte:

| Gruppe | Inhalt (Vorgabe) |
|---|---|
| level_scaling | Leben `(50 + 10 * Level)` mal 3 (Elite) bzw. 10 (Boss), Mana `50 + 5 * Level`, Waffenwert 10; gilt nur, wenn das Template den Wert offen lässt |
| ranges | Aggro 5, Nahkampf 3, Leash 50, Slot-Spell ohne Reichweite 20, Hilferuf 6, Verfolgungsrand 0,25 Zellen; Halteanteil des Fernkämpfers 0,85 |
| movement | Gehen 1,5, Rennen 3,0 Einheiten pro Sekunde, Evade-Faktor 2 |
| attack | Nahkampf-Intervall 2000 ms (Minimum 0,1 s), Waffenschuss 2 s, NPC-GCD 1,5 s, Angriffssperre nach Cast-Beginn 0,5 s |
| spells | kleinstes Slot-Intervall 0,1 s |
| threat | Heilung je Bedrohungspunkt 2 |
| wander | Pause 3..8 s, Abbruch nach 1,5-facher Laufzeit + 1 s |
| corpse | Leiche 30 s sichtbar |

Im Code geblieben: der Spieler-GCD von 1,5 s (`CooldownManager.GcdDurationMs`),
die Spell-Ids 81/82 und technische Toleranzen des NpcController.

## Woher Ein Stat Kommt

Jeder Kampfwert ist `(Basis + Beitrag der Hauptwerte + Ausrüstung + flache Auren)
* (1 + Prozent-Auren/100)`:

- Basis der Spieler: Level und ausgegebene Stat-Punkte; Klassen gibt es nicht.
  `UnitStats.ApplyPlayerBaseValues` schreibt Leben und Mana
  (`Wert pro Level * Level * vitals_factor`) und die sechs Hauptwerte
  (Startwert + Punkte); Startwerte und Regeln:
  [Progression und Items](PROGRESSION_AND_ITEMS.md).
- Beitrag der Hauptwerte:
  [DerivedStatRules](../Assets/Scripts/Runtime/Gameplay/Combat/DerivedStatRules.cs),
  eingehängt in `UnitStats.GetDerivedStatBonus`
  ([UnitStats.DerivedStats](../Assets/Scripts/Runtime/Game/Combat/UnitStats.DerivedStats.cs)).
  Gerechnet wird mit dem wirksamen Hauptwert einschließlich Ausrüstung und Auren.
  Leben und Mana je Punkt gelten nur für Spieler. Weil andere Clients die
  ausgegebenen Punkte nicht kennen, veröffentlicht der Server das maximale Leben
  und Mana eines Spielers.
- Basis der NPCs: serialisierte Felder in UnitStats. `UnitStats.GetRawStat` ist die einzige
  Zuordnung von `StatId` auf diese Felder. NPCs bekommen ihre Werte vor dem Spawn
  aus dem NPC-Template (FlareNpcSpawner): Stärke, Agility, Rüstung, Leben, Mana,
  Level, Waffenschaden, Intellect, Willpower, Courage, Melee-/Ranged-Skill,
  die vier Resistenzen (`resistance_frost/fire/shadow/holy`), Schild-Skill
  (`shield_skill`; ein Wert über 0 gilt zugleich als „trägt Schild“) und die
  Mechanik-Immunitäten. Das Level zwischen `min_level` und `max_level` folgt aus
  der Spawn-Position, damit Server und Clients ohne Replikation übereinstimmen.
  Ohne Quelle in den NPC-Daten und damit 0: Fortitude, die Crit-, Dodge-, Parry-
  und Block-Ratings und alle Stats 42..62 außer dem, was aus den Hauptwerten
  folgt (Courage 10..15 der Templates gibt 2..3 All Resistances und 1 %
  Kontroll-Resistenz). Lässt das Template Leben, Mana oder Waffenwert offen, gilt
  `level_scaling` aus `npc/_scaling.json`.
- Ausrüstung (nur Spieler): `PlayerStats` summiert Item- und Affix-Boni je `StatId`
  (`ItemAffixStats.Accumulate`). Dazu kommen die Rüstung der Rüstungsteile und des
  Schilds als ArmorValue und der Block-Wert des Schilds (siehe Schild). Rüstung
  und Waffenschaden eines Items wachsen mit Item-Level und Qualität
  ([Progression und Items](PROGRESSION_AND_ITEMS.md)).
- Auren: `ModifyStat` (flach) und `ModifyStatPct`, über die Stat-Maske des Spells
  (Bit `1 << (Id - 1)`). Der Server
  schickt den berechneten Wert jedes Aura-Slots mit dem Snapshot; Clients rechnen
  ihn nicht mehr aus dem Template nach.

### Hauptwerte

Zahlen aus der Gruppe `attributes`, die Chancen-Teiler aus `critical`, `dodge`,
`parry`, `block` und `healing`:

| Hauptwert (Id) | Ein Punkt gibt |
|---|---|
| Strength (4) | 1 Attack Power; +STR/20 % Melee-Crit |
| Agility (5) | 1 Ranged Power; +AGI/20 % Dodge; +AGI/53 % Ranged-Crit |
| Willpower (6) | 2 Healing Power; 4 Mana (nur Spieler); +WIL/2 Meditate; +WIL/40 % Heal-Crit |
| Intelligence (7) | 1 Spell Power und 1 Healing Power; +INT/30 % Spell-Crit |
| Courage (8) | +CRG/30 % Parry; +CRG/5 All Resistances; CRG/10 % Kontroll-Resistenz, höchstens 50 % |
| Fortitude (41) | 6 Leben (nur Spieler); +FRT/2 Regeneration; +FRT/30 % Block |

Kontroll-Resistenz: eine feindliche Aura vom Typ InflictMechanic wird beim Cast
mit dieser Chance ganz widerstanden („Resist“ über dem Ziel). Nicht gewürfelt
wird bei positiven Effekten, bei Caster = Ziel und bei Auren, die eine Mechanik
nur über einen anderen Aura-Typ mitbringen.

Stufe 1 ohne Ausrüstung (alle Hauptwerte 5): 85 Leben, 70 Mana, Regeneration 2,
Meditate 2, Attack, Ranged und Spell Power 5, Healing Power 15, All
Resistances 1.

### Übrige Stats

| Id | Stat | Wirkung |
|---|---|---|
| 1, 2 | Mana, Health | Obergrenze von Mana und Leben |
| 61, 62 | HealthPercent, ManaPercent | Prozent auf die Summe aller flachen Quellen der Obergrenze |
| 3 | ArmorValue | Minderung physischen Schadens |
| 9, 10 | Regeneration, Meditate | Leben bzw. Mana pro Regenerations-Tick (siehe Regeneration) |
| 11, 13 | WeaponValue, RangedWeaponValue | Waffenschaden (Nah- bzw. Fernkampf) |
| 12, 14 | MeleeCooldown, RangedCooldown | Millisekunden auf das Auto-Attack-Intervall (negativ = schneller); kein Item trägt sie, einzige Quelle ist Arrow Flurry |
| 15, 16, 17 | MeleeCritical, RangedCritical, SpellCritical | Crit-Chance der jeweiligen Angriffsart |
| 18, 40 | DodgeRating, DodgeChanceBonus | Dodge-Chance |
| 20, 38 | ParryRating, ParryChanceBonus | Parry-Chance, nur mit Waffe |
| 19, 39, 35 | BlockRating, BlockChanceBonus, ShieldSkill | Block-Chance (ShieldSkill/5), nur mit Schild |
| 21..24 | ResistFrost, ResistFire, ResistShadow, ResistHoly | Resist-Chance und Minderung magischen Schadens der Schule |
| 60 | ResistAll | zählt zu jeder der vier Schul-Resistenzen (`SpellSchools.ResistOf`) |
| 28..34, 36, 37 | Waffen-Skills (Staff, Mace, Axes, Sword, Ranged, Dagger, Wand), NpcMeleeSkill, NpcRangedSkill | Skill/25 % Trefferchance; Spieler: der Skill der geführten Waffe |
| 47 | HitRating | Prozentpunkte Trefferchance, physisch und magisch |
| 42 | AttackPower | +AP/10 Schaden physischer Zauber, Waffenangriffe und Auto-Attacks |
| 43 | RangedPower | +RP/14 Schaden von Treffern mit der Fernkampfwaffe |
| 44 | SpellPower | +SP/20 magischer Schaden |
| 45 | HealingPower | +HP/30 Heilung |
| 46 | CriticalDamage | Crit-Faktor für Schaden und Heilung = 2,0 + CriticalDamage/100 |
| 50 | AttackSpeed | Prozent schnellere Auto-Attacks (siehe Swing-Timer) |
| 51 | CastSpeed | kürzere Zauberzeit (siehe Cast-Regeln) |
| 52 | CooldownReduction | kürzere Spell-Cooldowns der Spieler (siehe Cast-Regeln) |
| 53, 54 | LifeSteal, ManaSteal | Leben bzw. Mana je direktem physischem Treffer (siehe Treffer-Effekte) |
| 55 | Thorns | Schaden an einem Nahkampf-Angreifer je Treffer (siehe Treffer-Effekte) |
| 56 | MoveSpeed | Lauftempo der Spieler: Tempo mal Aura-Faktor mal `1 + min(MoveSpeed, 50)/100` |
| 57, 58 | MagicFind, GoldFind | bessere Qualität und mehr Gold aus eigenen Drops ([Progression und Items](PROGRESSION_AND_ITEMS.md)) |
| 59 | ExperienceBonus | Kill-Erfahrung mal `1 + Bonus/100`, gerundet |

Ohne Wirkung:

- Bartering (25), Lockpicking (26), Perception (27): der Katalog nennt sie „Has
  no effect yet.“; das Charakterfenster zeigt sie nur, wenn sie nicht 0 sind.
- Die Resistenzen Arcane und Nature: die Daten kennen nur fünf Schulen; die
  Felder sind tote Member auf den Prefabs und haben keine `StatId`.
- Die Ids 48 und 49 sind nicht vergeben (siehe unten).

Wirksam, aber ohne Quelle in den Daten: MeleeCooldown und RangedCooldown auf
Items, ShieldSkill bei Spielern. Die Stats 41..62 kommen aus den Hauptwerten und
aus den Riftstorm-Affixen
([Progression und Items](PROGRESSION_AND_ITEMS.md)).

### Stat-Ids

Die Id ist der Wert in Item-, Affix- und Gem-Daten; das Masken-Bit einer Aura ist
`1 << (Id - 1)`. Die Ids 1..35 und 38 folgen den Originaldaten (Affix-Namen,
Gems, Spell-Texte). Bis 2026-12-02 folgte das Enum dem Header des Emulators, in
dem ParryRating von 20 auf 40 verschoben war; dadurch lagen die Ids 20..39 um
eins daneben: Frost-Affixe gaben Feuer-Resistenz, Holy-Affixe nichts, jeder
Waffen-Skill den der nächsten Waffe, Blessing of Defense (3) kein Parry. Ohne
bekannte Original-Id und auf freie Ids gelegt: NpcMeleeSkill 36, NpcRangedSkill
37, BlockChanceBonus 39, DodgeChanceBonus 40, Fortitude 41; die Reihenfolge von
25..27 ist unbelegt. 42..62 sind Riftstorm-Stats. 48 und 49 bleiben frei, weil
die Maske von Eye Gouge (59) diese Bits trägt; Eye Gouge senkt damit Staff-,
Mace-, Axes-, Sword-, Dagger-, Wand- und Shield-Skill.
`StatIdDataTests` hält die Zuordnung gegen die Daten fest.

## Trefferwurf

Die Schule des Angriffs entscheidet, nicht ob er ein Auto-Attack oder eine
Fähigkeit ist. Ein Level-Rückstand des Angreifers zählt bis höchstens 10 Level;
ein Level-Vorsprung bringt nichts.

Physisch (`RollPhysicalHit`): Miss → Dodge → Parry → Block → Glancing → Crit → Hit.
Magisch (`RollSpellHit`): Miss → Resist → Crit → Hit.

| Chance | Formel | Grenzen |
|---|---|---|
| Treffer | 95 − 5 je Level Rückstand + Skill/25 + HitRating | 1..100 |
| Dodge | 5 + AGI/20 + DodgeRating + DodgeChanceBonus | 0..75 |
| Parry | 5 + ParryRating + ParryChanceBonus + CRG/30 | 0..75, 0 ohne Waffe |
| Block | BlockRating + BlockChanceBonus + ShieldSkill/5 + FRT/30 | 0..75, 0 ohne Schild |
| Glancing | 10 je Level Rückstand über 2 hinaus | nur physisch |
| Resist | 3 je Level Rückstand + (Schul-Resistenz + ResistAll)/10 | 0..75, nur magisch |
| Crit | 5 + Crit-Wert der Angriffsart − 2 je Level Rückstand | 0..100 |
| Heal-Crit | 5 + Spell-Crit + WIL/40 | 0..100 |

Das Charakterfenster zeigt Crit und Dodge aus denselben Funktionen, gegen einen
Gegner gleichen Levels. Die Zahlen der Tabelle sind die Vorgaben aus
`combat/formulas.json`.

Spell-Attribute schränken den Wurf ein (`AttackFlags`, vom SpellExecutor aus
`SpellAttributes` übersetzt): `CantCrit`, `ImpossibleMiss`, `ImpossibleDodge`,
`ImpossibleParry`, `ImpossibleBlock`, `IgnoreArmor`, `IgnoreResistances`. Aimed
Shot und Smite sind damit weder ausweich- noch parier- oder blockbar.
`NoSpellBonus` und `NoHealBonus` werden nicht ausgewertet.

## Schulen Und Masken

[SpellSchools](../Assets/Scripts/Runtime/Game/Spells/SpellSchools.cs) ist die
einzige Stelle für Schulnummern, Masken und die Resistenz einer Schule. Die Werte
sind die der Daten:

| Schule | Wert | Maskenbit `1 << (Schule - 1)` | Minderung |
|---|---|---|---|
| Physical (auch 0, fehlend, unbekannt) | 1 | 1 | Rüstung |
| Frost | 2 | 2 | ResistFrost |
| Fire | 3 | 4 | ResistFire |
| Shadow | 4 | 8 | ResistShadow |
| Holy | 5 | 16 | ResistHoly |

Maske 30 = alle magischen Schulen, 31 (und 127) = alle, 15 = alle außer Holy.
Maske 0 heißt bei Schadens-Modifikatoren und Absorb „jede Schule“, bei einer
Immunität „keine“. Die Schule eines Treffers ist `data1` des Schadenseffekts,
sonst `magic_roll_school`. `cast_school` wird gelesen, aber von keiner Regel
benutzt. Bis 2026-12-02 rechnete der Code mit der Nummerierung des Emulators;
Fireball prüfte damit eine Arcane-Resistenz, die immer 0 ist.

## Effektwerte Und Ränge

[SpellEffectValueRules](../Assets/Scripts/Runtime/Game/Spells/Runtime/SpellEffectValueRules.cs)
legt für Server, Auren und Tooltip gemeinsam fest, welches Datenfeld der Wert ist.
Wert = `scale_formula` des Slots, falls vorhanden, mit dem Token `value` für das
Basisfeld; sonst das Basisfeld. Weitere Tokens: `clvl`, `splvl`, `STR`, `INT`,
`WIL`, `CUR`. Eine Level-Skalierung außerhalb der Formel gibt es nicht.

| Effekt | Basisfeld (`value`) | Streuung | Übrige Felder |
|---|---|---|---|
| SchoolDamage | data2 | data3 Prozent | data1 Schule |
| WeaponDamage | data2 = Prozent des Waffenschadens | Kampf-Streuung | data1 Schule, data3 Waffenart (12 Fernkampf, sonst Nahkampf) |
| MeleeAtk, RangedAtk | data2 (0 = 100 % Waffenschaden) | – | immer physisch |
| Heal | data1 | data2 Prozent | – |
| HealPct, RestoreManaPct | data1 = Prozent des Maximums des Ziels | – | – |
| RestoreMana, ManaBurn, Threat | data1 | – | ManaBurn: verbranntes Mana wird auch Schaden |
| ApplyAura, ApplyAreaAura | data2 bei periodischen Auren, Absorb, Lauf-/Angriffstempo und erhaltener Heilung; sonst data3 | – | data1 Aura-Typ; das andere Feld ist die Maske |
| TriggerSpell | – | – | data1 Spell, data2 Anzahl (0 = 1, höchstens 8), data3 ms Abstand (höchstens 2000) |
| Dispel | – | – | data1 Typ-Maske `1 << (DispelType - 1)`, data2 Anzahl |
| Resurrect | – | – | data1 Leben %, data2 Mana % |
| KnockBack, PullTo, Charge, SlideFrom, TeleportForward | – | – | data1 Zellen, data2 ms |

- Rang: `splvl` = `ICombatUnit.GetSpellRank`, begrenzt auf 1..10
  ([SpellRankRules](../Assets/Scripts/Runtime/Game/Spells/SpellRankRules.cs)).
  NPCs und frisch gelernte Spells haben Rang 1. Wie Spieler Ränge erhöhen:
  [Progression und Items](PROGRESSION_AND_ITEMS.md).
- Dauer: `duration_formula` mit `value` = `duration`; ein Ergebnis ≤ 0 fällt auf
  `duration` zurück, 0 = dauerhaft. Eine periodische Aura mit positivem Wert tickt
  mindestens 1 und tickt auch in ihrer letzten Millisekunde (3 s / 1 s = 3 Ticks).
- Mana: `mana_formula` plus `mana_pct` Prozent des maximalen Manas.
- Ausführbar sind die 22 Effekttypen aus
  [SpellEffectSupport](../Assets/Scripts/Runtime/Game/Spells/SpellEffectSupport.cs).
  Ein Spell ohne ausführbaren Slot wird vor Kosten und Cooldown abgelehnt
  („Not available yet.“) und steht nicht im Spellbook; einzelne nicht
  unterstützte Slots anderer Spells werden übersprungen.
- TriggerSpell läuft ohne Kosten, Cooldown und GCD auf dasselbe Ziel, aber mit
  Zustands-, Ausrüstungs-, Ziel- und Reichweitenprüfung; Verschachtelung bis
  Tiefe 4. Multi-Shot (49) feuert drei Pfeile (102) im Abstand von 150 ms, jeder
  mit eigenem Trefferwurf.
- Riftstorm-eigene Spells (Ids 1000..1999) liegen in Overlay-Dateien neben dem
  Export; siehe [Architektur](ARCHITECTURE.md).

## Schaden Und Heilung

1. Grundschaden: Effektwert nach obiger Regel, dazu magisch `SpellPower/20`,
   physisch flach `AttackPower/10 + WeaponValue`; Waffenschaden-Spells und
   Auto-Attacks `Effektwert % * (Waffe + WeaponValue) + AttackPower/10` bzw. mit
   Fernkampfwaffe `+ RangedPower/14`
   ([PowerRules](../Assets/Scripts/Runtime/Gameplay/Combat/PowerRules.cs)).
   „Waffe“ ist der Grundschaden des angelegten Items nach Item-Level und
   Qualität; `unarmed` und `/weapon` nutzen den Wert des Modells.
2. Streuung: bei SchoolDamage `data3` Prozent, ohne Angabe ±10 %.
3. Trefferwurf nach Schule. WeaponDamage würfelt immer wie ein Waffenangriff
   (Miss, Dodge, Parry, Block); trägt es eine magische Schule, mindert die
   Resistenz statt der Rüstung.
4. Minderung: physisch `Rüstung / (Rüstung + 40 + 15 * Level des Angreifers)`,
   magisch `Resistenz / (Resistenz + 100)` mit Resistenz = Schule + ResistAll,
   jeweils höchstens 75 %.
5. Trefferart: Crit ×(2,0 + CriticalDamage/100), Glancing ×0,7, Block ×0,7,
   Resist ×0,5. Miss, Dodge, Parry und Immune machen keinen Schaden.
6. Auren `ModifyDamageDealtPct` (Angreifer) und `ModifyDamageReceivedPct` (Opfer)
   zählen nur, wenn ihre Maske die Schule des Treffers enthält; beide
   multiplizieren. Danach mindestens 1.
7. Am Opfer: Immunität vor Absorb, Absorb vor Leben. Jeder AbsorbDamage-Effekt
   hat einen Vorrat (`Wert * Stacks`,
   [AuraAbsorbPool](../Assets/Scripts/Runtime/Game/Spells/Runtime/AuraAbsorbPool.cs));
   Schaden einer abgedeckten Schule leert die Vorräte in Aura-Reihenfolge, ein
   leerer Vorrat entfernt seine Aura, erneutes Anwenden füllt ihn.

Heilung: `Effektwert + HealingPower/30`, Streuung `data2` Prozent bzw. ±5 %,
Crit ×(2,0 + CriticalDamage/100), dann „Heilung gewirkt“ des Heilers mal
„Heilung erhalten“ des Ziels.
HealPct und PeriodicHealPct nutzen nur „erhalten“; ein PeriodicHeal-Tick liest
beide beim Tick. Schwebetext und Heil-Bedrohung nutzen das wirklich
wiederhergestellte Leben. Gegenüber der früheren Regel `WIL/15 + INT/30` (jede
Division abgerundet) ist das Ergebnis gleich oder um 1 höher.

Periodische Ticks bekommen den Power-Bonus geteilt durch die Zahl der Ticks,
festgelegt beim Anwenden der Aura: PeriodicDamage `SpellPower/20` (magische
Schule) oder `AttackPower/10`, PeriodicMeleeDamage `AttackPower/10`, PeriodicHeal
`HealingPower/30`; ganzzahlig geteilt, nichts bei Auren ohne Ende. Ticks werden
weiterhin weder durch Rüstung noch durch Resistenz gemindert.

Rüstung nach der neuen Regel, volles Set aus fünf Teilen ohne Schild gegen einen
Angreifer gleichen Levels (Rüstung = Minderung; `ArmorMitigationTests`):

| Set | Level 1 Normal | Level 10 Normal | Level 25 Normal | Level 25 Legendary |
|---|---|---|---|---|
| Stoff | 11 = 16,7 % | 21 = 10,0 % | 40 = 8,8 % | 57 = 12,1 % |
| Leder | 16 = 22,5 % | 34 = 15,2 % | 67 = 13,9 % | 96 = 18,8 % |
| Kette | 21 = 27,6 % | 41 = 17,7 % | 80 = 16,2 % | 115 = 21,7 % |
| Platte | 27 = 32,9 % | 56 = 22,8 % | 107 = 20,5 % | 154 = 27,1 % |

Platte mit Schild auf Level 25 Legendary: 188 = 31,2 %. NPC-Rüstung aus den
Templates gegen einen Spieler gleichen Levels: Level 1 6,8 bis 9,8 %, Level 10
13,6 bis 17,4 %, Level 25 15,3 bis 32,5 %. Die Konstante folgt dem Angreifer: ein
Level-10-Plattenset (56) mindert gegen einen Level-25-Angreifer 11,9 %.

## Treffer-Effekte

[OnHitRules](../Assets/Scripts/Runtime/Gameplay/Combat/OnHitRules.cs), ausgelöst
in [SpellOnHitEffects](../Assets/Scripts/Runtime/Game/Spells/Runtime/Effects/SpellOnHitEffects.cs)
nach einem gelandeten direkten Treffer (SchoolDamage, WeaponDamage, MeleeAtk,
RangedAtk), nicht bei Ticks:

- LifeSteal, ManaSteal: nur physische Schule.
  `abgerundet(wirklich entferntes Leben * min(100, Wert) / 100)`, nach Absorb,
  ohne Überschuss über den Tod hinaus; erzeugt keine Heil-Bedrohung.
- Thorns: bei MeleeAtk und bei WeaponDamage mit der Nahkampfwaffe, wenn der
  Treffer Schaden gemacht hat und das Opfer überlebt. Flacher Wert, gemindert
  durch die Rüstung des Angreifers (Konstante nach dem Level des Thorns-Trägers),
  ohne Wurf, ohne Crit, ohne Rückkopplung. Der Träger gilt als Angreifer.

## Cast-Regeln

Mana und Cooldown werden erst beim Abschluss eines Casts genommen; ein
abgebrochener Cast kostet nichts. Spieler haben einen GCD von 1,5 s; Auto-Attacks
prüfen und starten ihn nicht. Eine Spieler-Anfrage für einen nicht gelernten
Spell wird abgelehnt (`SpellNotLearned`).

Zauberzeit und Cooldown eines Spells für einen Caster kommen immer aus
[SpellTimings](../Assets/Scripts/Runtime/Game/Spells/SpellTimings.cs)
(Regeln in [SpeedRules](../Assets/Scripts/Runtime/Gameplay/Combat/SpeedRules.cs)),
nie direkt aus den Spell-Daten:

- Zauberzeit = `Basis / (1 + CastSpeed/100)`, nicht unter
  `min(Basis, 250 ms)`; ein Sofort-Spell bleibt sofort. Auto-Attacks (81, 82)
  sind ausgenommen; ihr Stat ist AttackSpeed. Der Server rechnet die Zeit einmal
  beim Cast-Beginn und schickt dieselbe Zahl dem Owner für Castbar und
  Bewegungs-Halt. NPC-Casts und der Tooltip nutzen dieselbe Funktion.
- Cooldown = `Basis * (1 - min(CooldownReduction, 40)/100)`, nur für Spieler;
  nicht für GCD und Swing-Timer. Slot-Cooldowns der NPCs lesen die Daten wie
  bisher.

| Feld | Bedeutung | Geprüft | Ablehnung |
|---|---|---|---|
| `req_caster_aura` | Caster trägt eine Aura dieses Spells | nur Cast-Beginn | 80 „Requires <Spell>.“ |
| `req_caster_mechanic` | Maske, eine der Mechaniken wirkt auf den Caster | nur Cast-Beginn | 81 „You must be <Mechanik>.“ |
| `req_tar_aura` | Ziel trägt eine Aura dieses Spells | Beginn, Abschluss, Trigger | 82 „Target requires <Spell>.“ |
| `req_tar_mechanic` | Maske, eine der Mechaniken wirkt auf das Ziel | Beginn, Abschluss, Trigger | 83 „Target must be <Mechanik>.“ |
| NotInCombat / TargetNotInCombat | Caster bzw. Ziel nicht im Kampf | Cast-Beginn | 62 „You are in combat.“ / 63 „Target is in combat.“ |
| `required_equipment` | 10 Nahkampfwaffe, 11 Schild, 12 Fernkampfwaffe; NPCs bestehen 10 und 12 immer | Cast-Beginn | Ausrüstungs-Meldung |

Ice Shard (32) braucht Chains of Ice auf dem Ziel, Explosive Arrow (47) Flame
Arrow, Kidney Shot (58) ein Ziel mit der Mechanik Incapacitated, Sabotage (50) Stealth.
Ein Resurrect-Spell nimmt nur einen toten Spieler als Ziel. Ein Bodenziel
außerhalb der Reichweite wird auf die Reichweite zurückgezogen; Clients zeigen
die Grafik am Punkt des Servers (`SpellExecutionResult.Destination`).

## Mechaniken, Unterbrechungen Und Auren

Mechanik-Bit = `1 << (Mechanik - 1)`
([MechanicMasks](../Assets/Scripts/Runtime/Game/Spells/MechanicMasks.cs)).
[SpellMechanicRules](../Assets/Scripts/Runtime/Game/Spells/SpellMechanicRules.cs)
gilt für Cast-Beginn und laufenden Cast, für Spieler und NPCs:

- Stun, Sleep, Incapacitated, Polymorph und Fear verhindern jeden Spell, außer
  er trägt das passende `Ignore*`-Attribut. Sleep zählt überall als Stun und
  endet bei jedem Schaden.
- Silence (Bit 16), Pacify (2) und Root (8) verhindern nur Spells, deren
  `prevention_type` das Bit trägt. Auto-Attacks gehorchen Pacify auch ohne Bit.
  19 Spieler-Fähigkeiten tragen keines der drei Bits und bleiben unter Silence
  wirkbar, darunter Ice Blast und Aimed Shot.
- Ablehnungen 70..76 nennen den Grund („You are pacified.“ bis „Interrupted.“).
- Stealth: der Aggro-Scan übersieht die Einheit; beim Anwenden fällt sie aus allen
  Bedrohungslisten. Stealth endet bei jedem eigenen Cast-Beginn außer dem
  Stealth-Spell, bei ausgeteiltem Schaden und bei erlittenem Schaden nach den
  Flags des Spells. Eine Darstellung gibt es nicht.
- Immunität: `MechanicImmunity`-Auren und die Maske der Einheit
  (`ICombatUnit.MechanicImmuneMask`). Mit `data3 = 1` entfernt der Effekt
  zusätzlich passende negative Auren des Trägers.

Unterbrechungen
([CastInterruptRules](../Assets/Scripts/Runtime/Game/Spells/CastInterruptRules.cs),
[AuraInterruptRules](../Assets/Scripts/Runtime/Game/Spells/Runtime/AuraInterruptRules.cs)):

| Flag | `cast_interrupt_flags` | Aura-Interrupt-Flags |
|---|---|---|
| 4 | ignoriert | Träger beginnt einen Cast |
| 8 | eigene Bewegung bricht den Cast ab | Träger bewegt sich |
| 16 | ignoriert | – |
| 32 | jeder Schaden | jeder Schaden |
| 64 | nur direkter Schaden | nur direkter Schaden |

Vollständig absorbierter oder vermiedener Schaden unterbricht nicht. Ein Cast
mit Zauberzeit ohne Bit 8 hält den Caster stattdessen am Ort: der Server verwirft
die Bewegungseingabe, der Owner sendet keine (15 Spells, darunter Ranged Attack 82
und Shield Block 19). Der Owner-Halt ist eine Frist, kein Zustand; er endet
spätestens nach der Zauberzeit.

Auren: jeder Aura-Slot eines Casts wird angewendet; alle Slots eines Spells von
einem Caster bilden eine Aura. Ein schon vorhandener Slot erneuert die Dauer, nur
der niedrigste Slot erhöht den Stack. Entfernen, Dispel und Ablauf betreffen die
ganze Aura. Beim Tod bleiben nur Auren mit `PersistsThroughDeath` (Bind Spirit
37), passive Auren und Reincarnation (76)
([AuraDeathRules](../Assets/Scripts/Runtime/Game/Spells/Runtime/AuraDeathRules.cs));
ein NPC, der nach Evade zu Hause ankommt, verliert alle.

## Auto-Attack Und Swing-Timer

Auto-Attacks sind die Spells 81 (Melee Swing, sofort) und 82 (Ranged Attack,
0,3 s Zauberzeit, Projektil). Den älteren Angriffspfad über einen AttackingState
gibt es nicht mehr. Das Intervall in Millisekunden
([SwingTimerRules](../Assets/Scripts/Runtime/Gameplay/Combat/SwingTimerRules.cs)):

`max(500, (Waffe + flach) * (1 + CooldownPct/100) / max(0,1, 1 + (SpeedPct + AttackSpeed)/100))`

| Größe | Quelle |
|---|---|
| Waffe | `attack_cooldown` der Haupthand- bzw. Fernkampfwaffe aus [weapons.json](../Assets/StreamingAssets/combat/weapons.json) in ms; ohne passende Waffe 2000 |
| flach | Stat MeleeCooldown / RangedCooldown aus Ausrüstung und `ModifyStat` |
| CooldownPct | `ModifyStatPct` auf diesen Stat (Arrow Flurry −50 = halbes Intervall) |
| SpeedPct | `ModifyMeleeSpeedPct` / `ModifyRangedSpeedPct` (Wisdom of Lazarus −30 = Intervall / 0,7) |
| AttackSpeed | Stat 50 aus Ausrüstung und Auren; zählt im selben Faktor wie SpeedPct |

- Nur für Spieler und nur auf dem Server erzwungen: ein Auto-Attack während des
  Timers wird still abgelehnt. Der Timer startet beim Abschluss mit
  `Intervall − Zauberzeit`, zwei Angriffe beginnen also ein Intervall auseinander.
  Nah- und Fernkampf teilen einen Timer; andere Spells berühren ihn nicht.
- Der Owner bekommt den Timer je Cast gespiegelt und fordert den nächsten Angriff
  erst danach an. Das Intervall selbst wird nicht gesendet; jeder Peer rechnet es
  aus Waffen-Ids und Aura-Snapshot. Charakterfenster und Waffen-Tooltip zeigen es.
- Die Intervalle der Waffen stehen in `weapons.json` (Langschwert 1,5 s,
  `unarmed` 1,6 s); abgestimmt sind sie nicht.
- `weapons.json` kennt nur noch `id`, `type`, `handedness`, `attack_cooldown`
  und `base_damage`.

## Schild Und Block

[ShieldRules](../Assets/Scripts/Runtime/Gameplay/Combat/ShieldRules.cs): ein
Spieler „trägt Schild“, wenn sein Offhand-Modell laut
[offhand_items.json](../Assets/StreamingAssets/combat/offhand_items.json) blocken
kann; ein NPC bei `shield_skill > 0`. `block_chance` des Offhand-Modells (buckler
5, iron_buckler 7, shield 10 %) zählt zur BlockRating des Spielers hinzu; ein
Item-Template trägt keinen Block-Stat, nur Affixe können BlockRating geben. Die
drei Zahlen sind Riftstorm-Setzungen und nicht abgestimmt. Die Rüstung des
Schilds kommt aus den Item-Regeln
([Progression und Items](PROGRESSION_AND_ITEMS.md)). Dieselbe Prüfung gilt für
Spells mit Schild-Voraussetzung (Shield Block 19, Aegis of Valor 20).

## Kampfzustand Und Tod

- Ein Spieler ist 6 s nach der letzten Kampfhandlung im Kampf
  ([CombatStateTimer](../Assets/Scripts/Runtime/Game/Combat/CombatStateTimer.cs)):
  jeder gegen oder von ihm aufgelöste Angriff mit bekanntem Angreifer (auch
  verfehlt, absorbiert oder immun), NPC-Aggro, Threat-Effekte und wirksame
  Heilung einer Einheit, die ein kämpfender NPC auf seiner Bedrohungsliste hat.
  Ein NPC ist im Kampf, solange sein KI-Zustand
  Combat ist; er markiert sein Ziel jede Sekunde neu. Der Zustand wird nur dem
  Owner repliziert.
- Tod: `UnitStats.OnServerDied(killer)`, Kampfzustand aus, Auren löschen, dann
  die Reincarnation-Prüfung. NPC-Tode meldet zusätzlich
  [NpcKillNotifier](../Assets/Scripts/Runtime/Game/Npc/NpcKillNotifier.cs) mit
  Killer und beteiligten Spielern; Erfahrung und Loot hängen daran.

## Reichweiten

Die Karte ist isometrisch gestaucht: eine Zelle misst waagerecht auf dem
Bildschirm 0,71 Welt-Einheiten, senkrecht 0,35. Alle Kampf-Reichweiten zählen
deshalb in Kartenzellen von Fußpunkt zu Fußpunkt (`CellMapSpace.CellDistance`),
wie das Vorbild:

- Spell-Reichweiten: `range` und `range_min` stehen in den Daten in Pixeln;
  `SpellUtils.RangeToCells` rechnet `Pixel / 64 / 0,7071`. Die waagerechte
  Reichweite auf dem Bildschirm bleibt damit wie zuvor: Melee Swing (130 px) 2,87
  Zellen, 610 px 13,48 Zellen.
- Flächenradien (`effectN_radius`) und die Strecken der Bewegungseffekte
  (KnockBack, Charge, SlideFrom …) sind Zellen.
- Skillshots fliegen `Richtung * Reichweite`; `ServerProjectile.SkillshotEndPoint`
  ist die gemeinsame Quelle für das Flugende auf dem Server und die Grafik des
  Clients. Ein Schritt wird vor dem Sweep auf die Restreichweite gekürzt.
- Waffen haben keine eigene Reichweite mehr; es zählt die des Auto-Attack-Spells.
- Welt-Einheiten bleiben: Projektilgeschwindigkeit, Körperradien und der
  Projektilkern von 0,18 (siehe unten).

| NPC-Reichweite | Wert | Quelle |
|---|---|---|
| Aggro | 5 Zellen | `npc/_scaling.json`; `aggro_range` ist in allen Templates -1 |
| Nahkampf | 3 Zellen | `npc/_scaling.json`; `melee_range` ist in allen Templates -1 |
| Fernkampf-Grundangriff | Reichweite des Spells, Halt bei 85 % | Spell-Daten |
| Slot-Spell ohne Reichweite | 20 Zellen | `npc/_scaling.json` |
| Hilferuf | 6 Zellen | `npc/_scaling.json` |
| Leash (Abstand vom Spawn) | 50 Zellen | `npc/_scaling.json`; sechs Templates setzen `leash_range` |

Ein verfolgender NPC rückt bis 0,25 Zellen innerhalb seiner Nahkampf-Reichweite
auf, also bis 2,75 Zellen, und schlägt schon auf dem Weg dorthin zu. Damit steht
er innerhalb der Nahkampf-Reichweite des Spielers (130 Pixel, 2,87 Zellen). Bis
2026-12-02 blieb er stehen, sobald er selbst in Reichweite war (gemessen 2,89 bis
2,97 Zellen), und der Spieler konnte ihn von dort nicht mit Nahkampf erreichen.
Bis 2026-12-01 wurden die NPC-Zahlen als Welt-Einheiten gelesen und um die
Trefferradien erhöht; bis 2026-12-02 verglichen Spell-Reichweiten, Projektile und
Flächen Welt-Einheiten, der Nahkampf-Schlag reichte damit je nach Richtung 2,9
bis 5,7 Zellen.

Projektile: Wände stoppen nur den Kern (Radius 0,18 Welt-Einheiten, der
Fußkreis); die breite Trefferfläche zählt nur gegen Einheiten. Ein Kern, der eine
Wand beim Start berührt, wird nur gestoppt, wenn der Weg in sie hineinführt. Ein
zielsuchendes Projektil endet ohne Wirkung, wenn Caster oder Ziel verschwinden,
das Ziel stirbt oder die Flugzeit (`1,5 * Reichweite / Geschwindigkeit`) abläuft.

## NPC-Kampfverhalten

[NpcController](../Assets/Scripts/Runtime/Game/Npc/NpcController.cs) führt die
Regeln aus; die Entscheidungen stehen als reine Funktionen in
[NpcAttackStanceRules](../Assets/Scripts/Runtime/Game/Npc/NpcAttackStanceRules.cs),
[NpcSpellSchedule](../Assets/Scripts/Runtime/Game/Npc/NpcSpellSchedule.cs),
[NpcSpellTargeting](../Assets/Scripts/Runtime/Game/Npc/NpcSpellTargeting.cs) und
[NpcThreatRules](../Assets/Scripts/Runtime/Game/Npc/NpcThreatRules.cs).
Reihenfolge je Kampf-Tick: Ziel mit der höchsten Bedrohung, Evade-Prüfung, Ziel
im Kampf markieren, zum Ziel drehen, Stun-Sperre, laufender Cast (der NPC steht),
Spell-Slots, Grundangriff.

Grundangriff nach `ai_type` des Templates (1 Caster, 2 Fernkämpfer, sonst
Nahkämpfer):

- Fernkampf-Spell = `spell_primary`, wenn `ai_type` 1 oder 2 ist; sonst Spell 82,
  wenn `ranged_weapon_value > 0`; sonst keiner. Als Grundangriff kostet er kein
  Mana.
- Entscheidung je Tick, erster Treffer gilt: kein Fernkampf-Spell oder nicht
  wirkbar → Nahkampf; Ziel in Nahkampf-Reichweite oder näher als `range_min` →
  Nahkampf; Ziel innerhalb 85 % der Spell-Reichweite (100 %, sobald der NPC schon
  hält) und freie Schusslinie → stehen und casten; sonst annähern. Ein NPC läuft
  nie von seinem Ziel weg.
- Nahkampf: Spell 81 alle `melee_speed` ms (Vorgabe 2000). Fernkampf: Abstand
  `ranged_speed` ms zwischen zwei Angriffsbeginnen, sonst 1,5 s für einen
  `spell_primary` und 2 s für den Waffenschuss. NPCs haben keinen Swing-Timer und
  keine Spell-Cooldowns außerhalb der Slots.
- Schaden des Waffenschusses: `ranged_weapon_value`, sonst `weapon_value`.

Spell-Slots (`spell_N_*` im Template):

- Jeder Slot würfelt einmal je `interval` ms mit `chance` Prozent, erstmals ein
  Intervall nach Kampfbeginn. Kein Wurf während NPC-GCD (1,5 s) oder Cast; Slots
  in Template-Reihenfolge, der erste Erfolg castet und gewinnt gegen den
  Grundangriff desselben Ticks.
- Nach erfolgreichem Cast: Slot für `cooldown` ms gesperrt (sonst Cooldown des
  Spells) und GCD. Scheitert die Prüfung beim Abschluss: nur GCD. Unterbrochen:
  nichts.
- Zieltyp `spell_N_targetType`: 0 aktuelles Ziel, 1 zufällige Einheit der
  Bedrohungsliste, 2 zufälliger Verbündeter derselben Fraktion, 3 der
  Verbündete mit dem größten fehlenden Lebensanteil (kein Cast, wenn niemand
  verletzt ist). Ohne Angabe: ein Spell nur für Verbündete geht auf den Caster
  (Heilung nur unter vollem Leben), alles andere auf das Ziel.

Bedrohung und Rückzug:

- Evade: kein lebendes Ziel auf der Liste oder weiter als die Leash vom Spawn →
  Bedrohung gelöscht, Cast abgebrochen, Rückweg mit doppeltem Gehtempo. Unterwegs
  nimmt der NPC Schaden, aber keine Bedrohung an. Zu Hause: Auren weg, volles
  Leben und Mana, Idle.
- Hilferuf: geht ein NPC durch Aggro oder Schaden aus Idle in den Kampf, bekommen
  alle Idle-NPCs derselben Fraktion im Umkreis von 6 Zellen 1 Bedrohung auf den
  Angreifer. Helfer rufen niemanden.
- Heil-Bedrohung: wirksame Heilung (ohne Überheilung) gibt dem Heiler
  `aufgerundet(Heilung / 2)` Bedrohung bei jedem kämpfenden NPC, der den
  Geheilten auf seiner Liste hat. Heilungen von NPCs erzeugen keine.

Respawn, Leiche und Umherlaufen gehören zu den Spawn-Daten der Karte:
[Maps](ISOMETRIC_MAP.md). Riftstorm-eigene NPC-Fähigkeiten:
[Architektur](ARCHITECTURE.md).

## Regeneration

Alle 5 s ([ExperienceRules](../Assets/Scripts/Runtime/Gameplay/Progression/ExperienceRules.cs),
Zahlen in [rules.json](../Assets/StreamingAssets/progression/rules.json)), nicht
für Tote:

| Einheit | Leben | Mana |
|---|---|---|
| Spieler im Kampf | Regeneration / 10 | Meditate / 10 |
| Spieler außerhalb | 5 % des Maximums + Regeneration / 2 | 5 % des Maximums + Meditate / 2 |
| NPC im Kampf | – | 5 % des Maximums |

NPCs erhalten Leben und Mana außerdem vollständig bei Evade-Ankunft und Respawn.
Regeneration enthält `Fortitude/2`, Meditate `Willpower/2` (siehe Hauptwerte); ein
frischer Charakter hat damit je 2.

## Bewusste Abweichungen Vom Vorbild

- Rüstung: `Rüstung / (Rüstung + 40 + 15 * Level des Angreifers)` ist eine
  Riftstorm-Regel, abgestimmt auf die Rüstungswerte der Items (Platte 20 bis
  45 % gegen gleiches Level). Das Vorbild rechnet fest mit Level 20; bis
  2026-12-02 galt hier `400 * Level des Opfers`, womit ein volles Plattenset auf
  Level 25 rund 1,5 % minderte.
- Die abgeleiteten Stats (Attack, Ranged, Spell und Healing Power), Leben, Mana
  und Regeneration aus Hauptwerten, Kontroll-Resistenz und alle Stats 42..62
  sind Riftstorm-Erweiterungen. Die Schadens-Teiler sind dieselben wie zuvor
  (STR/10, AGI/14, INT/20), nur über den Power-Stat.
- Trefferbonus aus Skill, CRG auf Parry, FRT auf Block, AGI auf Fernkampfschaden,
  eigener Ranged-Crit sowie die Crit-Boni aus STR, AGI, INT und WIL sind
  Riftstorm-Erweiterungen. Im Vorbild sind Waffen-Skills und RangedCritical ohne
  Wirkung.
- Waffenschaden-Spells rechnen prozentual auf die Waffe (FLARE-Konvention).
- Effektwerte folgen den Datenfeldern und Formeln (siehe Effektwerte); die Regel
  `data1 + data2 * clvl` des Emulators gilt nicht mehr. Die Stat-Boni aus
  Schritt 1 kommen weiterhin obendrauf (siehe Offen).
- Anzahl und Abstand der Multi-Shot-Pfeile stehen in `data2` / `data3` des
  TriggerSpell-Slots; diese Bedeutung ist eine Riftstorm-Setzung, im Export sind
  beide Felder 0.
- Ob das Vorbild Spell-Reichweiten in Zellen oder Bildschirmpixeln misst, ist
  nicht geklärt; die Umrechnung hält die waagerechte Bildschirm-Reichweite fest.
- Auto-Attack-Tempo aus `attack_cooldown` der Waffe, Block-Wert des Schilds,
  Hilferuf-Radius, 85-%-Halt der Fernkämpfer und die Heil-Bedrohung von 50 % sind
  Riftstorm-Werte.

## Nachweis

Beim letzten Lauf am 2026-12-02 bestanden 1209 EditMode-Tests, 0 schlugen fehl;
das Projekt kompiliert ohne Fehler. Kampf-Themen und ihre Tests (Zahlen aus den
Arbeitsberichten des Tages):

| Thema | Tests |
|---|---|
| Chancen, Würfelpfade mit festem Seed, Caps | `CombatFormulasTests` (17, seit 2026-11-30) |
| Kampfzustand, Auren beim Tod, Kill-Meldung, Dispel, Resurrect, Ausrüstungsprüfung | `CombatRulesTests` (25) |
| Mechaniken, Cast- und Aura-Unterbrechung, Schild | `MechanicsTests`, `InterruptAndShieldTests` (zusammen 84 Fälle) |
| Aura-Slots, Swing-Intervall, Bewegungsregel | `AuraEffectSlotTests` (20), `SwingTimerTests` (32) |
| NPC: Slot-Plan, Zieltypen, Haltung, Evade, Hilferuf, Heil-Bedrohung, Respawn-Timer | `NpcAiTests`, `NpcCombatRulesTests` (zusammen 90) |
| Effektwerte, Ränge, Schulen, Absorb, Voraussetzungen, Multi-Shot, Wandregel | `SpellRuleTests` (40), `SpellDataRuleTests` (22) |
| Tuning-Dateien: ausgelieferte Werte = Vorgaben, ungültige Eingaben | `CombatTuningTests` (13) |
| Reichweiten in Zellen | `CellRangeTests` |
| Regeneration | Teil von `ProgressionTests` |
| Stat-Modell: abgeleitete Werte, Power, Zauberzeit, Cooldown, Steal, Thorns, Find-Stats | `StatModelTests` (29), `StatCatalogTests` (4) |
| Stat-Ids gegen Affix-Namen, Gems, Items und Spells der Daten | `StatIdDataTests` (45 Fälle) |
| Rüstungsregel: Set-Werte, Minderung, Angreifer-Level | `ArmorMitigationTests` (13) |

Die Tests prüfen reine Funktionen und Daten. Nur durch Lesen des Codes geprüft
sind alle vernetzten Pfade: RPC-Reihenfolgen, Spiegelung von Swing-Timer und
Kampfzustand, der Owner-Halt bei Latenz, Cast-Abbrüche mit Toast und Castbar, die
Verdrahtung im NpcController, Projektile im Flug, der Start-Hook der
Tuning-Dateien auf Dedicated Server und im Browser.

Stat-Modell, Rüstungsregel und Stat-Ids vom Abend des 2026-12-02: nur Tests und
Kompilierung, dazu eine Abfrage im Editor ohne Play Mode an einer ungespeicherten
Kopie des Spieler-Prefabs (gesetzte Hauptwerte ergaben die erwarteten Werte für
Leben, Mana, Power, ResistAll, Kontroll-Resistenz, Regeneration und Meditate).
In keinem laufenden Spiel gemessen: veröffentlichtes Maximum von Leben und Mana,
Lauftempo, Castbar mit CastSpeed, Cooldown mit Reduktion, Steal, Thorns und
Kontroll-Resistenz im Kampf, Beute- und Erfahrungsbonus, die neue Minderung.
`UnitStats` selbst ist nicht unit-testbar (die Test-Assembly sieht keine
NetworkBehaviour-Typen).

Mit dem Auge bestätigt hat der Projektinhaber am 2026-12-02 abends: ein Antling
greift an und stirbt mit den richtigen Animationen, Schadenszahlen sind
sichtbar, die Partikel der Zauber sehen richtig aus. Zuvor im Editor als echter
Client über Zustandsabfragen und Bildausschnitte geprüft: ein Antling spielt
`run`, `swing`, `hit`, `cast` und `die`; Schadenszahlen standen anfangs hinter
Namen und Lebensbalken und werden seither über diesem Stapel gezeichnet
(lesbar über Lebensbalken, über Lebens- und Zauberbalken und über dem eigenen
Namen).

Die folgenden Spieltests liefen vor dem Abend, also mit Klassen, der alten
Rüstungsregel und den alten Stat-Ids; ihre Zahlen gelten für den heutigen Stand
nicht mehr.

Spieltest am 2026-12-02 nach den Änderungen, im Editor als Host in einem Prozess
und über Abfragen des Spielzustands (Einzelheiten im
[Projektstatus](PROJECT_STATUS.md)): Aggro bei 3,7 Zellen, Nahkampf beider
Seiten, Gift-Zauber des Antipede, Tod und Wiedereinstieg des Spielers, Rückkehr
des NPCs mit vollem Leben, Kill mit Erfahrung und Beute, Respawn nach 60
Sekunden; ein Caster bleibt auf Distanz stehen, zaubert und rückt nach, wenn das
Ziel außer Reichweite springt; ein Fernkämpfer trifft aus der Distanz.

Zweiter Lauf am selben Tag, gleicher Aufbau, Paladin auf Level 10 gegen Antipede
(Level 5):

- Spielerzauber: Holy Wrath trifft für 24 und tickt mit 1; Blazing Orb (1001)
  als Skillshot für 12 bis 14; Shock (1005) für 40 bis 42; Mending Light (1020)
  heilt 44; Force Shield (1003) legt einen Vorrat von 4 an und endet mit dem
  ersten Treffer; Mighty Blow trifft aus 2,75 Zellen für 17. Earthquake (1002)
  trifft und betäubt bei 1,5 Zellen (Schlag des NPCs um die 2 Sekunden
  verschoben) und verfehlt bei 2,45 und 2,9 Zellen, wie sein Radius von 2 Zellen
  es verlangt.
- NPC: kein Aggro bei 5,39 und 6,95 Zellen; rückt in drei Richtungen jeweils auf
  2,75 Zellen auf; schlägt alle 2 Sekunden, in einem Lauf 14 von 17 Schlägen mit
  Schaden bei 70 % Trefferchance und je 5 % Dodge, Parry und Block.
- Ungeklärt: in einem von vier Läufen machte der NPC nach einem ersten Treffer
  17 Sekunden lang keinen Nahkampfschaden, während sein Gift weiter tickte und
  die Zauber des Spielers trafen. Der Zustand des NPCs wurde in diesem Lauf
  nicht mitgeschrieben; drei Wiederholungen derselben Abfolge zeigten das
  Verhalten nicht, das Editor-Log enthält keine Ausnahme.

Nicht geprüft: Unterbrechungen, weitere Mechaniken und Block im laufenden
Spiel, die übrigen 19 neuen Fähigkeiten, alles Sichtbare, Dedicated Server,
zweiter Client, Web-Build. Die Balance (Auto-Attack-Tempo, Block-Werte,
NPC-Fähigkeiten) ist ungespielt; im Test verlor ein Paladin auf Level 1 gegen
einen Level-5-NPC in rund 20 Sekunden, und Force Shield nimmt einem Paladin mit
Intelligence 5 nur 4 Schaden ab.

Älterer Lauf, vor den genannten Änderungen: NPC-Reichweiten am 2026-12-02 im
Editor als Host gegen einen feindlichen NPC (Antipede): sechs Zellen entfernt
keine Reaktion; 4,5 Zellen entfernt Aggro und Verfolgung; erster Treffer bei 2,93
Zellen Abstand (1,64 Welt-Einheiten).

## Offen

- DoT-Ticks machen ihren flachen Wert plus den Power-Anteil: nur Immunität und
  Absorb wirken, weder Rüstung, Resistenz noch Schadens-Modifikatoren. Jeder
  Stack einer periodischen Aura trägt den Power-Bonus erneut.
- `CombatFormulas` addiert die Power-Boni (SpellPower/20, AttackPower/10,
  HealingPower/30) auf Datenformeln, die die Stats schon enthalten. Physisches
  SchoolDamage addiert außerdem den Waffenwert. `NoSpellBonus` und `NoHealBonus`
  werden nicht ausgewertet; seit Power auf Ausrüstung liegen kann, wiegt das
  schwerer.
- Eye Gouge (59) senkt seit der Korrektur der Stat-Ids keinen NPC-Trefferwert
  mehr. Ob NpcMeleeSkill und NpcRangedSkill auf 48 und 49 gehören (die zwei
  unerklärten Bits der Maske) oder der Spell ein Overlay bekommt, ist nicht
  entschieden.
- Thorns kann den Angreifer töten; der Kill zählt für den Thorns-Träger. Thorns
  eines Trägers mit niedrigem Level wird stärker gemindert.
- Ein widerstandener reiner Kontroll-Zauber setzt beide Einheiten in den Kampf,
  gibt einem ruhenden NPC aber keine Bedrohung.
- Passive und versteckte Auren fehlen im Aura-Snapshot der Clients: ein dadurch
  geänderter Stat zeigt nur auf dem Server den richtigen Wert. Maximales Leben
  und Mana und das Lauftempo sind davon ausgenommen (veröffentlicht).
- Entfernte Clients rechnen die Hauptwerte anderer Spieler ohne ausgegebene
  Punkte.
- Ein Angreifer mit niedrigem Level trifft gegen hohe Rüstung fast die Kappung
  (Level 1 gegen 154 Rüstung: 73,7 %).
- Das Modell `cursed_grave` hat weder `run` noch `swing`: Telamont's Watcher,
  Grave Horror und Salmaster's Watcher (24 Spawns, keiner wandert) greifen ohne
  Schlag-Animation an. Ein NPC, der im Schlag nachrückt, gleitet rund 0,25
  Einheiten in der Schlag-Pose.
- Aura-Typ 25 (Devotion, „Mana beim Ablauf“) hat keinen Handler; ManaBurn
  wandelt verbranntes Mana 1:1 in Schaden; PullTo mit `data1 = 0` tut nichts.
- NPCs ohne eigenen `ranged_weapon_value` schießen und werfen mit ihrem
  Nahkampf-Waffenwert, auch in Zauber-Slots wie Throw Weapon (141); im Spiel
  gemessen ist nur der Grundangriff eines Fernkämpfers.
- Schusslinie: NPC und Projektil prüfen Wände mit dem schmalen Kern. Ob ein NPC
  an Ecken Schüsse abgibt, die nie ankommen, ist ungespielt. NPC-Skillshots
  zielen auf die Position beim Abschluss und werden vor dem Cast nicht auf
  Reichweite geprüft.
- Evade hat weder Zeitlimit noch Teleport: ein NPC mit versperrtem Rückweg
  gleitet an der Wand und nimmt dabei keine Bedrohung an. Ein NPC, der sein
  letztes Ziel durch Stealth verliert, bleibt stehen.
- Resurrect ist kaum erreichbar: automatischer Respawn nach 5 s, Zauberzeiten 3
  und 5 s, tote Einheiten lassen sich nicht anklicken.
- Furcht hält Spieler vom Casten ab, bewegt sie aber nicht. Retribution (14)
  verhängt laut Text Pacify und Silence, in den Daten nur Pacify.
- `AnimLockStart` wird nicht ausgewertet; Pose und Ton eines abgebrochenen Casts
  laufen weiter. Ein still abgelehnter Fernkampf-Auto-Attack hält den Owner bis
  zu 0,5 s fest.
- Der Tooltip der Action-Bar zeigt keinen Rang; die Grafik eines TriggerSpell
  gibt es nur für Spieler-Casts. NPCs ohne Mana-Quelle im Template haben wenige
  Casts; ihre Mana-Regeneration im Kampf ist ungespielt.
- Balance insgesamt ungespielt. Seit dem Abend des 2026-12-02 zusätzlich
  verschoben: ein frischer Charakter hat 85 Leben und 70 Mana; physischer
  Schaden gegen NPCs sinkt durch die neue Rüstungsregel um rund 7 bis 33 %,
  gegen gerüstete Spieler um 9 bis 42 %; NPCs nehmen 2 bis 3 % weniger magischen
  Schaden; der Waffen-Grundschaden auf Level 25 ist das 3,9- bis 5,6-Fache des
  früheren festen Werts. Leben und Waffenwerte der NPCs wurden nicht nachgezogen.
- Ein Lauf ohne Nahkampfschaden des NPCs über 17 Sekunden ist ungeklärt (siehe
  Nachweis).

Reviewed: 2026-12-02 (alle Abschnitte gegen Code-Stand und Arbeitsberichte des Tages; abends Stat-Modell, Rüstungsregel, Stat-Ids, Treffer-Effekte und Zauberzeiten ergänzt; Spieltests nur über Zustandsabfragen, Sichtprüfung des Inhabers auf Antling-Kampf, Schadenszahlen und Partikel beschränkt)
