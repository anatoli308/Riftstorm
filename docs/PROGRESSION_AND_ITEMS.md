# Progression, Items Und Startablauf

Dieses Dokument gehört den Regeln für Charaktererstellung, Level, gelernte
Spells, Zugriffsstufen und Konsolenbefehle, Items, Drops, Boden-Loot und
Inventar. Kampfformeln und die Wirkung jedes Stats stehen in
[Kampf](COMBAT.md), Owner und Szenenfluss in [Architektur](ARCHITECTURE.md).

Stand 2026-12-02: Alles hier ist an diesem Tag implementiert und durch
Kompilierung und EditMode-Tests geprüft. Am Abend wurden die Klassen entfernt
und Zugriffsstufen, Item-Grundwerte, sechs Affix-Plätze und die Riftstorm-Affixe
eingeführt; davon lief im Spiel nur eine kurze Prüfung als Client (siehe
Nachweis). Es gibt keine Persistenz und keine Konten: jede Sitzung beginnt mit
einem frischen Charakter der Stufe 1.

## Owner

| Bereich | Implementierung |
|---|---|
| Auswahl, Validierung (Client und Server) | [CharacterChoice](../Assets/Scripts/Runtime/Core/Characters/CharacterChoice.cs), [CharacterChoiceRules](../Assets/Scripts/Runtime/Core/Characters/CharacterChoiceRules.cs) |
| Handshake | [ConnectionPayload](../Assets/Scripts/Runtime/Management/ConnectionManagement/ConnectionPayload.cs), [ApprovedCharacters](../Assets/Scripts/Runtime/Management/ConnectionManagement/ApprovedCharacters.cs) |
| Frischer Charakter auf dem Server | [FreshCharacterSetup](../Assets/Scripts/Runtime/Game/Player/FreshCharacterSetup.cs), Startwerte in [CharacterStart](../Assets/Scripts/Runtime/Gameplay/Progression/CharacterStart.cs) |
| Zugriffsstufen und Befehlsrechte | [GmLevel](../Assets/Scripts/Runtime/Gameplay/Access/GmLevel.cs) (mit `CommandAccessRules`), [ServerGmAccess](../Assets/Scripts/Runtime/Gameplay/Access/ServerGmAccess.cs), [ConsoleCommandRegistry](../Assets/Scripts/Runtime/Game/UI/Console/Commands/ConsoleCommandRegistry.cs) |
| Level, Erfahrung, Punkte, gelernte Spells | [PlayerProgression](../Assets/Scripts/Runtime/Game/Progression/PlayerProgression.cs) auf dem Player-Prefab |
| Reine Regeln und Tabellen | [ExperienceRules](../Assets/Scripts/Runtime/Gameplay/Progression/ExperienceRules.cs), [ProgressionRules](../Assets/Scripts/Runtime/Gameplay/Progression/ProgressionRules.cs), [ProgressionTables](../Assets/Scripts/Runtime/Gameplay/Progression/ProgressionTables.cs) |
| Erfahrung aus Kills | [KillExperienceService](../Assets/Scripts/Runtime/Game/Progression/KillExperienceService.cs) |
| Drop-Würfe | [LootRoller](../Assets/Scripts/Runtime/Game/Loot/LootRoller.cs), [DropRules](../Assets/Scripts/Runtime/Game/Loot/DropRules.cs) |
| Boden-Loot (Register und Darstellung) | [GroundLoot](../Assets/Scripts/Runtime/Game/Loot/GroundLoot.cs), [GroundLootView](../Assets/Scripts/Runtime/Game/Loot/GroundLootView.cs) |
| Aufheben, Ablegen, Benutzen, Verschieben | [PlayerItemActions](../Assets/Scripts/Runtime/Game/Items/PlayerItemActions.cs) |
| Gold | [PlayerWallet](../Assets/Scripts/Runtime/Game/Items/PlayerWallet.cs) |
| Qualität, Affixe, Grundwerte, Anlege-Regeln | [RarityTiers](../Assets/Scripts/Runtime/Game/Items/RarityTiers.cs), [ItemRoller](../Assets/Scripts/Runtime/Game/Items/ItemRoller.cs), [ItemBaseStatRules](../Assets/Scripts/Runtime/Game/Items/ItemBaseStatRules.cs), [ItemInstance](../Assets/Scripts/Runtime/Game/Items/ItemInstance.cs), [ItemRequirementRules](../Assets/Scripts/Runtime/Game/Items/ItemRequirementRules.cs) |

Der Server entscheidet alles; Clients senden Anfragen (`Request*`) und zeigen
Ergebnisse. Erfahrung, Punkte, gelernte Spells, Inventar, Gold und die eigene
Zugriffsstufe sieht nur der Owner; Level, Geschlecht und Kopf sehen alle.

## Charaktererstellung Und Handshake

Der Metagame-Screen zeigt „Create your character“: Name, Körper (Male / Female),
Kopf (nur bei mehr als einer Wahl), eine Hinweiszeile mit den Startpunkten aus
`character.json` („Every character starts with 25 stat points and 3 skill points
to spend.“), darunter Serveradresse und Port, PLAY und SETTINGS. Eine Klasse
wählt man nicht: ein Charakter entsteht aus den Punkten und Fähigkeiten, die
sein Spieler verteilt. PLAY prüft mit derselben Funktion wie
der Server, speichert die Wahl in den PlayerPrefs und verbindet. Der Server prüft
erneut und lehnt ab oder genehmigt. Eine Vorschau der Figur gibt es nicht.

Payload: UTF-8-Text, höchstens 256 Bytes, fünf Felder durch `\n` getrennt:
`version, "char2", name, gender, head` (Zahlen 0..255). Ein älterer
`char1`-Payload (sechs Felder mit Klasse) wird nicht gelesen: bei abweichender
Version antwortet der Server „Version mismatch“, sonst `InvalidRequest`.
Ablehnungsgründe: `InvalidRequest`, `VersionMismatch:<v>`,
`ServerFull`, `Character:<Meldung>` (bleibt auf dem Screen stehen).

| Regel, in dieser Reihenfolge | Meldung |
|---|---|
| Name kürzer als 2 Zeichen | The name needs at least 2 characters. |
| Name länger als 16 Zeichen | The name may have at most 16 characters. |
| Anderes als Buchstabe, Ziffer, Leerzeichen, `-`, `'` | Use only letters, digits, spaces, hyphens and apostrophes. |
| Leerzeichen am Rand oder doppelt | No spaces at the start or end and no double spaces. |
| Mehr als 29 UTF-8-Bytes | The name is too long for these letters. |
| Körper nicht in `appearance.json` | Choose a body. |
| Kopf nicht unter den Köpfen des Körpers | That head is not available. |
| Nur Server: Name eines verbundenen Spielers, ohne Groß-/Kleinschreibung | That name is in use. |

Ein Name ist nur reserviert, solange sein Client verbunden ist.

Frischer Charakter (`FreshCharacterSetup.ServerApply`, nach dem Spawn), alles aus
[character.json](../Assets/StreamingAssets/progression/character.json):

| Größe | Wert |
|---|---|
| Level | 1, volles Leben und Mana |
| Leben / Mana je Level | 55 / 50, dazu 6 Leben je Fortitude und 4 Mana je Willpower ([Kampf](COMBAT.md)): auf Stufe 1 85 / 70 |
| Hauptwerte | Strength, Agility, Willpower, Intelligence, Courage, Fortitude je 5 |
| Offene Punkte | 25 Stat-Punkte, 3 Skill-Punkte |
| Bekannte Spells | `always_known_spells` aus `rules.json` (81, 82, 245 Sleep, 273 Pick Lock); `starting_spells` ist leer |
| Angelegt | Shirt, Pants, Shoes, Handwraps, Blade (Haupthand), Barricade (Schild), Shortbow (Fernkampf) |
| Im Inventar | Staff, je fünf Minor Life und Minor Mana Potions |
| Action-Bar ohne gespeicherte Belegung | 81 Melee Swing, 82 Ranged Attack |
| Zugriffsstufe | aus `gm.json` nach dem Namen (siehe Zugriffsstufen) |

