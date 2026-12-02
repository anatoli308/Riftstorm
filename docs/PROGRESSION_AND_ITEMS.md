# Progression, Items Und Startablauf

Dieses Dokument gehört den Regeln für Charaktererstellung, Level, gelernte
Spells, Items, Drops, Boden-Loot und Inventar. Kampfformeln stehen in
[Kampf](COMBAT.md), Owner und Szenenfluss in [Architektur](ARCHITECTURE.md).

Stand 2026-12-02: Alles hier ist an diesem Tag implementiert und durch
Kompilierung und EditMode-Tests geprüft. Nichts davon wurde in einem laufenden
Spiel gesehen; siehe Nachweis. Es gibt keine Persistenz: jede Sitzung beginnt mit
einem frischen Charakter der Stufe 1.

## Owner

| Bereich | Implementierung |
|---|---|
| Auswahl, Validierung (Client und Server) | [CharacterChoice](../Assets/Scripts/Runtime/Core/Characters/CharacterChoice.cs), [CharacterChoiceRules](../Assets/Scripts/Runtime/Core/Characters/CharacterChoiceRules.cs) |
| Handshake | [ConnectionPayload](../Assets/Scripts/Runtime/Management/ConnectionManagement/ConnectionPayload.cs), [ApprovedCharacters](../Assets/Scripts/Runtime/Management/ConnectionManagement/ApprovedCharacters.cs) |
| Frischer Charakter auf dem Server | [FreshCharacterSetup](../Assets/Scripts/Runtime/Game/Player/FreshCharacterSetup.cs) |
| Level, Erfahrung, Punkte, gelernte Spells | [PlayerProgression](../Assets/Scripts/Runtime/Game/Progression/PlayerProgression.cs) auf dem Player-Prefab |
| Reine Regeln und Tabellen | [ExperienceRules](../Assets/Scripts/Runtime/Gameplay/Progression/ExperienceRules.cs), [ProgressionRules](../Assets/Scripts/Runtime/Gameplay/Progression/ProgressionRules.cs), [ProgressionTables](../Assets/Scripts/Runtime/Gameplay/Progression/ProgressionTables.cs) |
| Erfahrung aus Kills | [KillExperienceService](../Assets/Scripts/Runtime/Game/Progression/KillExperienceService.cs) |
| Drop-Würfe | [LootRoller](../Assets/Scripts/Runtime/Game/Loot/LootRoller.cs), [DropRules](../Assets/Scripts/Runtime/Game/Loot/DropRules.cs) |
| Boden-Loot (Register und Darstellung) | [GroundLoot](../Assets/Scripts/Runtime/Game/Loot/GroundLoot.cs), [GroundLootView](../Assets/Scripts/Runtime/Game/Loot/GroundLootView.cs) |
| Aufheben, Ablegen, Benutzen, Verschieben | [PlayerItemActions](../Assets/Scripts/Runtime/Game/Items/PlayerItemActions.cs) |
| Gold | [PlayerWallet](../Assets/Scripts/Runtime/Game/Items/PlayerWallet.cs) |
| Qualität, Affixe, Anlege-Regeln | [ItemQuality](../Assets/Scripts/Runtime/Game/Items/ItemQuality.cs), [ItemRequirementRules](../Assets/Scripts/Runtime/Game/Items/ItemRequirementRules.cs) |

Der Server entscheidet alles; Clients senden Anfragen (`Request*`) und zeigen
Ergebnisse. Erfahrung, Punkte, gelernte Spells, Inventar und Gold sieht nur der
Owner; Level, Klasse, Geschlecht und Kopf sehen alle.

## Charaktererstellung Und Handshake

Der Metagame-Screen zeigt „Create your character“: Name, Körper (Male / Female),
Kopf (nur bei mehr als einer Wahl), Klasse mit einer Zeile Kennwerten, darunter
Serveradresse und Port, PLAY und SETTINGS. PLAY prüft mit derselben Funktion wie
der Server, speichert die Wahl in den PlayerPrefs und verbindet. Der Server prüft
erneut und lehnt ab oder genehmigt. Eine Vorschau der Figur gibt es nicht.

