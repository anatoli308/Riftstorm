# Kampf-Formeln Und Stat-Auswertung

Owner der Formeln ist
[CombatFormulas](../Assets/Scripts/Runtime/Gameplay/Combat/CombatFormulas.cs);
die Werte liefern [UnitStats](../Assets/Scripts/Runtime/Game/Combat/UnitStats.Stats.cs)
und [PlayerStats](../Assets/Scripts/Runtime/Game/Combat/PlayerStats.cs). Vorbild ist
der Dreadmyst-Server (`backup_stuff/dreadmyst_stuff/source_server/Server/src/Combat/CombatFormulas.cpp`).
Der Server würfelt und rechnet; Clients zeigen nur das Ergebnis.

## Woher Ein Stat Kommt

Jeder Kampfwert ist Basis + Ausrüstung + Auren:

- Basis: serialisierte Felder in UnitStats. `UnitStats.GetRawStat` ist die einzige
  Zuordnung von `StatId` auf diese Felder. NPCs bekommen ihre Werte vor dem Spawn
  aus dem NPC-Template (FlareNpcSpawner): Stärke, Agility, Rüstung, Leben, Mana,
  Level, Waffenschaden, Intellect, Willpower, Courage, Melee-/Ranged-Skill.
- Ausrüstung (nur Spieler): `PlayerStats` summiert Item- und Affix-Boni je `StatId`.
- Auren: `ModifyStat` (flach) und `ModifyStatPct`, über die Stat-Maske des Spells.
  Reihenfolge `(Basis + Ausrüstung + flach) * (1 + Prozent/100)`.

| Stat | Wirkung |
|---|---|
| Health, Mana | Obergrenze von Leben und Mana |
| ArmorValue | Reduktion physischen Schadens |
| Strength | +STR/10 Schaden physischer Angriffe, +STR/20 % Melee-Crit |
| Agility | +AGI/14 Schaden mit Fernkampfwaffe, +AGI/53 % Ranged-Crit, +AGI/20 % Dodge |
| Intelligence | +INT/20 magischer Schaden, +INT/30 Heilung, +INT/30 % Spell-Crit |
| Willpower | +WIL/15 Heilung, +WIL/40 % Heal-Crit |
| Courage | +CRG/30 % Parry |
| Fortitude | +FRT/30 % Block |
| WeaponValue, RangedWeaponValue | Waffenschaden (Nah- bzw. Fernkampf) |
| MeleeCritical, RangedCritical, SpellCritical | Crit-Chance der jeweiligen Angriffsart |
| DodgeRating, DodgeChanceBonus | Dodge-Chance |
| ParryRating, ParryChanceBonus | Parry-Chance, nur mit Waffe |
| BlockRating, BlockChanceBonus, ShieldSkill | Block-Chance (ShieldSkill/5), nur mit Schild |
| ResistFrost, ResistFire, ResistShadow, ResistHoly | Resist-Chance und Reduktion magischen Schadens der Schule |
| Waffen-Skills, NpcMeleeSkill, NpcRangedSkill | Skill/25 % Trefferchance; Spieler: der Skill der geführten Waffe |

Ohne Wirkung:

- Regeneration und Meditate: es gibt kein Regenerations-System, auch nicht im
  Vorbild.
- MeleeCooldown, RangedCooldown und die Auren `ModifyMeleeSpeedPct` /
  `ModifyRangedSpeedPct` (z. B. Arrow Flurry): nur der ältere Angriffspfad über
  den AttackingState liest sie. Auto-Attacks laufen als Spell 81/82 im festen
  Global Cooldown von 1,5 s; auch `attack_cooldown` der Waffe zählt dort nicht.
- Bartering, Lockpicking, Perception.
- Die Resistenzen Arcane und Nature haben keine `StatId` und kommen nur aus dem
  Inspector.

## Trefferwurf

Die Schule des Angriffs entscheidet, nicht ob er ein Auto-Attack oder eine
Fähigkeit ist. Ein Level-Rückstand des Angreifers zählt bis höchstens 10 Level;
ein Level-Vorsprung bringt nichts.

Physisch (`RollPhysicalHit`): Miss → Dodge → Parry → Block → Glancing → Crit → Hit.
Magisch (`RollSpellHit`): Miss → Resist → Crit → Hit.