Startgegenstände werden in der Reihenfolge der Datei vergeben: ein anlegbares
Item wird angelegt, wenn sein Slot noch frei ist, alles andere geht ins Inventar.
Die Belegung der Action-Bars wird je Charaktername lokal gespeichert; nicht
gelernte Spells werden daraus entfernt (Format: [Architektur](ARCHITECTURE.md)).
Ohne Waffe kämpft der Spieler mit `unarmed`.

## Konten, Login Und Speicherung

Stand 2026-12-03, implementiert und durch Tests sowie einen Live-Lauf des
Clients gegen den Dienst geprüft, aber in keinem laufenden Spiel benutzt.

- Konto-Dienst: eigener kleiner Dienst im Ordner `authserver-riftstorm`
  (Python, FastAPI, SQLite, Passwörter mit scrypt, Sitzungs-Token mit Ablauf).
  Start in cmd: `cd /d d:\Riftstorm\authserver-riftstorm`, dann
  `set "RIFTSTORM_AUTH_DEV=1"` und `.venv\Scripts\python.exe -m riftstorm_auth`
  (Port 8010; ohne Dev-Modus verlangt er `RIFTSTORM_SERVER_KEY`). Routen,
  Umgebungsvariablen und Regeln stehen im Docstring von
  `riftstorm_auth/__main__.py`. Der Auth-Server des anderen Projekts wird nicht
  benutzt.
- Einstellungen:
  [network/_accounts.json](../Assets/StreamingAssets/network/_accounts.json)
  (`AccountSettings`): `auth_url`, `guest_logins` (true = der bisherige
  Gast-Zugang ohne Konto bleibt möglich, Gäste werden nie gespeichert),
  `server_name`, `save_interval_seconds` 120, `presence_interval_seconds` 30,
  `request_timeout_seconds`. Der Server-Schlüssel steht nie in dieser Datei: der
  Game-Server liest `RIFTSTORM_SERVER_KEY` aus seiner Umgebung (im Editor und in
  Development-Builds ersatzweise den Dev-Schlüssel des Dienstes). Mit
  `RIFTSTORM_AUTH_URL` in seiner Umgebung spricht der Game-Server den Dienst
  unter einer anderen Adresse an als die Clients (`ServerAuthUrl`; auf dem Host
  `http://127.0.0.1:8010`). Betrieb auf dem Host:
  [Distribution](DISTRIBUTION.md).
- Client (Metagame, `AccountFlow`): Login oder Konto anlegen, Charakterliste
  (höchstens 8 je Konto), Charakter anlegen (Name 3 bis 16 Buchstaben, Körper,
  Kopf), löschen mit Namensbestätigung, „Enter world“. Das Token bleibt nur im
  Speicher; gemerkt werden Kontoname und zuletzt gewählter Charakter. Nach
  „Leave Game“ landet der Spieler wieder in der Charakterliste.
- Verbindung: Payload `acct1` (Version, Token, Charakter-Id). Der Game-Server
  fragt den Dienst (`ServerConnectionApproval`, `ServerAccounts.JoinAsync`) und
  lässt die Verbindung so lange offen; Name, Körper, Kopf und Zugriffsstufe
  (die höhere aus `gm.json` und dem Konto) kommen aus der Antwort. Ablehnungen:
  abgelaufenes Login, Charakter schon online, Dienst nicht erreichbar,
  beschädigter oder neuerer Speicherstand.
- Speicherstand: `CharacterSnapshot` Version 1 als JSON (höchstens 256 KiB,
  gemessen 55 KB im schlimmsten Fall): Level, Erfahrung, alle Punkte, gelernte
  Fähigkeiten und Talente mit Rängen, Inventar, Taschen, Ausrüstung, Gold, Leben
  und Mana, Karte und Zelle, PvP- und Hardcore-Schalter. Nicht gespeichert:
  Cooldowns, Auren, PvP-Zeiten, Rückkauf-Liste; Action-Bar und Tasten liegen
  weiter lokal beim Client. Items, Zauber oder Karten, die es nicht mehr gibt,
  fallen einzeln mit Warnung weg; ein Stand mit neuerer Version wird abgelehnt
  und nie überschrieben.
- Gespeichert wird beim Verlassen, alle 120 s reihum, mit `/saveall`
  (Administrator) und beim Beenden des Servers (höchstens 10 s Wartezeit; ein
  abgeschossener Server verliert bis zu ein Speicherintervall).
- Wer ist online: das Social-Fenster (O) und `/who` fragen den Game-Server
  (Name, Level, Karte, PvP-Marke, höchstens 128 Einträge je Antwort plus
  Gesamtzahl); das braucht keinen Konto-Dienst. Die Zeile „All servers: N“ und
  die Zahl auf dem Login-Bildschirm kommen aus `/api/status` des Dienstes.

## Level, Erfahrung Und Punkte

- Höchststufe = Zeilenzahl von `levels.json`, derzeit 25. Leben =
  `health_per_level * Level * vitals_factor` (Stufe 25: 2063), Mana entsprechend
  (1875), jeweils vor dem Beitrag von Fortitude und Willpower; die sechs
  Hauptwerte = Startwert + ausgegebene Punkte.
- Kill-Erfahrung je Empfänger = `kill_exp(NPC-Level, begrenzt 1..25)` mal Rang
  (Boss 5, Elite 2, sonst 1; ein Elite-Boss zählt 5) mal Level-Faktor, geteilt
  durch die Empfänger, kaufmännisch gerundet, mindestens 1 bei Faktor über 0;
  danach mal `1 + ExperienceBonus/100` des Empfängers.
- Level-Faktor mit `d = NPC-Level − Spieler-Level`: `d ≤ −10` → 0; `d < 0` →
  `max(0,1, 1 + 0,1 * d)`; `d ≥ 0` → `min(1,5, 1 + 0,1 * d)`.
- Empfänger: lebende Beteiligte im Umkreis von 40 Zellen; ist die Liste leer,
  der Killer.
- Aufstieg, solange Erfahrung ≥ `exp(Level)`: abziehen, Level + 1, 5 Stat-Punkte,
  1 Skill-Punkt, 1 Talentpunkt; danach neue Grundwerte, volles Leben und Mana (nicht bei Toten),
  „Level N“ für alle, „+N XP“ für den Owner. Auf Stufe 25 bleibt die Erfahrung 0.
- Stat-Punkt: +1 auf einen der sechs Hauptwerte (`spendable_stats`); was ein
  Punkt bewirkt, steht in [Kampf](COMBAT.md).
- Lernen: 1 Skill-Punkt, Spell mit `abilities_tab == 1`, ausführbar, noch
  unbekannt → Rang 1. Klassen gibt es nicht: jeder Charakter kann jede
  Fähigkeit lernen. Ein Talent (`abilities_tab == 2` und `passive`) kostet
  stattdessen 1 Talentpunkt (`SpellLearnRules.PoolOf`).
- Rang erhöhen: 1 Punkt desselben Topfs, Spell mit `can_level_up`, neuer Rang ≤
  höchster Rang des Spells (`max_rank`, sonst `max_spell_rank` 10) und ≤ Level.
  Der Rang ist `splvl` in den Formeln und treibt die Rang-Schritte (siehe
  [Kampf](COMBAT.md)).