Payload: UTF-8-Text, höchstens 256 Bytes, Felder durch `\n` getrennt:
`version, "char1", name, gender, class id, head` (Zahlen 0..255). Die Version wird
auch aus einem älteren Payload gelesen, damit veraltete Clients „Version
mismatch“ erhalten. Ablehnungsgründe: `InvalidRequest`, `VersionMismatch:<v>`,
`ServerFull`, `Character:<Meldung>` (bleibt auf dem Screen stehen).

| Regel, in dieser Reihenfolge | Meldung |
|---|---|
| Name kürzer als 2 Zeichen | The name needs at least 2 characters. |
| Name länger als 16 Zeichen | The name may have at most 16 characters. |
| Anderes als Buchstabe, Ziffer, Leerzeichen, `-`, `'` | Use only letters, digits, spaces, hyphens and apostrophes. |
| Leerzeichen am Rand oder doppelt | No spaces at the start or end and no double spaces. |
| Mehr als 29 UTF-8-Bytes | The name is too long for these letters. |
| Körper nicht in `appearance.json` | Choose a body. |
| Klasse nicht in `classes.json` | Choose a class. |
| Kopf nicht unter den Köpfen des Körpers | That head is not available. |
| Nur Server: Name eines verbundenen Spielers, ohne Groß-/Kleinschreibung | That name is in use. |

Ein Name ist nur reserviert, solange sein Client verbunden ist.

Frischer Charakter (`FreshCharacterSetup.ServerApply`, nach dem Spawn): Stufe 1
der gewählten Klasse, volles Leben und Mana, die Startgegenstände aus
`classes.json`. Alle Klassen erhalten je fünf Minor Life und Minor Mana Potions
und tragen das Stoff-Set (Handwraps, Pants, Shoes, Shirt).

| Klasse | Leben / Mana je Level | STR / AGI / WIL / INT / CRG | Waffen | Action-Bar ohne gespeicherte Belegung |
|---|---|---|---|---|
| Paladin | 75 / 30 | 15 / 10 / 5 / 5 / 15 | Blade + Barricade (Buckler) | 81, 13 Mighty Blow, 10 Radiance, 9 Holy Wrath |
| Mage | 40 / 70 | 5 / 5 / 15 / 20 / 10 | Staff | 81, 31 Chains of Ice, 27 Ignite, 29 Fireball |
| Ranger | 60 / 45 | 10 / 15 / 10 / 10 / 10 | Dagger + Shortbow | 81, 82, 60 Mark Target, 46 Entangling Shot, 43 Sinister Strike |
| Bishop | 45 / 65 | 10 / 5 / 20 / 15 / 5 | Mace + Barricade (Buckler) | 81, 69 Holy Bolt, 79 Plague, 77 Rejuvenation |

Die Action-Bar wird je Charaktername lokal gespeichert
(`Riftstorm.ActionBar.Loadout.<name in Kleinbuchstaben>`); nicht gelernte Spells
werden aus der Belegung entfernt. Ohne Waffe kämpft der Spieler mit `unarmed`.

## Level, Erfahrung Und Punkte

- Höchststufe 25. Leben = `health_per_level * Level * vitals_factor`, Mana
  entsprechend; die fünf Hauptwerte = Klassenwert + ausgegebene Punkte.
- Kill-Erfahrung je Empfänger = `kill_exp(NPC-Level, begrenzt 1..25)` mal Rang
  (Boss 5, Elite 2, sonst 1; ein Elite-Boss zählt 5) mal Level-Faktor, geteilt
  durch die Empfänger, kaufmännisch gerundet, mindestens 1 bei Faktor über 0.
- Level-Faktor mit `d = NPC-Level − Spieler-Level`: `d ≤ −10` → 0; `d < 0` →
  `max(0,1, 1 + 0,1 * d)`; `d ≥ 0` → `min(1,5, 1 + 0,1 * d)`.
- Empfänger: lebende Beteiligte im Umkreis von 40 Zellen; ist die Liste leer,
  der Killer.
- Aufstieg, solange Erfahrung ≥ `exp(Level)`: abziehen, Level + 1, 5 Stat-Punkte,
  1 Skill-Punkt; danach neue Grundwerte, volles Leben und Mana (nicht bei Toten),
  „Level N“ für alle, „+N XP“ für den Owner. Auf Stufe 25 bleibt die Erfahrung 0.