| Chance | Formel | Grenzen |
|---|---|---|
| Treffer | 95 − 5 je Level Rückstand + Skill/25 | 1..100 |
| Dodge | 5 + AGI/20 + DodgeRating + DodgeChanceBonus | 0..75 |
| Parry | 5 + ParryRating + ParryChanceBonus + CRG/30 | 0..75, 0 ohne Waffe |
| Block | BlockRating + BlockChanceBonus + ShieldSkill/5 + FRT/30 | 0..75, 0 ohne Schild |
| Glancing | 10 je Level Rückstand über 2 hinaus | nur physisch |
| Resist | 3 je Level Rückstand + Resistenz/10 | 0..75, nur magisch |
| Crit | 5 + Crit-Wert der Angriffsart − 2 je Level Rückstand | 0..100 |
| Heal-Crit | 5 + Spell-Crit + WIL/40 | 0..100 |

Das Charakterfenster zeigt Crit und Dodge aus denselben Funktionen, gegen einen
Gegner gleichen Levels.

Spell-Attribute schränken den Wurf ein (`AttackFlags`, vom SpellExecutor aus
`SpellAttributes` übersetzt): `CantCrit`, `ImpossibleMiss`, `ImpossibleDodge`,
`ImpossibleParry`, `ImpossibleBlock`, `IgnoreArmor`, `IgnoreResistances`. Aimed
Shot und Smite sind damit weder ausweich- noch parier- oder blockbar.
`NoSpellBonus` und `NoHealBonus` werden nicht ausgewertet.

## Schaden Und Heilung

1. Grundschaden: magisch `Effektwert + INT/20`; physisch flach
   `Effektwert + STR/10 + WeaponValue`; Waffenschaden-Spells und Auto-Attacks
   `Effektwert % * (Waffe + WeaponValue) + STR/10` bzw. mit Fernkampfwaffe `+ AGI/14`.
2. Streuung ±10 %.
3. Minderung: physisch `Rüstung / (Rüstung + 400 * Level des Opfers)`, magisch
   `Resistenz / (Resistenz + 100)`, jeweils höchstens 75 %.
4. Trefferart: Crit ×2, Glancing ×0,7, Block ×0,7, Resist ×0,5. Miss, Dodge, Parry
   und Immune machen keinen Schaden.
5. Auren `ModifyDamageDealtPct` und `ModifyDamageReceivedPct`, dann mindestens 1.

Heilung: `Effektwert + WIL/15 + INT/30`, Streuung ±5 %, Crit ×2, dann die
Heil-Auren.

## Bewusste Abweichungen Vom Vorbild

- Rüstung skaliert mit dem Level des Opfers; das Vorbild rechnet fest mit Level 20
  (bei Level 20 identisch).
- Trefferbonus aus Skill, CRG auf Parry, FRT auf Block, AGI auf Fernkampfschaden,
  eigener Ranged-Crit sowie die Crit-Boni aus STR, AGI, INT und WIL sind
  Riftstorm-Erweiterungen. Im Vorbild sind Waffen-Skills und RangedCritical ohne
  Wirkung.
- Waffenschaden-Spells rechnen prozentual auf die Waffe (FLARE-Konvention).
- `CalculateMeleeDamage` (direkter Waffenschlag mit STR/2) gehört zum älteren
  Angriffspfad über den AttackingState. Auto-Attacks laufen über die Spells 81
  und 82 und damit über `CalculateSpellDamage`.

## Nachweis

`CombatFormulasTests` (EditMode, 17 Tests) prüft die Chancen als reine Funktionen
und die Würfelpfade mit festem Seed: Level-Malus, Caps, Parry ohne Waffe, Block
ohne Schild, physische Fähigkeiten parierbar, magische nicht ausweichbar,
teilweiser Resist, Block-Faktor, Ranged-Crit, Angriffs-Einschränkungen. Am
2026-11-30 bestanden.

Nicht geprüft: ein Kampf im laufenden Spiel nach dieser Änderung. Im Editor-Client
wurden nur die Spielerwerte gelesen; auf dem Testserver standen keine NPCs.

Reviewed: 2026-11-30