- Bekannt ab Start: 81, 82, 245 Sleep, 273 Pick Lock, jeweils Rang 1; weitere
  Fähigkeiten erst durch die drei Start-Skill-Punkte. Ein Cast eines unbekannten Spells wird abgelehnt
  („You have not learned that ability.“); NPCs und serverinterne Casts sind nicht
  betroffen.
- Regeneration: [Kampf](COMBAT.md).

HUD: Erfahrungsbalken in der Action-Bar mit Hinweis auf offene Punkte, Rang-Titel
im Spielerrahmen (auf Stufe 1 leer; Tooltip und Charakterfenster zeigen
„Sergeant — Level 5“), „+“-Knöpfe an den sechs Hauptwerten im Charakterfenster
(C), „Learn“ und Rang-„+“ im Spellbook (P), Banner beim Aufstieg. Das
Charakterfenster listet die Stats in den Blöcken Offense, Defense, Resources und
Utility mit vollen Namen in einer scrollbaren Spalte; Namen und Gruppen kommen
aus dem `StatCatalog`. Knöpfe sind nur aktiv, wenn die
Prüfung (`CheckSpendStatPoint`, `CheckLearnSpell`, `CheckRaiseSpellRank`) Ok
liefert. Layoutzahlen stehen in `interface/hud_config.json`,
`character_config.json` und `spellbook_config.json`. Das Spellbook hat die
Abschnitte Abilities, Talents und General, zeigt beide Punktetöpfe („Skill
points: 3   Talent points: 2“) und nennt im Tooltip den Topf, der zahlt; der
Hinweis am Erfahrungsbalken zählt Skill- und Talentpunkte zusammen.

## Talente Und Instant-Fähigkeiten

Alle Einträge stehen im Overlay
[spells/_templates_riftstorm.json](../Assets/StreamingAssets/spells/_templates_riftstorm.json):
Fähigkeiten 1001..1033, Talente 1100..1145, von Procs gewirkte Spells 1106,
1107 und 1150..1164. Talente sind passiv (siehe [Kampf](COMBAT.md)). Stand
2026-12-03; die Zahlen sind geschätzt und ungespielt.

Stat-Talente (Wert je Rang; flache Anteile mit einem Hauptwert wachsen mit der
Ausrüstung, Prozent-Anteile mit dem ganzen Wert):

| Talent | Ränge | Je Rang |
|---|---|---|
| 1100 Toughness | 5 | maximales Leben +2 % |
| 1101 Might, 1102 Arcane Mind, 1108 Marksman | 10 | Attack, Spell bzw. Ranged Power +2 und +2 % |
| 1125 Healing Hands | 10 | Healing Power +3 und +2 % |
| 1109 Precision | 5 | Crit-Chance +1 % (Nahkampf, Fernkampf, Zauber) |
| 1110 Deadly Force | 10 | Crit-Schaden +5 % |
| 1127 Accuracy | 5 | Trefferchance +1 % |
| 1128 Elemental Focus, 1129 Brutality | 15 | magischer bzw. physischer Schaden +1 % |
| 1111 Iron Skin | 10 | Rüstung +4 % |
| 1130 Thick Skin | 10 | erlittener Schaden −1 % |
| 1112 Elemental Ward | 10 | All Resistances +3 + CRG/10 |
| 1122 Evasion, 1123 Deflection, 1124 Shield Mastery | 5 | Dodge +1 %, Parry +1 %, Block +2 % |
| 1117 Thorns | 10 | Thorns +1 + FRT/5 |
| 1126 Vitality | 5 | Regeneration +1 + FRT/10 |
| 1119 Deep Reserves | 5 | maximales Mana +3 %, Meditate +1 + WIL/10 |
| 1113 Quick Hands, 1114 Quick Mind | 5 | Angriffs- bzw. Zaubertempo +2 % |
| 1115 Alacrity | 10 | Cooldown-Reduktion +1 % (Kappung 40 %) |
| 1116 Vampirism | 5 | Life Steal +1 % |
| 1118 Fleet Feet | 3 | Lauftempo +2 % |
| 1120 Treasure Hunter | 5 | Magic Find +5 %, Gold Find +10 % |
| 1121 Quick Learner | 5 | Kill-Erfahrung +2 % |

Proc-Talente (Chance von Rang 1 bis zum höchsten Rang; der gewirkte Spell
rechnet mit dem Talent-Rang und dem genannten Wert des Trägers):

| Talent | Ränge | Ereignis | Chance | Innere Abklingzeit | Wirkung |
|---|---|---|---|---|---|
| 1103 Chain Lightning Strikes | 5 | Nahkampfschaden | 6..14 % | 3 s | Shock (1005) auf das Ziel |
| 1143 Deep Wounds | 10 | Nahkampfschaden | 13..40 % | 6 s | Blutung über 8 s; Attack Power |
| 1144 Concussive Blows | 3 | Nahkampfschaden | 3..5 % | 15 s | Stun 1,0..1,4 s |
| 1142 Thunder Shot | 5 | Fernkampfschaden | 8..16 % | 3 s | Holy-Schaden; Ranged Power |
| 1140 Clearcasting | 5 | Zauberschaden | 7..15 % | 3 s | Mana zurück; Willpower |
| 1141 Arcane Echo | 15 | Zauberschaden | 5..19 % | 2,5 s, −2 % je Rang | Shadow-Schaden; Spell Power |
| 1131 Combustion | 5 | Crit ausgeteilt | 15..35 % | 4 s, −10 % je Rang | Feuer-DoT über 6 s; Spell Power |
| 1105 Bloodthirst | 5 | Kill | 40..100 % | – | Nahkampftempo +20 % für 6 s |
| 1132 Corpse Explosion | 5 | Kill | 30..70 % | 1 s | Feuerschaden um die Leiche, Radius 3 Zellen +10 % je Rang; Spell und Attack Power |
| 1133 Soul Harvest | 5 | Kill | 100 % | – | 2 + Rang % Leben und Mana |
| 1104 Frost Armor | 5 | Schaden erlitten | 15..35 % | 2 s | Angreifer −30 % Lauftempo für 3 s |
| 1134 Frost Nova | 5 | Schaden erlitten | 5..13 % | 12 s, −5 % je Rang | Frostschaden und Root 1,8..3 s um den Träger; Spell Power |
| 1135 Stone Skin | 10 | Schaden erlitten | 12..30 % | 10 s, −3 % je Rang | Rüstung +15..60 % für 6 s |
| 1139 Second Wind | 5 | Crit erlitten | 100 % | 20 s, −5 % je Rang | Heilung über 6 s; Fortitude |
| 1136 Retaliation | 5 | geblockt | 40..80 % | 1,5 s | physischer Schaden am Angreifer; Strength, Fortitude, Attack Power |
| 1137 Riposte | 5 | pariert | 100 % | 6 s, −8 % je Rang | physischer Schaden +8..20 % für 5 s |
| 1138 Fleet Footed | 3 | ausgewichen | 100 % | 8 s | Lauftempo +20..30 % für 4 s |
| 1145 Guardian Light | 5 | geheilt | 20..40 % | 6 s | Absorb-Schild 8 s auf dem Geheilten; Healing Power |

Instant-Fähigkeiten (Zauberzeit 0, lernbar mit Skill-Punkten):