- Stat-Punkt: +1 auf einen der fünf Hauptwerte.
- Lernen: 1 Skill-Punkt, Spell mit `abilities_tab == 1`, ausführbar, noch
  unbekannt → Rang 1. Es gibt keine Klassenbindung: jede Klasse kann jede
  Fähigkeit lernen.
- Rang erhöhen: 1 Skill-Punkt, Spell mit `can_level_up`, neuer Rang ≤ 10 und
  ≤ Level. Der Rang ist `splvl` in den Formeln (siehe [Kampf](COMBAT.md)).
- Bekannt ab Start: 81, 82, 245 Sleep, 273 Pick Lock und die Start-Spells der
  Klasse, jeweils Rang 1. Ein Cast eines unbekannten Spells wird abgelehnt
  („You have not learned that ability.“); NPCs und serverinterne Casts sind nicht
  betroffen.
- Regeneration: [Kampf](COMBAT.md).

HUD: Erfahrungsbalken in der Action-Bar mit Hinweis auf offene Punkte, Klasse und
Titel im Spielerrahmen, „+“-Knöpfe im Charakterfenster (C), „Learn“ und Rang-„+“
im Spellbook (P), Banner beim Aufstieg. Knöpfe sind nur aktiv, wenn die
Prüfung (`CheckSpendStatPoint`, `CheckLearnSpell`, `CheckRaiseSpellRank`) Ok
liefert. Layoutzahlen stehen in `interface/hud_config.json`,
`character_config.json` und `spellbook_config.json`.

## Datendateien Der Progression

Unter `Assets/StreamingAssets/progression`, geladen von
[ProgressionLoader](../Assets/Scripts/Runtime/Gameplay/Progression/ProgressionLoader.cs)
vor der ersten Szene; Schlüssel mit `_` sind Kommentare. Fehlen Level oder
Klassen, bleiben die Prefab-Werte und nichts wird gesperrt (Warnung im Log).

| Datei | Format |
|---|---|
| [levels.json](../Assets/StreamingAssets/progression/levels.json) | `{ "levels": [ { level, exp, kill_exp, title, vitals_factor } ] }`, 25 Zeilen in Reihenfolge 1..N |
| [classes.json](../Assets/StreamingAssets/progression/classes.json) | `{ "classes": [ { id, name, health_per_level, mana_per_level, stats{strength, agility, willpower, intelligence, courage}, starting_spells[], starting_items[{item, count}] } ] }`, 4 Klassen |
| [rules.json](../Assets/StreamingAssets/progression/rules.json) | oberste Ebene: `stat_points_per_level` 5, `skill_points_per_level` 1, `starting_skill_points` 0, `max_spell_rank` 10, `spendable_stats`, `always_known_spells`; Gruppen `experience` und `regeneration` |
| [appearance.json](../Assets/StreamingAssets/progression/appearance.json) | `{ "genders": [ { name, atlas_folder, texture_folder, heads: [ { atlas, name } ] } ] }`; Geschlecht und Kopf reisen als Index |

`experience`: `grey_level_difference` 10, `penalty_per_level_below` 0,1,
`min_multiplier` 0,1, `bonus_per_level_above` 0,1, `max_bonus_multiplier` 1,5,
`elite_multiplier` 2, `boss_multiplier` 5, `share_range_cells` 40.
`regeneration`: `tick_seconds` 5, `in_combat_health_stat_divisor` 10,
`in_combat_mana_stat_divisor` 10, `out_of_combat_health_percent` 5,
`out_of_combat_mana_percent` 5, `out_of_combat_stat_divisor` 2,
`npc_in_combat_mana_percent` 5.

## Entwicklungsbefehle

Konsole: `/level N`, `/xp N`, `/points N`, `/learn all | <entry>` und `/give`.
Der Server führt sie nur aus, wenn
[DevCommandGate](../Assets/Scripts/Runtime/Game/Player/DevCommandGate.cs) es
erlaubt (`Application.isEditor || Debug.isDebugBuild`); sonst antwortet er
„Development commands are disabled on this server.“ `/learn <entry>` lehrt jeden
vorhandenen Spell, `/learn all` nur lernbare Fähigkeiten.