| Fähigkeit | Ränge | Cooldown | Wirkung | Eigene Rang-Schritte |
|---|---|---|---|---|
| 1024 Fire Blast | 10 | 8 s | Feuerschaden auf ein Ziel | Cooldown −4 % |
| 1025 Frost Lance | 10 | 6 s | Skillshot, Frostschaden, −30 % Lauftempo 3 s | Reichweite +3 % |
| 1026 Mind Spike | 15 | 5 s | Shadow-Schaden auf ein Ziel | Mana +4 %, Cooldown −3 % |
| 1027 Holy Nova | 10 | 12 s | Holy-Schaden um den Caster und Selbstheilung | Radius +4 % |
| 1028 Flash Heal | 10 | 8 s | Heilung eines Verbündeten | Cooldown −4 % |
| 1029 Pommel Strike | 10 | 10 s | 80 % Nahkampf-Waffenschaden, unterbricht den Cast | Cooldown −3 % |
| 1030 Quick Shot | 10 | 4 s | 90 % Fernkampf-Waffenschaden | – |
| 1031 Whirlwind | 10 | 8 s | 70 % Nahkampf-Waffenschaden an allen Gegnern in 3 Zellen | Radius +3 % |
| 1032 Glacial Ring | 10 | 20 s | Frostschaden und Root für bis zu 5 Gegner um den Caster | +1 Ziel je 2 Ränge |
| 1033 Spark | 5 | 3 s | Skillshot, Holy-Schaden | Cooldown −8 %, Mana +10 % |

Dazu gelten die Vorgaben aus `rank_scaling`, wo die Tabelle nichts Eigenes nennt.
Der exportierte Spell 29 heißt „Fireball(instant)“, hat in den Daten aber 1,5 s
Zauberzeit; „instant“ meint dort den Skillshot ohne Zielauswahl.

## Datendateien Der Progression

Unter `Assets/StreamingAssets/progression`, geladen von
[ProgressionLoader](../Assets/Scripts/Runtime/Gameplay/Progression/ProgressionLoader.cs)
vor der ersten Szene; Schlüssel mit `_` sind Kommentare. Fehlen die Level,
bleiben die Prefab-Werte und nichts wird gesperrt (Warnung im Log). Fehlt
`character.json`, gelten dieselben Werte aus dem Code (`CharacterStart.Default`);
eine defekte Datei oder ein ungültiger Wert meldet zusätzlich eine Warnung.

| Datei | Format |
|---|---|
| [levels.json](../Assets/StreamingAssets/progression/levels.json) | `{ "levels": [ { level, exp, kill_exp, title, vitals_factor } ] }`, 25 Zeilen in Reihenfolge 1..N |
| [character.json](../Assets/StreamingAssets/progression/character.json) | `{ health_per_level, mana_per_level, stats{strength, agility, willpower, intelligence, courage, fortitude}, starting_stat_points, starting_skill_points, starting_spells[], starting_items[{item, count}] }` |
| [rules.json](../Assets/StreamingAssets/progression/rules.json) | oberste Ebene: `stat_points_per_level` 5, `skill_points_per_level` 1, `talent_points_per_level` 1, `starting_talent_points` 0, `max_spell_rank` 10 (Vorgabe für Spells ohne `max_rank`), `spendable_stats` (sechs Namen), `always_known_spells`; Gruppen `rank_scaling` (siehe [Kampf](COMBAT.md)), `experience` und `regeneration` |
| [appearance.json](../Assets/StreamingAssets/progression/appearance.json) | `{ "genders": [ { name, atlas_folder, texture_folder, heads: [ { atlas, name } ] } ] }`; Geschlecht und Kopf reisen als Index |

`experience`: `grey_level_difference` 10, `penalty_per_level_below` 0,1,
`min_multiplier` 0,1, `bonus_per_level_above` 0,1, `max_bonus_multiplier` 1,5,
`elite_multiplier` 2, `boss_multiplier` 5, `share_range_cells` 40.
`regeneration`: `tick_seconds` 5, `in_combat_health_stat_divisor` 10,
`in_combat_mana_stat_divisor` 10, `out_of_combat_health_percent` 5,
`out_of_combat_mana_percent` 5, `out_of_combat_stat_divisor` 2,
`npc_in_combat_mana_percent` 5.

### Grenzen, Die Daten Sind

Im Code steht keine Levelgrenze. Die Höchststufe ist die Zeilenzahl von
`levels.json`; das Level wird als Byte repliziert, die Tabelle deshalb nach 255
Zeilen mit einer Warnung abgeschnitten. NPC-Level über der Tabelle nutzen für
die Kill-Erfahrung die letzte Zeile. Wer über Stufe 25 hinaus will, muss mehr
als `levels.json` erweitern:

| Datei | Endet heute bei |
|---|---|
| `progression/levels.json` | 25 Zeilen (exp, kill_exp, Titel, vitals_factor) |
| `items/_templates.json`, `_templates_handauthored.json` | `required_level` 1..25, `item_level` 0..25 |
| `items/_affixes.json`, `_affixes_riftstorm.json` | Level-Bänder bis 25; ein Item darüber würfelt aus dem obersten Band |
| `items/_material_chance_armor.json`, `_material_chance_weapon.json` | eine Gewichtszeile je Level 1..25 |
| `items/_drop_rules.json` | `gear.max_item_level` 25: Ausrüstungs-Drops begrenzen das NPC-Level darauf |

NPC-Templates reichen schon bis Level 30; ihre Kill-Erfahrung nutzt Zeile 25,
ihre Ausrüstungs-Drops sind Level 25. Keine Levelgrenze, aber zwei Kappungen:
der Rang eines Spells ist höchstens 100 (technische Obergrenze), und die
exportierten Spell-Formeln sind nur bis Rang 10 sinnvoll (siehe
[Kampf](COMBAT.md)).

## Zugriffsstufen Und Befehle

Vier Stufen ([GmLevel](../Assets/Scripts/Runtime/Gameplay/Access/GmLevel.cs)):
0 Player, 1 Moderator, 2 GameMaster, 3 Administrator. Die Stufe eines Charakters
vergibt der Server beim Spawn nach dem Namen und repliziert sie nur dem Owner
(`PlayerIdentity.AccessLevel`). Die frühere Prüfung „nur im Editor oder
Development-Build“ gibt es nicht mehr.

`gm.json` liegt nur auf dem Server, nicht in StreamingAssets:
`{ "default_level": 0, "characters": { "Name": 0..3 } }`; Schlüssel mit `_`
werden übergangen, Namen ohne Groß-/Kleinschreibung. Gesucht wird beim ersten
Gebrauch im Serverprozess (erster Spieler-Spawn) im Arbeitsverzeichnis, sonst in
`Application.persistentDataPath`; eine Änderung braucht einen Neustart des
Servers.

| Zustand | Ergebnis |
|---|---|
| keine Datei, Editor oder Development-Build | jeder Charakter Stufe 3 |
| keine Datei, Release-Build | jeder Charakter Stufe 0 |
| defektes JSON | niemand bekommt eine Stufe, Warnung |
| ungültiger Eintrag | übersprungen, Warnung; fehlendes `default_level` = 0 |

Befehle stehen in einer Registry (`ConsoleActiveState.Registry`); `/help` wird
daraus erzeugt und zeigt nur, was die eigene Stufe darf. Die Mindeststufe eines
Befehls ist `CommandAccessRules.MinimumLevel(name)`; ein dort nicht genannter
Befehl braucht Stufe 0.

| Befehl | Argumente | Mindeststufe | Wirkung |
|---|---|---|---|
| `/help` | `[command]` | 0 | erlaubte Befehle auflisten oder einen erklären |
| `/1`, `/2` | `[message]` | 0 | World- bzw. Regionskanal wählen, mit Text sofort senden |
| `/inventory` | – | 0 | Inventar mit Slot-Nummern auflisten |
| `/equip` | `<inventory slot>` | 0 | Item anlegen (derselbe RPC wie das Ziehen) |
| `/unequip` | `<slot>` | 0 | angelegtes Item ins Inventar legen |
| `/give` | `<entry or model> [count]` | 2 | Item ins eigene Inventar |
| `/weapon` | `<id>` | 2 | Waffe des Waffenkatalogs ohne Item führen |
| `/offhand` | `<id or none>` | 2 | Nebenhand des Katalogs ohne Item halten |
| `/level` | `<level>` | 2 | eigenes Level setzen |
| `/xp` | `<amount>` | 2 | Erfahrung geben |
| `/learn` | `<all or spell entry>` | 2 | eine Fähigkeit oder alle lernbaren ohne Kosten lernen; `<entry>` lehrt jeden vorhandenen Spell |
| `/points` | `<amount>` | 2 | Stat- und Skill-Punkte geben |

Die Stufen 1 und 3 haben noch keinen eigenen Befehl. Der Server prüft mit
`PlayerIdentity.ServerAuthorize(commandName)` am Anfang der RPCs für die
Progression-Befehle, `/give`, `/weapon` und `/offhand`; die Ablehnung geht an die
Konsole des Owners: „You do not have permission to use that command.“ Die
Konsole lehnt mit demselben Text schon vorher ab.

Eine Namensliste ist nur so vertrauenswürdig wie der Name: es gibt keine Konten,
und Namen sind nur unter verbundenen Spielern eindeutig. Wer sich zuerst mit
einem gelisteten Namen verbindet, bekommt dessen Stufe. Ein erreichbarer
Development-Server braucht eine `gm.json` mit `"default_level": 0`.

Einen neuen Befehl legt man als `IConsoleCommand` (`Name`, `Usage`,
`Description`, `MinimumLevel`, `Execute`) an und registriert ihn in
`BuiltInConsoleCommands.RegisterAll`; für einen Befehl mit Server-Wirkung kommen
die Zeile in `CommandAccessRules` und der `ServerAuthorize`-Aufruf im RPC hinzu.

## Items

- `ItemFactory` erzeugt Instanzen für Drops, `/give` und Startgegenstände. Eine
  Instanz trägt Template, Qualität und bis zu sechs Affixe; Grundwerte werden
  nicht gespeichert, sondern aus Template und Regeln abgeleitet.
- Anlegen: Level („Requires level N.“), und der Kampf muss
  das Modell kennen (Haupthand und Fernkampf in `combat/weapons.json`, Nebenhand
  in `combat/offhand_items.json` und kein Zweihänder), sonst „You cannot equip
  that.“ Ein Zweihänder verlangt Platz für Nebenhand und Fernkampfwaffe.
  `required_class` wird gelesen, aber von keiner Regel benutzt; die 80 Folianten,
  die es tragen, kann jeder ab ihrem Level benutzen.
- Benutzen: Item mit `spell_1`, Level erfüllt, dann der normale Cast (Prüfungen,
  Cooldown, Zauberzeit) ohne die Gelernt-Sperre; ein Stück wird verbraucht, wenn
  der Spell gewirkt hat.
- Inventar stapelt nach identischer Instanz, nicht nur nach Template.
- Gold: `PlayerWallet`, höchstens 999 999 999. Händler gibt es nicht.

Die beiden Regeldateien lädt
[ItemRulesLoader](../Assets/Scripts/Runtime/Game/Items/ItemRulesLoader.cs) vor
der ersten Szene; ihre Vorgaben stehen gleichlautend im Code.

### Qualitätsstufen Und Affixe

[items/_rarity.json](../Assets/StreamingAssets/items/_rarity.json), Gruppen
`quality_1` bis `quality_6` mit `name`, `min_affixes`, `max_affixes`,
`max_prefixes`, `max_suffixes`:

| Qualität | Name | Affixe | höchstens Präfixe / Suffixe |
|---|---|---|---|
| 1 | Junk | 0 | 0 / 0 |
| 2 | Normal | 0 | 0 / 0 |
| 3 | Magic | 1 bis 2 | 1 / 1 |
| 4 | Rare | 3 bis 4 | 3 / 3 |
| 5 | Epic | 4 bis 5 | 3 / 3 |
| 6 | Legendary | 6 | 3 / 3 |

- Eine Instanz hat sechs Affix-Plätze: 0..2 Präfixe, 3..5 Suffixe; das ist die
  feste Obergrenze im Code. Eine ungültige Stufe (min über max, max über
  Präfixe + Suffixe) behält mit einer Warnung die Vorgabe.
- Wurf ([ItemRoller](../Assets/Scripts/Runtime/Game/Items/ItemRoller.cs),
  [AffixPool](../Assets/Scripts/Runtime/Game/Items/AffixPool.cs)): Anzahl
  gleichverteilt in min..max, Präfix-Anteil gleichverteilt innerhalb der Grenzen.
  Je Platz zuerst eine Familie (erster Stat des Affixes) unter den Familien der
  Art, die das Item noch nicht trägt, dann ein Affix der Familie, Score 0..100.
  Dadurch hat jeder Stat dieselbe Chance, und kein Stat kommt zweimal vor. Nur
  anlegbare Items würfeln.
- Band = Item-Level, in die Level der Affix-Tabelle (1..25) geklemmt. Der
  gewürfelte Wert ist 50 bis 100 % des Tabellenwerts.
- Name: „<bestes Präfix> <Grundname> of [the] <bestes Suffix>“ (höchster Score),
  z. B. „Quick Longsword of the Leech“. Die Qualitätsbezeichnung im Tooltip kommt
  aus der Datei (Normal und Magic statt früher Common und Uncommon).
- Netzformat der Instanz (Version 2): eine Platz-Maske und nur belegte Affixe;
  16 Bytes ohne Affix, 46 mit sechs. Server und Client müssen zusammen neu
  gebaut werden.

Affix-Tabellen: der Export
`items/_affixes.json` (7145 Einträge, fünf Bänder, Stats 1..35) bleibt
unverändert. [items/_affixes_riftstorm.json](../Assets/StreamingAssets/items/_affixes_riftstorm.json)
ergänzt 80 Einträge derselben Form für 20 Stats in vier Bändern (1–5, 6–13,
14–19, 20–25): Fortitude (41) und die Stats 42..62 (48 und 49 sind nicht
vergeben). Eintrag = `100000 + Stat-Id * 10 + Band`; Einträge ab 100000 sind
für Riftstorm reserviert und werden nach Schlüssel ergänzt oder ersetzt
([AffixCatalogLoader](../Assets/Scripts/Runtime/Game/Items/AffixCatalogLoader.cs)).

| Stat | Art | Tabellenwert Band 1 → 4 |
|---|---|---|
| Attack, Ranged, Spell Power (42..44), Thorns (55) | Präfix | 4 → 5,5 |
| Healing Power (45) | Präfix | 6 → 8,25 |
| Attack Speed, Cast Speed % (50, 51) | Präfix | 4 → 12 |
| Movement Speed % (56) | Präfix | 3 → 6 |
| Max Health, Max Mana % (61, 62) | Präfix | 2 → 5 |
| Critical Damage, Magic Find % (46, 57) | Suffix | 6 → 16 |
| Hit Chance, Experience % (47, 59) | Suffix | 2 → 5 |
| Cooldown Reduction % (52) | Suffix | 4 → 8 |
| Life Steal, Mana Steal % (53, 54) | Suffix | 2 → 3,2 |
| Gold Find % (58) | Suffix | 8 → 20 |
| All Resistances (60), Fortitude (41) | Suffix | 2 → 2,75 |