## Items

- Qualität = Seltenheit, eine Zuordnung (`ItemQuality.ToRarity`): 2 Common, 3
  Magic, 4 Rare, 5 Epic, 6 Legendary. Affixe: bis Qualität 2 keine, 3 eines, 4
  bis 6 zwei; nur anlegbare Items würfeln, das Band ist `item_level`, sonst
  `required_level`. `ItemFactory` erzeugt Instanzen für Drops, `/give`,
  Startgegenstände.
- Anlegen: Level („Requires level N.“), Klasse falls gesetzt, und der Kampf muss
  das Modell kennen (Haupthand und Fernkampf in `combat/weapons.json`, Nebenhand
  in `combat/offhand_items.json` und kein Zweihänder), sonst „You cannot equip
  that.“ Ein Zweihänder verlangt Platz für Nebenhand und Fernkampfwaffe.
  `required_class` tragen nur die 80 nicht anlegbaren Folianten.
- Benutzen: Item mit `spell_1`, Level erfüllt, dann der normale Cast (Prüfungen,
  Cooldown, Zauberzeit) ohne die Gelernt-Sperre; ein Stück wird verbraucht, wenn
  der Spell gewirkt hat.
- Inventar stapelt nach identischer Instanz, nicht nur nach Template.
- Gold: `PlayerWallet`, höchstens 999 999 999. Händler gibt es nicht.

## Drop-Regeln

[items/_drop_rules.json](../Assets/StreamingAssets/items/_drop_rules.json), Form
`{ gruppe: { schlüssel: zahl } }`, geladen vor der ersten Szene. Reihenfolge je
Kill: Gold, Ausrüstungswürfe, Qualitätswürfe des Templates, Trank, Trödel,
eigene Loot-Zeilen. Rang: Boss vor Elite.

| Gruppe | Werte |
|---|---|
| gold | Chance 70 %; `(2 * NPC-Level + 0..5)` mal 1 / 3 / 10 (normal / Elite / Boss), mal `custom_gold_ratio` des Templates |
| gear | Würfe 1 / 2 / 4, Chance je Wurf 22 / 60 / 100 %; 30 % Waffe, vom Rest 15 % Schmuck, sonst Rüstung; Item-Level = NPC-Level (1..25), zu 25 % eines darunter |
| gear_quality_weights | Qualität 2..6: normal 62 / 28 / 8 / 1,7 / 0,3; Elite 30 / 45 / 20 / 4 / 1; Boss 0 / 40 / 40 / 15 / 5 |
| potions | Chance 12 / 30 / 100 %; gleichverteilt unter `_potions_worldloot` der höchsten erfüllten Stufe |
| junk | Chance 30 %; nach Modell-Id |
| ground | Lebensdauer 180 s, Reservierung 30 s, Aufheben bis 3 Zellen, Gold automatisch bis 1,5 Zellen, Streuung 1,2 Zellen, höchstens 600 Einträge |

Eigene Zeilen (`items/_loot.json`): jede Zeile ohne Bedingung der `lootId` des
Templates würfelt mit eigener Chance und Anzahl. `loot_*_chance` des Templates
gibt je einen Zusatzwurf für Qualität 3 bis 6. Der Schmuck-Anteil ist eine
Riftstorm-Ergänzung, weil Ringe, Ketten und Gürtel sonst nie fielen.

## Boden-Loot

„GroundLoot“ ist ein in der Game-Szene platziertes NetworkObject außerhalb von
„Maps“; die Liste ist für alle repliziert. Drops streuen um die Leiche, sind 30 s
für den Killer reserviert (sonst den ersten Beteiligten), verfallen nach 180 s;
über 600 Einträgen verschwindet der älteste.

- Aufheben (`RequestPickup`): Eintrag vorhanden, Spieler lebt, höchstens 3 Zellen
  entfernt, nicht für einen anderen reserviert. Was nicht ins Inventar passt,
  bleibt liegen („Inventory is full.“). Gold im Umkreis von 1,5 Zellen sammelt
  eine Server-Prüfung viermal pro Sekunde ein.