Die Datei wird erzeugt, nicht von Hand gepflegt:
`.venv\Scripts\python.exe Tools\Scripts\item_tools\generate_riftstorm_affixes.py`
([Skript](../Tools/Scripts/item_tools/generate_riftstorm_affixes.py); `--check`
vergleicht nur). Das Skript bricht ab bei einem Namen, den der Export schon
benutzt, bei doppelten Einträgen und bei einem Wert, dessen kleinster Wurf 0
ergäbe. Die Affix-Daten kennen keine Slot-Bindung: Lauftempo kann auf jedem
Teil stehen.

### Grundwerte Nach Item-Level

[items/_base_stats.json](../Assets/StreamingAssets/items/_base_stats.json),
Regeln in [ItemBaseStatRules](../Assets/Scripts/Runtime/Game/Items/ItemBaseStatRules.cs):

| Gruppe | Werte |
|---|---|
| weapons | `damage_growth_per_level` 0,12 |
| armor | `armor_growth_per_level` 0,12, `unlisted_model_armor` 3 |
| quality_factor | Qualität 1..6: 0,8 / 1,0 / 1,1 / 1,2 / 1,3 / 1,45 |
| armor_slot_weight | chest 1,0, legs 0,8, head 0,6, hands 0,5, feet 0,5, shield 1,0 |

- Item-Level = `item_level`, wenn über 0, sonst `required_level`, sonst 1.
- Waffenschaden = `Modell-Grundschaden * (1 + 0,12 * (Level - 1)) *
  Qualitätsfaktor`, gerundet, mindestens 1; das Intervall bleibt das des Modells.
- Rüstung = `Modell-Rüstung * Slot-Gewicht * (1 + 0,12 * (Level - 1)) *
  Qualitätsfaktor`, gerundet, mindestens 1; Kette, Gürtel und Ring 0.
  Modell-Rüstung aus `combat/equipment.json`
  ([ArmorModelCatalog](../Assets/Scripts/Runtime/Gameplay/Combat/ArmorModelCatalog.cs));
  Modelle, die dort fehlen, und Teile ohne Modell nutzen `unlisted_model_armor`.
- Schild: Modell-Rüstung der Brustteile mit demselben `armor_type`, Gewicht
  `shield`; die Block-Chance bleibt in `offhand_items.json`.
- Wirkung: Rüstung zählt als ArmorValue der Ausrüstung; der Waffenschaden gilt,
  wenn das Modell des angelegten Items das geführte ist. Tooltip: „Damage N
  (1.50s)  X DPS“ bzw. „Armor N“ als erste Zeile.

| Beispiel | Level 1 | Level 10 | Level 25 |
|---|---|---|---|
| Langschwert (Modell 9), Normal / Legendary | 9 / 13 | 19 / 27 | 35 / 51 |
| Platten-Brustteil (Modell 8), Normal / Legendary | 8 / 12 | 17 / 24 | 31 / 45 |

Was die Rüstung eines ganzen Sets mindert, steht in [Kampf](COMBAT.md).

### Nebenhand

Alle 127 Templates mit `equip_type` 10 sind Schilde (Modelle buckler,
iron_buckler, shield). Kugeln, Folianten, Köcher oder Fackeln für die Nebenhand
gibt es in den Daten nicht; `OffhandType` kennt Torch, Quiver und Orb ohne
Eintrag.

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
Templates würfelt mit eigener Chance und Anzahl. Riftstorm-Zeilen stehen in
`items/_loot_riftstorm.json` (Schlüssel ab 100000) und kommen hinzu; sie
ersetzen keine exportierte Zeile. Stand 2026-12-03 sind das vier Zeilen für die
beiden Schlüssel, die der Export nirgends fallen lässt:

| Schlüssel | Öffnet | Selten | Vom Boss |
|---|---|---|---|
| 1134 Undercourse Key | dilapidated_sewers | 3 % von Zhendale Brute, Archer, Elite (fanadin, Stufe 25, `lootId` 35) | 25 % von Sarloch the Betrayer (fort_nasu, `lootId` 33) |
| 1139 Demiplane Key | wizards_tower_2 | 2 % von Adult Wyrm (fanadin, Stufe 30, `lootId` 60) | 15 % von Lord Zargan (fort_amir, `lootId` 36) |

`loot_*_chance` des Templates
gibt je einen Zusatzwurf für Qualität 3 bis 6. Der Schmuck-Anteil ist eine
Riftstorm-Ergänzung, weil Ringe, Ketten und Gürtel sonst nie fielen.

MagicFind und GoldFind zählen vom Spieler, für den die Drops reserviert sind
(der Killer, sonst der erste Beteiligte): das Gewicht einer Qualität `q ≥ 3`
wird mit `1 + MagicFind/100 * (q - 2) / 4` multipliziert (Teiler in
`combat/formulas.json`, Gruppe `stats`), Gold mit `1 + GoldFind/100`, gerundet.
Die festen Qualitätswürfe der NPC-Templates ändert MagicFind nicht.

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

Größe ([items/_inventory.json](../Assets/StreamingAssets/items/_inventory.json),
`InventorySettings`): ein Rucksack mit 20 Plätzen und vier Taschenplätze; jede
angelegte Tasche (Item-Template mit `bag_slots`, höchstens 24 gezählt) hängt ihre
Plätze an die eine Slot-Liste an. Sechs Taschen liegen im Item-Overlay
(100001..100006: 6, 8, 10, 12, 16 und 20 Plätze). Anlegen, Tauschen und Ablegen
entscheidet der Server ganz oder gar nicht
([PlayerBags](../Assets/Scripts/Runtime/Game/Items/PlayerBags.cs), `BagRules`);
ohne freien Taschenplatz kommt „All bag slots are in use.“. Ein Hardcore-Tod
nimmt auch die Taschen ([Kampf](COMBAT.md)).

| Mausaktion | Ergebnis |
|---|---|
| Druck auf ein HUD-Element | wirkt nie in der Welt (siehe [Architektur](ARCHITECTURE.md)) |
| Inventar: Linksklick | anlegen (nur anlegbare Items) |
| Inventar: Rechtsklick | benutzen (Items mit `spell_1`) |
| Inventar: auf anderen Slot ziehen | verschieben, Stapel vereinen (Rest bleibt), tauschen |
| Inventar: auf passenden Ausrüstungs-Slot ziehen | anlegen; falscher Slot → „You cannot equip that.“ |
| Inventar: außerhalb jedes HUD-Elements loslassen | Stapel ablegen; mit Shift ein Stück |
| Inventar: auf einen Action-Bar-Slot ziehen | Slot hält das Item-Template, der Stapel bleibt im Inventar; ohne `spell_1` „You cannot use that.“ ([Architektur](ARCHITECTURE.md)) |
| Charakterfenster: Linksklick | ablegen in den ersten freien Slot |
| Charakterfenster: auf leeren Inventar-Slot ziehen | ablegen dorthin; auf ein Item desselben Slots → tauschen |

Der Tooltip nennt Name mit Affixen in der Qualitätsfarbe, Qualität, Slot,
Item-Level, Grundwert (Schaden oder Rüstung), Stats, jeden Affix-Bonus (Prozent-
Stats mit Prozentzeichen; Namen aus dem `StatCatalog`), Anforderungen (rot, wenn
nicht erfüllt), „Use:“, Stapel, Verkaufswert. Slots tragen einen Rand in der
Qualitätsfarbe.

Rüstung auf der Figur
([PlayerArmorVisuals](../Assets/Scripts/Runtime/Game/Combat/PlayerArmorVisuals.cs)):
Chest, Legs, Boots, Hands und Helm tauschen die Körper-Layer für alle Beobachter;
ein leerer Slot oder ein unbekanntes Modell stellt den Standard-Layer wieder her.
128 Rüstungs-Templates (125 Helme) haben kein Modell und ändern nichts.