- Ablegen: der Stapel landet unreserviert zu Füßen des Spielers.
- Darstellung nur auf Clients: Loot im Umkreis von 30 Einheiten der Kamera
  bekommt ein Sprite; ein neuer Drop spielt sechs Frames (0,6 s) und liegt danach
  auf Sorting Order −600. Darüber steht ein Etikett (Name, Anzahl, „N Gold“) in
  der Qualitätsfarbe; für andere reservierter Loot ist abgedunkelt.
- Linksklick auf Etikett oder Sprite hebt auf; im Maus-Schema läuft die Figur
  hin, im Tastatur-Schema erscheint „You are too far away.“
- Qualitätsfarben an einer Stelle (`LootConfig.QualityColor`): 1 grau, 2 weiß, 3
  grün, 4 blau, 5 gold, 6 violett.

| Datei | Inhalt |
|---|---|
| [items/_loot_visuals.json](../Assets/StreamingAssets/items/_loot_visuals.json) | `fallback`, `gold` (Schwellen 25 / 100 → coins5 / coins25 / coins100), `rules` (erste passende Regel aus `model`, `equip_type`, `icon`, `name` mit `*`) |
| `StreamingAssets/loot/<sheet>.json`, `Art/loot/<sheet>.png` | 39 FLARE-Atlanten, Animation `power`, 6 Frames, 600 ms |
| [interface/loot_config.json](../Assets/StreamingAssets/interface/loot_config.json) | Sichtweite, Sorting Orders, `spriteScale` 0,3333, Etikett-Maße, `qualityColors` |
| [items/_armor_visuals.json](../Assets/StreamingAssets/items/_armor_visuals.json) | `body` (Standard-Atlas → Layer), `models` (Item-Modell → Layer und Atlas), 35 Modelle |

Helm, Beine, Hände und Halskette (5758 Templates) haben kein eigenes Loot-Sprite
und zeigen den Beutel.

## Inventar Und Charakterfenster

| Mausaktion | Ergebnis |
|---|---|
| Druck auf ein HUD-Element | wirkt nie in der Welt (siehe [Architektur](ARCHITECTURE.md)) |
| Inventar: Linksklick | anlegen (nur anlegbare Items) |
| Inventar: Rechtsklick | benutzen (Items mit `spell_1`) |
| Inventar: auf anderen Slot ziehen | verschieben, Stapel vereinen (Rest bleibt), tauschen |
| Inventar: auf passenden Ausrüstungs-Slot ziehen | anlegen; falscher Slot → „You cannot equip that.“ |
| Inventar: außerhalb jedes HUD-Elements loslassen | Stapel ablegen; mit Shift ein Stück |
| Charakterfenster: Linksklick | ablegen in den ersten freien Slot |
| Charakterfenster: auf leeren Inventar-Slot ziehen | ablegen dorthin; auf ein Item desselben Slots → tauschen |

Der Tooltip nennt Name mit Affixen in der Qualitätsfarbe, Qualität, Slot,
Item-Level, Waffenwerte, Stats, jeden Affix-Bonus, Anforderungen (rot, wenn nicht
erfüllt), „Use:“, Stapel, Verkaufswert. Slots tragen einen Rand in der
Qualitätsfarbe.

Rüstung auf der Figur
([PlayerArmorVisuals](../Assets/Scripts/Runtime/Game/Combat/PlayerArmorVisuals.cs)):
Chest, Legs, Boots, Hands und Helm tauschen die Körper-Layer für alle Beobachter;
ein leerer Slot oder ein unbekanntes Modell stellt den Standard-Layer wieder her.
128 Rüstungs-Templates (125 Helme) haben kein Modell und ändern nichts.

## Nachweis

943 von 943 EditMode-Tests am 2026-12-02 bestanden, Kompilierung ohne Fehler.
Zahlen aus den Arbeitsberichten des Tages:

| Thema | Tests |
|---|---|
| Progression: Dateien, Kill-Erfahrung, Aufstieg, Punkte, Lernen, Regeneration | `ProgressionTests`, `ProgressionDataTests` (zusammen 35) |
| HUD-Texte der Progression | `ProgressionHudTextTests` (14) |
| Drop-Würfe, ausgelieferte Tabellen, Seed-Determinismus | `LootRollerTests` (25) |
| Affixe, Reservierung, Aufheben, Stapeln, Gold, Anlege-Regeln, Startgegenstände | `ItemRulesTests` (26) |
| Loot-Sprites je Template (alle 17179), Etiketten, Farben | `GroundLootViewTests` (81 Fälle) |
| Tooltip, Verschieben, Slot-Regeln, Rüstungs-Modelle in beiden Körpern, HUD-Sperre | `InventoryUiTests` (45) |
| Namensregeln, Payload, eindeutige Namen, Startausrüstung und Start-Bar je Klasse | `StartFlowTests`, `ConnectionHandshakeTests` (46 neue Fälle) |

Im Editor ohne Play Mode zusätzlich: die Loader lesen die ausgelieferten Dateien
ohne Warnung; PlayerCharacter.prefab hat keine fehlenden Skripte, die
gespeicherte Szene 818 unterschiedliche In-Scene-Ids (817 NPCs und GroundLoot);
die Visual Trees von Erfahrungsbalken, Charakterfenster und Spellbook wurden mit
eingesetzten Testdaten gebaut; der Connect-Screen lädt mit allen abgefragten
Elementen.

Spieltest am 2026-12-02 im Editor über Abfragen des Spielzustands (Einzelheiten
im [Projektstatus](PROJECT_STATUS.md)): als Client gegen den Server im zweiten
Editor Charaktererstellung, Handshake, Startausrüstung, Level-Aufstieg per
Entwicklungsbefehl, Stat-Punkte, Lernen und Rang, Fallenlassen und Aufheben; als
Host Erfahrung und Beute aus einem Kill, Gold-Einsammeln, Trank-Benutzung.

Nicht geprüft: alles auf dem Bildschirm (Formular, Balken, Fenster, Etiketten,
Sprite-Größe, Rüstung auf der Figur mit dem Auge), Bedienung per Maus (Ziehen,
Klicks, HUD-Sperre), Anlege-Regeln und volles Inventar im laufenden Spiel,
Reservierung gegenüber einem zweiten Spieler, eindeutige Namen, Late Join,
Dedicated-Server- und Web-Build.

## Offen

- Keine Persistenz: Charakter, Level, Inventar und Gold gehen mit der Sitzung
  verloren; gespeicherte Action-Bar-Slots mit nicht mehr bekannten Spells werden
  beim Login geleert.
- Keine Händler; der Verkaufswert im Tooltip hat keine Funktion.
- Die Schlüssel 1134 und 1139 haben keine Loot-Zeile und sind nicht erhältlich.
  18 `lootId`s von NPC-Templates haben keine Zeilen; elf Zeilen mit Bedingung
  werden übersprungen.
- Keine Vorschau der Figur im Ersteller (Metagame referenziert Game nicht).
- Klassenloses Lernen: jede Klasse kann jede Fähigkeit lernen. 80
  Schriftrollen wirken Klassen-Fähigkeiten ohne Lernen, wie in den Daten.
- `spriteScale` 1/3 und das Aussehen der Etiketten sind ungesehen. Ruhender Loot
  liegt unter jedem Layer-3-Tile; hinter einer Wand findet man ihn nur am Etikett.
- Etiketten und Nametags sind IMGUI: sie sind gegen Klicks gesperrt, werden aber
  über HUD-Fenstern gezeichnet.
- Auf reinen Clients kann der Tooltip eines gerade angelegten Items kurz das
  alte Item zeigen (Reihenfolge der replizierten Listen; nicht nachgestellt).
- Entfernte Clients sehen die Hauptwerte anderer Spieler ohne ausgegebene Punkte.
- Keine Begrenzung der Anfragerate für Aufheben, Ablegen, Verschieben.
- Kein Ton für Aufstieg und Loot (keine passende Datei vorhanden).

Reviewed: 2026-12-02 (neu; gegen Code-Stand, Datendateien und Arbeitsberichte des Tages; Spieltest nur über Zustandsabfragen im Editor)