## Interaktion Und Händler

Stand 2026-12-03; durch Tests und einen Aufbau des Fensters im Editor geprüft,
nicht gespielt.

- Interagieren: Taste F (`world.interact`) oder Linksklick auf einen Händler
  innerhalb von 4 Zellen; über Händlern und Boden-Loot zeigt der Mauszeiger den
  Interact-Cursor (`interface/cursor_interact`, eine eingefärbte Kopie des
  Standard-Cursors als Platzhalter). F ohne Ziel nimmt den nächsten Händler oder
  Loot in Reichweite.
- Daten: `npc/_vendor_static.json` (178 Zeilen, feste Ware je NPC) und
  `npc/_vendor_random.json` (507 Zeilen, gewürfelte Ausrüstung je NPC) sind die
  unveränderten Originaltabellen; Riftstorm-Zeilen stehen in
  `_vendor_static_riftstorm.json` und `_vendor_random_riftstorm.json`. Alle 24
  Händler des Originals stehen auf der Startkarte; dazu verkauft Aedis (105)
  Tränke, Rationen und die sechs Taschen, Vivien (188) die 80
  Fähigkeits- und 25 Attribut-Schriftrollen und Jipples (337, Traveling
  Merchant) die Schlüssel 1134 für 20155 Gold und 1139 für 30000 Gold.
- Gewürfelte Ware: je Zeile ein Item aus der normalen Item-Erzeugung (Qualität
  aus den Chancen der Zeile, Affixe nach `items/_rarity.json`), höchstens 24
  Plätze je Händler, für alle Spieler gleich, alle 600 s neu; ein gekauftes
  Stück bleibt bis dahin weg. Feste Ware ist unbegrenzt.
- Preise ([npc/_vendor_rules.json](../Assets/StreamingAssets/npc/_vendor_rules.json),
  `VendorPrices`): Wert = `sell_price` des Items mal `1 + 10 % je Affix`; der
  Händler zahlt den Wert und verlangt Wert mal `buy_cost_ratio` des Items,
  sonst mal 4. Items ohne Wert lassen sich nicht verkaufen. Eine feste
  Riftstorm-Zeile kann mit `price` einen eigenen Stückpreis nennen; er gilt nur
  für den Kauf bei diesem Händler und ist für Items gedacht, denen der Export
  keinen `sell_price` gibt (1139 kostete sonst 1 Gold).
- Fenster: Abschnitte Goods, Rolled items, Buy back; Klick kauft ein Stück,
  Shift+Klick fünf einer stapelbaren Ware. Solange es offen ist, verkauft ein
  Rechtsklick (oder Ziehen auf das Fenster) den Stapel aus dem Inventar; der
  Rückkauf merkt sich die letzten 12 Verkäufe bis zum Ausloggen. Der Server
  prüft Händler, Abstand, Ware, Gold und Platz (`PlayerVendor`,
  `VendorTrade`).

## Nachweis

Später Abend des 2026-12-03 (Schlüssel 1134 und 1139 über Händler und Drops,
Zeilenpreis, Loot-Overlay, `RIFTSTORM_AUTH_URL`): 2322 EditMode-Tests, 2320
bestanden, 0 schlugen fehl, 2 bewusst übersprungene Live-Tests. Neu:
`DungeonKeyDataTests` (Ware und Preise von Jipples, Chancen an den vier
NPC-Templates, Form des Loot-Overlays), je ein Fall für den Zeilenpreis in
`VendorTradeTests` und `VendorStockTests`, drei Tests für `ServerAuthUrl`. Kein
Schlüssel wurde im Spiel gekauft, gefunden oder an einem Portal benutzt.

Beim Lauf davor am 2026-12-03 abends liefen 2311 EditMode-Tests: 2309
bestanden, 0 schlugen fehl, 2 sind bewusst übersprungene Live-Tests; dazu
bestehen die 166 Tests des Konto-Dienstes (pytest). Neu am Nachmittag: Händler
(`VendorStockTests`, `VendorTradeTests`, `VendorDataTests`, `VendorWindowTests`,
`InteractionTests`), Speicherstand (`CharacterSnapshotCodecTests`,
`SnapshotProgressTests`, `SnapshotInventoryTests`), Konten (Einstellungen,
Payload, Freigabe, Sitzungen, Speicher-Warteschlange, Login-Ablauf),
`SocialTests`. Live geprüft, ohne Play Mode: der echte Client gegen den
laufenden Dienst (anlegen, einloggen, Charakter anlegen, beitreten, speichern,
verlassen, erneut beitreten mit demselben Stand). Nie gelaufen: ein Spieler,
der sich im Spiel einloggt, spielt, ausloggt und seinen Stand wiederfindet; der
Händler im Spiel; das Social-Fenster mit zwei Clients.

Stand am Vormittag des 2026-12-03 (1681 Tests): `TalentContentTests` prüft jedes ausgelieferte
Talent (lernbar mit Talentpunkten, Icon, Tooltip ohne offene Tokens auf Rang 1
und dem höchsten Rang, jeder Slot wächst mit dem Rang, der gewirkte Spell wird
für die Einheit des Ereignisses angenommen) und jeden gewirkten Spell (nicht
lernbar, von einem Talent benutzt, Beträge wachsen mit den Stats des Casters);
`PowerSpellDataTests` deckt die Fähigkeiten 1001..1033 ab;
`SpellbookSectionsTests` die Abschnitte und die Kostenzeile. Talente,
Instant-Fähigkeiten und die Spellbook-Änderungen liefen in keinem Spiel. Taschen
und Fensterrahmen aus der Nacht davor hat der Projektinhaber selbst gespielt;
gemessen wurde nichts.

Stand 2026-12-02: es bestanden 1209 EditMode-Tests, 0 schlugen fehl. Zahlen aus den Arbeitsberichten des Tages (die
Tests mit Klassen wurden am Abend auf einen festen Test-Charakter umgestellt):

| Thema | Tests |
|---|---|
| Progression: Dateien, Kill-Erfahrung, Aufstieg, Punkte, Lernen, Regeneration | `ProgressionTests`, `ProgressionDataTests` (zusammen 35) |
| HUD-Texte der Progression | `ProgressionHudTextTests` (14) |
| Drop-Würfe, ausgelieferte Tabellen, Seed-Determinismus | `LootRollerTests` (25) |
| Affixe, Reservierung, Aufheben, Stapeln, Gold, Anlege-Regeln, Startgegenstände | `ItemRulesTests` (26) |
| Loot-Sprites je Template (alle 17179), Etiketten, Farben | `GroundLootViewTests` (81 Fälle) |
| Tooltip, Verschieben, Slot-Regeln, Rüstungs-Modelle in beiden Körpern, HUD-Sperre | `InventoryUiTests` (45) |
| Namensregeln, Payload, eindeutige Namen, Startausrüstung und Start-Bar | `StartFlowTests`, `ConnectionHandshakeTests` |
| Klassenloser Start: ausgelieferte `character.json` gegen den Item-Katalog, sechs Hauptwerte | `ClasslessCharacterTests` (11) |
| Zugriffsstufen: `gm.json`, Mindeststufen, `/help` | `GmAccessTests` (20) |
| Qualitätsstufen, Affix-Wurf (300 Seeds je Qualität), Grundwerte, Overlay, alle 127 Schilde, Netzformat | `ItemModifierTests` (34 Fälle), `ItemInstanceWireTests` (4) |

Im Editor ohne Play Mode zusätzlich: die Loader lesen die ausgelieferten Dateien
ohne Warnung; PlayerCharacter.prefab hat keine fehlenden Skripte, die
gespeicherte Szene 818 unterschiedliche In-Scene-Ids (817 NPCs und GroundLoot);
die Visual Trees von Erfahrungsbalken, Charakterfenster und Spellbook wurden mit
eingesetzten Testdaten gebaut; der Connect-Screen lädt mit allen abgefragten
Elementen.

Spieltest am 2026-12-02 im Editor über Abfragen des Spielzustands (Einzelheiten
im [Projektstatus](PROJECT_STATUS.md)), noch mit Klassen: als Client gegen den
Server im zweiten
Editor Charaktererstellung, Handshake, Startausrüstung, Level-Aufstieg per
Befehl, Stat-Punkte, Lernen und Rang, Fallenlassen und Aufheben; als
Host Erfahrung und Beute aus einem Kill, Gold-Einsammeln, Trank-Benutzung.

Nach dem Entfernen der Klassen, am Abend desselben Tages als echter Client gegen
den Server im zweiten Editor, Werte auf dem Client abgefragt, kein Bild
betrachtet: Hinweiszeile des Formulars, Verbindung mit dem `char2`-Payload;
frischer Charakter mit Stufe Administrator (keine `gm.json`), Level 1, 25 Stat-
und 3 Skill-Punkten, 55 / 55 Leben und 50 / 50 Mana (vor dem Stat-Modell, das 85
/ 70 ergibt), Spells 81, 82, 245, 273, der Ausrüstung und dem Inventar der
Tabelle oben; `/help` listete die 13 Befehle, `/help give` nannte die
Mindeststufe; `/level 5` ergab den Titel „Sergeant“; ein Punkt auf Fortitude
ergab 6. Nicht gelaufen: die Ablehnung des Servers für einen Spieler der Stufe 0
(nur durch Regel- und Konsolentests gedeckt), `/weapon` und `/offhand`.

Die Item-Änderungen vom Abend (Grundwerte, sechs Affixe, Qualitätsstufen,
Riftstorm-Affixe, Find-Stats) liefen in keinem Spiel: Replikation des neuen
Instanz-Formats, Grundwerte im Kampf und im Charakterfenster, Tooltips und das
Laden der neuen Dateien im Browser sind ungeprüft.

Nicht geprüft: alles auf dem Bildschirm (Formular, Balken, Fenster, Etiketten,
Sprite-Größe, Rüstung auf der Figur mit dem Auge), Bedienung per Maus (Ziehen,
Klicks, HUD-Sperre), Anlege-Regeln und volles Inventar im laufenden Spiel,
Reservierung gegenüber einem zweiten Spieler, eindeutige Namen, Late Join,
Dedicated-Server- und Web-Build.

## Offen

- Konten und Speicherung sind ungespielt (siehe Konten, Login Und
  Speicherung): kein Passwort-Zurücksetzen, kein TLS im Dienst selbst (muss ein
  Reverse-Proxy liefern; Passwort und Token laufen sonst im Klartext), ein
  während der Sitzung abgelaufenes Token fällt erst beim nächsten Login auf,
  Gäste sind mit `guest_logins` weiter möglich und können dann den Namen eines
  in `gm.json` gelisteten Charakters tragen, solange dieser offline ist.
  Gespeicherte Action-Bar-Slots mit nicht mehr bekannten Spells werden beim
  Login geleert.
- Wertregel der exportierten Affixe unbelegt: sie geben in jedem Band flach 2
  bis 3 Punkte, Werte unter 1 (Waffenwert 0,33 bis 0,5, Crit 0,67 bis 1,0)
  runden auf 0 oder 1. Die Quelle hat sie vermutlich mit dem Level skaliert;
  bewiesen ist das nicht, geändert wurde nichts. Neben Grundwerten, die 12 % je
  Level wachsen, sind sie auf hohem Level schwach.
- Das fünfte Band des Exports (25–25) überlappt 20–25: ein Level-25-Item würfelt
  aus beiden, die Riftstorm-Stats haben dort nur einen Eintrag.
- Grundwerte sind abgeleitet: wer später die Qualität eines Templates ändert,
  ändert die Werte vorhandener Instanzen.
- Bartering, Lockpicking und Perception haben keine Wirkung und gehören in
  keinen Affix-Pool, bis es Händler, verschlossene Truhen und
  Stealth-Entdeckung gibt.
- Balance der Items, Affix-Werte und Startwerte ist ungespielt.
- Händler sind ungespielt; Preise folgen den Originalwerten der Items und sind
  nicht gegen die Gold-Drops abgeglichen. Fest verkaufte Ausrüstung würfelt ihre
  Affixe erst beim Kauf. Reparatur, Lehrer, Bank und Gossip-Texte der NPC-Flags
  gibt es nicht.
- Die Schlüssel 1134 (Undercourse Key) und 1139 (Demiplane Key) gibt es seit
  2026-12-03 bei Jipples und als Drop (siehe Loot); Chancen und Preise sind
  geschätzt, ob die Portale sie annehmen, wurde nicht gespielt. Der Preis von
  1134 ist der Originalwert des Items, der von 1139 ist frei gesetzt.
  18 `lootId`s von NPC-Templates haben keine Zeilen; elf Zeilen mit Bedingung
  werden übersprungen.
- Keine Vorschau der Figur im Ersteller (Metagame referenziert Game nicht).
- Kein Lernbaum: jeder Charakter kann jede Fähigkeit und jedes Talent lernen;
  Talente haben keine Voraussetzungen untereinander und es gibt kein Verlernen. 80
  Schriftrollen wirken Fähigkeiten ohne Lernen, wie in den Daten; was die 80
  Folianten bewirken, wurde nicht geprüft.
- 44 Talente bei einem Talentpunkt je Level (24 bis Stufe 25): die Werte sind
  geschätzt. Die von Procs gewirkten Spells haben teils nur eine Einschlag- oder
  Aura-Grafik aus vorhandenen Kits, teils keine; gesehen wurde keine.
- `spriteScale` 1/3 und das Aussehen der Etiketten sind ungesehen. Ruhender Loot
  liegt unter jedem Layer-3-Tile; hinter einer Wand findet man ihn nur am Etikett.
- Etiketten und Nametags sind IMGUI: sie sind gegen Klicks gesperrt, werden aber
  über HUD-Fenstern gezeichnet.
- Auf reinen Clients kann der Tooltip eines gerade angelegten Items kurz das
  alte Item zeigen (Reihenfolge der replizierten Listen; nicht nachgestellt).
- Entfernte Clients sehen die Hauptwerte anderer Spieler ohne ausgegebene Punkte.
- Keine Begrenzung der Anfragerate für Aufheben, Ablegen, Verschieben.
- Kein Ton für Aufstieg und Loot (keine passende Datei vorhanden).

Reviewed: 2026-12-03 (spät abends: Schlüssel 1134 und 1139, Zeilenpreis, Loot-Overlay, `RIFTSTORM_AUTH_URL` gegen Daten und Tests; davor: Punkte, Ränge, Talente, Instant-Fähigkeiten, `rules.json`, Taschen-Absatz, Konten und Speicherung, Interaktion und Händler, Nachweis gegen Daten, Tests und Arbeitsberichte; kein Spieltest dieses Stands; der Abschnitt Charaktererstellung Und Handshake beschreibt weiter nur den Gast-Zugang; die Mausaktionen der Taschenleiste sind nicht beschrieben); 2026-12-02 (gegen Code-Stand, Datendateien und Arbeitsberichte des Tages; abends klassenloser Charakter, Zugriffsstufen, Qualitätsstufen, Affixe und Grundwerte ergänzt; Spieltest nur über Zustandsabfragen im Editor)
