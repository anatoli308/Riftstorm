# Aktuelle Architektur

## Owner Und Einstieg

| Bereich | Implementierung |
|---|---|
| Bootstrap / Service-Registrierung | [ApplicationEntryPoint](../Assets/Scripts/Runtime/ApplicationLifecycle/ApplicationEntryPoint.cs) |
| Service-Registry | [ServiceLocator](../Assets/Scripts/Runtime/ApplicationLifecycle/ServiceLocator.cs) |
| Szenen-MVC-Basis | [BaseApplication](../Assets/Scripts/Runtime/Core/BaseApplication.cs) |
| Game-MVC | [GameApplication](../Assets/Scripts/Runtime/Game/GameApplication.cs) |
| Metagame-MVC | [MetagameApplication](../Assets/Scripts/Runtime/Metagame/MetagameApplication.cs) |
| Authority / Prediction / Replay | [PlayerMovement](../Assets/Scripts/Runtime/Game/Movement/PlayerMovement.cs) |
| Sprite-Layer / Owner-Kamera / frischer Charakter | [GamePlayerBootstrap](../Assets/Scripts/Runtime/Game/Bootstrap/GamePlayerBootstrap.cs) |
| Verbindung / Charakter-Handshake | [ConnectionManager](../Assets/Scripts/Runtime/Management/ConnectionManagement/ConnectionManager.cs) |
| Spell-Prüfung / -Ausführung | [SpellCaster](../Assets/Scripts/Runtime/Game/Spells/Runtime/SpellCaster.cs), [SpellExecutor](../Assets/Scripts/Runtime/Game/Spells/Runtime/SpellExecutor.cs) |
| NPC-KI | [NpcController](../Assets/Scripts/Runtime/Game/Npc/NpcController.cs) |
| Level / gelernte Spells | [PlayerProgression](../Assets/Scripts/Runtime/Game/Progression/PlayerProgression.cs) |
| Boden-Loot | [GroundLoot](../Assets/Scripts/Runtime/Game/Loot/GroundLoot.cs) |
| Eingabe-Aktionen und Tastenbelegung | [GameActions](../Assets/Scripts/Runtime/Game/Input/Bindings/GameActions.cs), [GameInput](../Assets/Scripts/Runtime/Game/Input/Bindings/GameInput.cs), [KeyBindingStore](../Assets/Scripts/Runtime/Game/Input/Bindings/KeyBindingStore.cs) |
| Escape-Kette / Spielmenü | [EscapeChain](../Assets/Scripts/Runtime/Game/Input/EscapeChain.cs), [GameMenuHUD](../Assets/Scripts/Runtime/Game/UI/Menu/GameMenuHUD.cs) |
| Action-Bars (Belegung / Anzeige) | [PlayerSpellInput](../Assets/Scripts/Runtime/Game/Input/PlayerSpellInput.cs), [ActionBarHUD](../Assets/Scripts/Runtime/Game/UI/ActionBarHUD.cs) |
| Zugriffsstufen | [ServerGmAccess](../Assets/Scripts/Runtime/Gameplay/Access/ServerGmAccess.cs), [PlayerIdentity](../Assets/Scripts/Runtime/Game/Player/PlayerIdentity.cs) |
| Stat-Beschreibungen | [StatCatalog](../Assets/Scripts/Runtime/Game/Combat/StatCatalog.cs) |
| Partikel-Simulation | [ParticleSimulation](../Assets/Scripts/Runtime/Gameplay/Combat/Spells/Visuals/ParticleSimulation.cs) |

ApplicationEntryPoint bleibt mit DontDestroyOnLoad bestehen. Awake registriert
Services, indexiert Texturen und Sounds und beginnt die Katalog-Preloads. Im
Browser geschieht das Indexieren erst nach dem Content-Preload im
Runtime-Initialize-Pfad (siehe [Web-Build](WEB_BUILD.md)). Die Rollenlogik startet
über denselben Pfad. Die asynchronen Kataloge werden weiterhin nicht gemeinsam
awaited; ein einheitliches Ready-Gate für sie ist damit nicht belegt. Server laden Game
nach erfolgreichem Start über NGO, Clients laden Metagame. Host ist in diesem
Einstieg nicht offiziell unterstützt. Der Transport ist WebSocket für alle Rollen.

## Start Und Charakter

Der Metagame-Screen ist ein Charakter-Formular (Name, Körper, Kopf,
Server), kein bloßer Connect-Screen mehr. Klassen gibt es nicht. Die Auswahl ist ein
[CharacterChoice](../Assets/Scripts/Runtime/Core/Characters/CharacterChoice.cs)
in Core, weil Management weder Gameplay noch Game sieht; die erlaubten Werte
veröffentlicht der Progression-Loader als `CharacterOptions.Current`.

1. Client: `ConnectionManager.StartClient(ip, port, choice)` sendet Version und
   Auswahl als [ConnectionPayload](../Assets/Scripts/Runtime/Management/ConnectionManagement/ConnectionPayload.cs).
2. Server: Versionsabgleich, dieselbe Validierung wie der Client, eindeutiger
   Name über [ApprovedCharacters](../Assets/Scripts/Runtime/Management/ConnectionManagement/ApprovedCharacters.cs);
   Ablehnung mit Grund oder Genehmigung.
3. Nach dem Spawn (`GamePlayerBootstrap.OnNetworkPostSpawn`): der Server macht
   den Spieler über [FreshCharacterSetup](../Assets/Scripts/Runtime/Game/Player/FreshCharacterSetup.cs)
   zu einem Charakter der Stufe 1 mit den Startwerten und Startgegenständen aus
   `progression/character.json` und vergibt die Zugriffsstufe nach dem Namen.
   [PlayerIdentity](../Assets/Scripts/Runtime/Game/Player/PlayerIdentity.cs)
   repliziert Name, Geschlecht und Kopf an alle und die Zugriffsstufe nur an den
   Owner; jeder Client baut den Körper aus dem
   Ordner des Geschlechts. Das Prefab trägt keine Standardausrüstung mehr.

Regeln, Payload und Startausrüstung: [Progression und Items](PROGRESSION_AND_ITEMS.md).
Implementiert am 2026-12-02; am selben Abend als Client gegen den Server im
zweiten Editor über Zustandsabfragen geprüft, nicht gegen einen Server-Build.

### Zugriffsstufen

Vier Stufen (Player, Moderator, GameMaster, Administrator). Die reinen Regeln
liegen in Gameplay (`Gameplay/Access`: `GmLevel`, `CommandAccessRules`,
`GmAccessList`), die Liste des Servers in `ServerGmAccess`. Sie liest `gm.json`
mit System.IO aus dem Arbeitsverzeichnis des Servers, nicht über RuntimeContent:
die Datei ist kein Content und wird nie ausgeliefert. Jeder RPC mit
GM-Wirkung beginnt mit `PlayerIdentity.ServerAuthorize(commandName)`; die
Konsole prüft dieselbe Regel vorab gegen die replizierte Stufe. Stufen hängen am
Charakternamen, weil es keine Konten gibt. Befehlstabelle und Dateiformat:
[Progression und Items](PROGRESSION_AND_ITEMS.md).

## Datengetriebene Regeln

Balance-Zahlen liegen in StreamingAssets, nicht im Code: `combat/formulas.json`,
`npc/_scaling.json`, `progression/*.json`, `items/_drop_rules.json`,
`items/_rarity.json`, `items/_base_stats.json`, `items/_inventory.json`,
`combat/pvp.json`, `combat/_attack_sounds.json`, `npc/_vendor_rules.json`,
`network/_accounts.json`. Statische
Loader lesen sie vor der ersten Szene über RuntimeContent (im Browser nach dem
Boot-Preload) in unveränderliche Einstellungen mit einem Zugriffspunkt
(`CombatTuning.Current`, `NpcTuning.Current`, `ProgressionRules.Current`,
`CharacterStart.Current`, `DropRules.Current`, `RarityTiers.Current`,
`InventorySettings.Current`, `PvpSettings.Current`, `AttackSounds.Current`,
`VendorSettings.Current`, `AccountSettings.Current`); reine
Regeln und Tests berühren keine Datei.
[TuningJson](../Assets/Scripts/Runtime/Core/Configuration/TuningJson.cs) liest
das gemeinsame Format. Die reinen Progression-Regeln und ihr Loader liegen in der
Gameplay-Assembly, die Netzwerk-Komponenten in Game. Server und Clients lesen
jeweils ihre eigene Kopie; ein Abgleich der Dateien findet nicht statt.

Exportierte Tabellen bleiben unverändert. Riftstorm-eigene Einträge stehen in
Overlay-Dateien daneben und werden beim Laden nach Schlüssel ergänzt oder
ersetzt ([SpellDataOverlay](../Assets/Scripts/Runtime/Gameplay/Combat/Spells/SpellDataOverlay.cs),
[NpcTemplateOverlay](../Assets/Scripts/Runtime/Game/Npc/NpcTemplateOverlay.cs)):
`spells/_templates_riftstorm.json`, `_visuals_riftstorm.json`,
`_visual_kits_riftstorm.json` und `npc/_templates_riftstorm.json`; ebenso die
Händlerware (`npc/_vendor_static_riftstorm.json`,
`_vendor_random_riftstorm.json`) und seit 2026-12-03 die Loot-Zeilen
(`items/_loot_riftstorm.json`, nur ergänzend). Spell- und
Kit-Ids 1000..1999 sind für Riftstorm reserviert. Dasselbe gilt für Affixe:
`items/_affixes_riftstorm.json` mit Einträgen ab 100000 wird aus einem Skript
erzeugt ([Progression und Items](PROGRESSION_AND_ITEMS.md)). Stand 2026-12-03: 33
Fähigkeiten (1001..1033), 44 Talente (1100..1145) mit 17 von Procs gewirkten
Spells, sechs Taschen im Item-Overlay, 80 Affixe und 25 NPC-Teilzeilen; nur zwei dieser
NPC-Templates (Antipede 97, Fasthorn 91) stehen auf einer Karte. Der
Boot-Preload des Browsers erfasst `combat/pvp.json` namentlich und
`items/_inventory.json` über die Regel für `_*.json`
(`ApplicationEntryPoint.IsBootContent`); in einem Web-Build geladen wurde beides
nicht ([Web-Build](WEB_BUILD.md)).

[StatCatalog](../Assets/Scripts/Runtime/Game/Combat/StatCatalog.cs) ist die
einzige Beschreibung jedes Stats: Name, Gruppe (Attributes, Offense, Defense,
Resources, Utility), Prozent-Kennzeichen, Beschreibung und die Regel, wann das
Charakterfenster ihn zeigt. Tooltips und Charakterfenster lesen von dort; einen
Namens-Switch an anderer Stelle gibt es nicht. Ein neuer Stat braucht den
`StatId`-Wert, den Katalog-Eintrag und seine Wirkung in den Regeln
([Kampf](COMBAT.md)).

## Abhängigkeiten

Seit 2026-12-03 liegen die Teile, die Verbindungsaufbau und Spiel gemeinsam
brauchen, in Core: `Core/Accounts` (Einstellungen, HTTP-Client des
Konto-Dienstes über UnityWebRequest, Sitzungen, Speicher-Warteschlange,
`ServerAccounts`) und `Core/Characters` (Speicherstand und sein JSON-Format).
Die Freigabe einer Verbindung entscheidet `ServerConnectionApproval` in
Management; das Erfassen und Anwenden eines Speicherstands
(`CharacterPersistence`, `CharacterStartFlow`) und der `ServerAccountHost`, der
auf dem Server tickt und speichert, liegen in Game; Login und Charakterauswahl
(`AccountFlow`) in Metagame. Der Konto-Dienst selbst ist ein eigener
Python-Prozess im Ordner `authserver-riftstorm` und kein Teil des Unity-Projekts
([Progression und Items](PROGRESSION_AND_ITEMS.md)). Clients erreichen ihn über
`auth_url`; der Game-Server kann mit `RIFTSTORM_AUTH_URL` eine eigene Adresse
nennen (`ServerAuthUrl`), damit die Routen unter `/api/server/` nur auf dem Host
selbst erreichbar sein müssen ([Distribution](DISTRIBUTION.md)).

Die Assemblies trennen Core, Gameplay, Management, ApplicationLifecycle, Networking,
Game und Metagame. Gameplay referenziert Core für den Content-Zugriff, aber weder
Management noch ApplicationLifecycle. Game und Metagame haben getrennte MVC-Owner und referenzieren
nicht einfach gegenseitig sämtliche Implementierungen. Asmdefs sind maßgeblich,
nicht die gelegentlich veralteten generierten csproj-Dateien.

ServiceLocator dient bestehenden Engine-Services. Gameplay-Zustand verbleibt in
Komponenten, Managern und States. Neue tiefe Singleton-Zugriffsketten sind keine
Vereinfachung dieses Aufbaus.

## Simulation Und Darstellung

Die gemeinsame Bewegungsberechnung nutzt WorldCollision2D-Fußkreis-Sweeps auf XY.
Owner-Vorhersage und Replay verwenden denselben Pfad wie die Server-Commands.
Der Server begrenzt DeltaTime/Input und prüft Movement-Locks. Remotes interpolieren.

Das ist noch keine feste Server-Tick-Simulation: Owner-Commands und Impulse nutzen
Update/Time.deltaTime; normale Server-Bewegung wird im RPC verarbeitet. NGO-Tickrate
und Server-Framelimit dürfen nicht als abgeschlossene Fixed-Tick-Migration gelten.

Die Kartengrafik (Bodenblöcke und drei Zellebenen) ist von den unsichtbaren
Kollisionszellen getrennt. FLARE-Richtung ist Datenzustand; Sprite-Roots werden nicht dafür verkippt.
Weitere Verträge: [Map](ISOMETRIC_MAP.md), [Animation](ANIMATION.md).

## Renderpipeline Und Frame-Pacing

Die Welt besteht nur aus Sprites und Tilemaps mit dem unbeleuchteten
Sprite-Shader im Transparent-Pass. Es gibt keine opaken Objekte und keinen
Shader, der Szenenfarbe oder Szenentiefe liest. Deshalb sind in der
Qualitätsstufe PC ([PC_RPAsset](../Assets/Settings/PC_RPAsset.asset),
[PC_Renderer](../Assets/Settings/PC_Renderer.asset)) SSAO, Depth Texture und
Opaque Texture abgeschaltet, wie schon in der Stufe Mobile für den Web-Client.
Das SSAO-Feature bleibt im Renderer eingetragen, ist aber inaktiv. HDR, Forward+
und die Schatten-Einstellungen sind unverändert. Wer weiche Partikel, einen
Shader mit Scene Color oder Scene Depth oder opake Geometrie einführt, muss die
jeweilige Einstellung wieder einschalten.

Der Client setzt beim Start `vSyncCount = 1` und `targetFrameRate = -1`
([ApplicationEntryPoint](../Assets/Scripts/Runtime/ApplicationLifecycle/ApplicationEntryPoint.cs)),
der Server sein eigenes Limit. Ohne das rendert ein Standalone-Client
unbegrenzt, und der Editor behält das Server-Limit eines früheren Laufs.

Messung am 2026-12-01 im Editor (Client am Multiplayer-Play-Mode-Server,
Game-Szene, 1920x1080, GTX 1080, Direct3D 12, ein Spieler, keine NPCs):

- Frame Debugger: 37 Events vorher, 31 nachher; die vier SSAO-Pässe und
  CopyColor entfallen.
- Ein Kamera-Render (CPU und GPU, per Readback synchronisiert, sieben
  abwechselnde Runden mit je zehn Renders): Median 6,80 ms (6,22 bis 7,50)
  vorher, 2,44 ms (2,19 bis 2,72) nachher.
- Pixelvergleich desselben Frames mit alten und neuen Einstellungen: kein
  abweichendes Pixel.
- Spiel-Skripte pro Frame: BehaviourUpdate 0,04 ms, GUI.Repaint 0,006 ms; im
  PlayerLoop 114 Byte Allokation (Net Stats Monitor).

Nicht gemessen: ein Build, eine integrierte GPU, Szenen mit
Spell-Effekten, die Wirkung von vSync im Standalone-Client. Werte mit den
Karten und NPCs stehen im übernächsten Abschnitt.

## Karten

Alle Karten liegen als Prefab-Instanzen nebeneinander in der Game-Szene unter
dem Objekt „Maps“; ein Kartenwechsel ist ein Teleport des Servers.
[WorldMaps](../Assets/Scripts/Runtime/Game/World/WorldMaps.cs) findet eine
Karte über Id oder Position und setzt Spieler auf die Startkarte,
[MapTransitions](../Assets/Scripts/Runtime/Game/World/MapTransitions.cs) löst
auf dem Server die Durchgänge aus. Die Kamera springt, wenn ihr Ziel mehr als 30
Einheiten entfernt ist. Aufbau, Daten und Prüfungen: [Maps](ISOMETRIC_MAP.md).

[MapParallax](../Assets/Scripts/Runtime/Game/Parallax/MapParallax.cs) hängt an
der Kamera des Owners und zeichnet die Parallax-Ebenen der Karte, auf der die
Kamera steht (`maps/parallax.json`). Es läuft nur auf Clients, hat keinen
Einfluss auf Gameplay und lässt sich im Settings-Panel abschalten
([DisplaySettings](../Assets/Scripts/Runtime/Core/Settings/DisplaySettings.cs)).
Keine der dreizehn platzierten Karten hat derzeit ein Ebenen-Set.

## NPC-Aufbau

NpcController setzt die KI aus kleinen Klassen ohne Unity-Abhängigkeit zusammen:

| Klasse | Aufgabe |
|---|---|
| [NpcSpellSchedule](../Assets/Scripts/Runtime/Game/Npc/NpcSpellSchedule.cs) | wann ein Spell-Slot würfelt und gesperrt ist |
| [NpcSpellTargeting](../Assets/Scripts/Runtime/Game/Npc/NpcSpellTargeting.cs) | Ziel je Slot-Zieltyp |
| [NpcAttackStanceRules](../Assets/Scripts/Runtime/Game/Npc/NpcAttackStanceRules.cs), NpcRangedAttack | Nahkampf, Halten oder Annähern; Takt des Grundangriffs |
| [NpcThreatRules](../Assets/Scripts/Runtime/Game/Npc/NpcThreatRules.cs), NpcThreatDirectory | Evade, Hilferuf, Heil-Bedrohung, Stealth |
| NpcWander, NpcRespawnTimer, NpcCorpseView | Umherlaufen, Respawn, Leiche auf Clients |
| [NpcKillNotifier](../Assets/Scripts/Runtime/Game/Npc/NpcKillNotifier.cs) | statisches Server-Ereignis je NPC-Tod; Erfahrung und Loot abonnieren es |

Das Verhalten selbst beschreibt [Kampf](COMBAT.md). Respawn-Zeit, Wander-Radius
und Hilferuf schreibt der Karten-Import je platziertem NPC in
`NpcController.m_Spawn` ([Maps](ISOMETRIC_MAP.md)). Das Paket hat weder
NetworkVariables noch RPC-Signaturen am NpcController geändert.

## NPC-Sichtbarkeit

Die 817 NPCs der dreizehn Karten sind in der Game-Szene platzierte
NetworkObjects, je Karte unter „NPCs“ im Karten-Prefab. Alle an jeden Client zu
replizieren hat den Verbindungsaufbau gesprengt (Empfangswarteschlange des
Transports voll) und den Client auf etwa 7 Bilder pro Sekunde gebracht. Deshalb:

- Der Karten-Builder setzt auf jeder Instanz `SpawnWithObservers = false`. Der
  Server spawnt und simuliert weiterhin alle NPCs.
- [NpcVisibility](../Assets/Scripts/Runtime/Game/Npc/NpcVisibility.cs) auf
  „Maps“ vergleicht auf dem Server alle 15 Netzwerk-Ticks die Position jedes
  Spielers mit jedem NPC: `NetworkShow` bis 24 Einheiten, `NetworkHide` ab 30.
  Pro Durchlauf und Client werden höchstens vier NPCs gezeigt; ein offener Rest
  folgt im nächsten Tick. Die Karten liegen 100 Einheiten auseinander, ein NPC
  einer anderen Karte ist also nie in Reichweite.
- Netcode lässt ein verborgenes Szenenobjekt auf dem Client aktiv. NpcVisibility
  deaktiviert dort alle nicht gespawnten NPCs, aber erst nach dem Ende der
  Synchronisation: Netcode registriert beim Laden der Szene nur aktive Objekte
  und aktiviert ein Objekt selbst wieder, wenn es gezeigt wird.
- [FlareNpcSpawner](../Assets/Scripts/Runtime/Game/Npc/FlareNpcSpawner.cs) baut
  die Grafik auf einem Client erst beim Netzwerk-Spawn (Aufruf aus
  `NpcController.OnNetworkSpawn`); Server und Szenen ohne Netzwerk bauen sofort.
  Template, Werte und KI-Bindung setzt er dagegen schon im `Awake`, unabhängig
  von der Grafik; vorher blieb ein NPC ohne ladbaren Atlas ohne Fraktion und
  griff nie an. Alle NPCs teilen sich die Atlanten über den
  [FlareAtlasCache](../Assets/Scripts/Runtime/Game/Sprites/FlareAtlasCache.cs)
  auf „Maps“.
- `UnitNameTag` und `FloatingCombatText` zeichnen nur noch im Repaint-Durchlauf
  ohne GUILayout; Nametags außerhalb des Bildschirms entfallen.

### Name, Lebens- Und Zauberbalken

[UnitNameTag](../Assets/Scripts/Runtime/Game/Player/UnitNameTag.cs) zeichnet
alle drei per IMGUI. Der Name sitzt direkt über dem Kopf: bei NPCs in der Höhe
`height` ihres Modells (Pixel über dem Fußpunkt, wie im Original), bei Spielern
0,8 Einheiten. Der Lebensbalken steht über dem Namen, der Zauberbalken darüber;
der Name bewegt sich dadurch nie und kein Balken verdeckt die Figur. Andere
Spieler zeigen ihren Lebensbalken immer. Ein NPC zeigt ihn nur, solange er lebt
und entweder das Ziel des lokalen Spielers ist oder gegen ihn kämpft (sein
aktuelles Ziel ist der lokale Spieler, oder er hat ein Ziel und der lokale
Spieler steht auf seiner Bedrohungsliste).

Schadenszahlen ([FloatingCombatText](../Assets/Scripts/Runtime/Game/Combat/FloatingCombatText.cs))
beginnen über der Oberkante dieses Stapels (`UnitNameTag.TryGetOverlayTop`) und
werden vor ihm gezeichnet. Am 2026-12-02 standen sie zeitweise hinter Name und
Lebensbalken, nachdem der Balken über den Namen gewandert war.

Die Aktion `target.next` (Vorgabe Tab) wählt reihum die nächste lebende
feindliche Einheit (Fraktion Hostile), die
auf dem Bildschirm und höchstens 40 Kartenzellen entfernt ist; freundliche NPCs und
andere Spieler werden per Klick gewählt.

Der UnityTransport in [Boot](../Assets/Scenes/Boot.unity) hat
`m_MaxPacketQueueSize` 2048 statt 128. Mit 128 scheiterte die Verbindung auf
dieser Karte auch mit NpcVisibility und begrenztem Zeigen (zwei von zwei
Versuchen), mit 2048 gelang sie (drei von drei). Welche Pakete die Warteschlange
füllen, ist nicht gemessen.

Messung am 2026-12-01 im Editor (Client am Multiplayer-Play-Mode-Server,
Spielerstart in St. Revere, 22 NPCs sichtbar, Mittel über 45 bis 115 Frames;
Editor-Werte einschließlich Scene-View-Kamera). Die rechte Spalte gilt für eine
Karte in der Szene; mit allen dreizehn Karten lag PlayerLoop am 2026-12-02 bei
12,3 ms, die übrigen Werte blieben gleich:

| Marker | Alle NPCs repliziert, eine Tilemap je Ebene | NpcVisibility, Regionen mit 20 Zellen |
|---|---|---|
| GUI.Repaint | 165 bis 180 ms | 2,1 ms |
| TilemapRenderer.ScheduleIndividual | 11 bis 15 ms | 2,7 ms |
| TilemapRenderer.CleanupIndividualJob | 3,5 bis 5 ms | 0,4 ms |
| PlayerLoop | etwa 140 ms (7 Bilder pro Sekunde) | 11,1 ms |
| GC-Allokation pro Frame | 651 KiB | 34 KiB |

Grenzen: nur ein Client; zweiter Client, Late Join und der Wechsel eines NPCs
zwischen zwei Spielern sind ungeprüft. Ein Aggro-Ziel außerhalb der Sichtweite
eines Clients ist für diesen nicht vorhanden. Lebensbalken-Regel, Kopfhöhen und
Tab wurden am 2026-12-02 nur im Editor als Host über Abfragen der Zustände
geprüft, nicht am Bild und nicht mit einem entfernten Client. Das Laden der Szene
blockiert den Editor-Client einmal für 3,6 Sekunden. Der Grafikspeicher im
Editor liegt mit allen Karten bei etwa 2,3 GiB; Build und Laptop sind nicht
gemessen.

## Steuerung

Der Owner liefert pro Frame einen Move-Vektor aus dem
[MobaCommandController](../Assets/Scripts/Runtime/Game/Input/MobaCommandController.cs);
Prediction, Server-Commands und Replay dahinter sind für beide Schemata gleich.
Das Schema steht in
[ControlSettings](../Assets/Scripts/Runtime/Core/Settings/ControlSettings.cs)
(PlayerPrefs, vom ApplicationEntryPoint registriert) und wird im Settings-Panel
des Metagame-Screens oder im Spielmenü unter Options gewählt:

- Tastatur (Standard): die vier Bewegungs-Aktionen (Vorgabe W/A/S/D nach
  Tastenposition), Bildschirm-oben ist Welt-+Y.
  Boden-Klicks bewegen nicht. Eine gehaltene Bewegungstaste bricht Follow und
  Auto-Attack ab. Während eines Casts entscheidet der Spell: die meisten Casts
  mit Zauberzeit bricht der Server bei Bewegung ab; fünfzehn (darunter Ranged
  Attack) halten die Figur stattdessen am Ort, und der Owner sendet so lange
  keine Bewegung (siehe [Kampf](COMBAT.md)).
- Maus: die Aktion `move.command` (Vorgabe rechte Maustaste) auf den Boden läuft
  zum Punkt, gehalten zieht sie nach.

In beiden Schemata verfolgt `move.command` auf einen Gegner das Ziel und löst
den Auto-Attack aus. Ohne registrierten Service (Szene ohne Boot) gilt Tastatur.

### Eingabe-Aktionen Und Tastenbelegung

Jede Taste des Spiels ist eine registrierte Aktion.
[GameActions](../Assets/Scripts/Runtime/Game/Input/Bindings/GameActions.cs) ist
die eine Registry: Id, Anzeigename, Kategorie, Vorgabe-Taste(n), Art (Druck oder
Halten), Kontext und ob sie umbelegbar ist. Gelesen wird nur über
[GameInput](../Assets/Scripts/Runtime/Game/Input/Bindings/GameInput.cs)
(`WasPressed`, `IsHeld`, `Axis`);
[DeviceInputSource](../Assets/Scripts/Runtime/Game/Input/Bindings/DeviceInputSource.cs)
ist die einzige Stelle, die Tastatur und Maus nach einer Taste fragt. Das
`.inputactions`-Asset liest niemand mehr; nur der PlayerInputController des
Owners fragt ab.

| Aktionen | Vorgabe |
|---|---|
| `move.up/down/left/right`, `move.command` | W / S / A / D, rechte Maustaste |
| `combat.toggleWeaponMode`, `combat.toggleRangeIndicator` | T, Punkt |
| `actionbar.slot1..11` | 1..9, 0, rechte Maustaste |
| `actionbar.right1..12` | ohne Taste |
| `target.next`, `world.select` | Tab, linke Maustaste (fest) |
| `ui.toggleCharacter/Inventory/Spellbook` | C / I / P |
| `ui.menu` | Escape (erste Taste fest, zweite frei) |
| `chat.toggle` | Enter, Num-Enter |

- Neue Aktion: eine Zeile in `GameActions` und die Abfrage über `GameInput`. Sie
  erscheint ohne weiteren Code mit ihrer Vorgabe auf der Seite Key Bindings.
  Tasten direkt am Gerät abzufragen oder in einer `interface/*.json` zu
  hinterlegen ist kein Weg mehr; die früheren `toggleBinding`-Schlüssel der
  Fenster-Configs sind entfernt.
- Speicher: [KeyBindingStore](../Assets/Scripts/Runtime/Game/Input/Bindings/KeyBindingStore.cs),
  PlayerPrefs `Riftstorm.KeyBindings`, je Rechner, nur Abweichungen von den
  Vorgaben: `{"version":1,"bindings":{"ui.toggleInventory":["B",""]}}` (erste
  und zweite Taste, `""` = unbelegt; Präfixe `Shift+`, `Ctrl+`, `Alt+`).
  Unbekannte Ids, unlesbare Tasten und defektes JSON werden übergangen.
- Modifikatoren ([ChordMatcher](../Assets/Scripts/Runtime/Game/Input/Bindings/ChordMatcher.cs)):
  eine Belegung feuert, wenn alle ihre Modifikatoren gehalten sind und keine
  andere Belegung derselben Taste mehr der gehaltenen Modifikatoren verlangt.
  „1“ feuert also mit gehaltenem Shift, außer „Shift+1“ ist belegt.
  Modifikatoren allein sind nicht belegbar.
- Kontext: während der Texteingabe gelten nur `chat.toggle` und `ui.menu`, bei
  offenem Menü nur `ui.menu`, während der Tastenaufnahme nichts. Ein dadurch
  unterbrochenes Halten braucht einen neuen Druck.
- Konflikt: innerhalb eines Kontexts gehört eine Kombination einer Aktion; wer
  sie neu vergibt, nimmt sie der anderen weg („Was bound to X“). `move.command`
  hat einen eigenen Kontext und teilt deshalb die rechte Maustaste mit Slot 11.
  Escape und die linke Maustaste lassen sich an nichts anderes vergeben.

### Escape-Kette Und Spielmenü

`ui.menu` läuft durch [EscapeChain](../Assets/Scripts/Runtime/Game/Input/EscapeChain.cs)
(`Resolve` ist eine reine Funktion) und tut das erste Zutreffende: Menü
schließen (Frage, dann Seite, dann Menü), Chat schließen, Bodenziel abbrechen,
Fenster schließen (Charakter, Inventar, Spellbook zusammen), Ziel abwählen und
anhalten, Menü öffnen.

[GameMenuHUD](../Assets/Scripts/Runtime/Game/UI/Menu/GameMenuHUD.cs) ist ein
eigenes UIDocument in der Game-Szene (Layout in `interface/gamemenu_config.json`):
Resume, Options (Bewegungsschema, Weather effects, Show right action bar; dieselben
Services wie der Startbildschirm), Key Bindings (Liste nach Kategorie, zwei
Tasten je Aktion, Linksklick nimmt auf, Rechtsklick löscht, Reset All To
Defaults), Leave Game (Rückfrage, dann `ConnectionManager.RequestShutdown` und
zurück zum Charakter-Formular) und, nur im Standalone-Build, Quit to Desktop.
Bei offenem Menü läuft das Spiel weiter; Welt-Eingaben sind gesperrt, und
Nametags, Schadenszahlen und Loot-Etiketten (IMGUI) werden nicht gezeichnet. Im
Metagame gibt es keine Tastenseite, weil sie Typen der Game-Assembly braucht.

Implementiert am 2026-12-02. Im Editor als Client über simulierte Tastendrücke
und den UI-Baum geprüft: Menü öffnen, Seite Key Bindings, Aufnahme von Shift+1 mit Anzeige „S-1“ auf dem
Slot, Konfliktmeldung, Escape-Kette, Leave Game. Die Seite hatte dabei 25
Zeilen; die zwölf Aktionen der rechten Bar kamen danach hinzu. Ungeprüft: echte Tasten und
Maus bei fokussiertem Spielfenster, die Options-Seite, Rechtsklick-Löschen,
Reset All, deutsche Tastatur (Tastennamen sind Positionen des US-Layouts),
Browser und Standalone.

### Action-Bars Und Spellbook

Zwei Bars: unten zwölf Slots (`actionbar.slot1..12`, Vorgabe 1 bis 0, rechte
Maustaste und für den zwölften Slot am linken Ende die mittlere Maustaste), am
rechten Rand zwölf Slots (`actionbar.right1..12`, ohne
Vorgabe-Taste; abschaltbar über „Show right action bar“, ihre Tasten und Inhalte
bleiben). Ein Slot ist ein `ActionSlotRef` (Bar, Index) und hält einen
`ActionSlotContent`: eine Fähigkeit oder ein Item-Template.

| Teil | Aufgabe |
|---|---|
| [ActionBarLoadout](../Assets/Scripts/Runtime/Game/Input/ActionBar/ActionBarLoadout.cs), [ActionBarLoadoutStorage](../Assets/Scripts/Runtime/Game/Input/ActionBar/ActionBarLoadoutStorage.cs) | Belegung beider Bars und ihr Textformat |
| [PlayerSpellInput](../Assets/Scripts/Runtime/Game/Input/PlayerSpellInput.cs) | hält die Belegung des Owners, löst Slots aus (`GetSlot`, `SetSlot`, `SwapSlots`, `TriggerSlot`; Ereignisse `SlotChanged`, `SlotTriggered`) |
| [ActionBarHUD](../Assets/Scripts/Runtime/Game/UI/ActionBarHUD.cs) | setzt die Anzeige zusammen: je Bar eine [ActionBarView](../Assets/Scripts/Runtime/Game/UI/ActionBar/ActionBarView.cs) aus [ActionSlotView](../Assets/Scripts/Runtime/Game/UI/ActionBar/ActionSlotView.cs) |
| [ActionBarSlotUpdater](../Assets/Scripts/Runtime/Game/UI/ActionBar/ActionBarSlotUpdater.cs) | Cooldowns je Frame; Anzahl, Zustand und Hervorhebung alle 0,2 s |
| [ActionSlotStateRules](../Assets/Scripts/Runtime/Game/UI/ActionBar/ActionSlotState.cs) | reine Regel: Prüfergebnis → Slot-Zustand |

Auslösen: Taste oder Linksklick auf den Slot. Eine Fähigkeit wird als Cast
angefragt, ein Item als Benutzung des ersten Inventar-Stapels dieses Templates
(bei 0 Stück lokal „You cannot use that.“, der Slot bleibt). Rechtsklick auf
einen Slot tut nichts. Der Server prüft weiterhin jede Anfrage selbst.

| Ziehen | Ergebnis |
|---|---|
| gelernte Fähigkeit aus dem Spellbook auf einen Slot | Slot hält die Fähigkeit (auch bei gesperrter Bar) |
| Inventar-Item mit `spell_1` auf einen Slot | Slot hält das Template; der Stapel bleibt im Inventar |
| Slot auf Slot (gleiche oder andere Bar) | tauschen bzw. verschieben |
| Slot nach außerhalb | Slot leeren |
| Slot bei gesperrter Bar | beginnt nicht; mit Shift doch |

Die Sperre („U“ / „L“ im freien zwölften Feld der unteren Bar) liegt in den
PlayerPrefs `Riftstorm.ActionBar.Locked`, je Rechner.

Slot-Zustände: der Owner prüft alle 0,2 s mit
`SpellCaster.ValidateIgnoringCooldowns` gegen das Ziel, das
`SpellCastTargeting.ResolvePrimaryTarget` wählt, also mit dem Code des Servers.

| Zustand | Anzeige |
|---|---|
| Ready | Icon ungetönt |
| OnCooldown (eigener Cooldown, GCD, Swing-Timer) | Sweep und Sekunden, unter 10 s mit Zehnteln |
| NoMana | blau |
| OutOfRange, TooClose, NoTarget (auch totes oder falsches Ziel) | rot |
| Unusable (tot, betäubt, stumm, fehlende Waffe, Item-Anzahl 0 …) | grau |
| ausgelöst | weißes Aufblitzen 0,14 s |
| laufender Cast dieser Fähigkeit; Auto-Attack des Waffenmodus bei laufendem Swing-Timer | goldener Rahmen |

Jeder Slot zeigt oben rechts die aktuelle Taste aus der Registry und bei Items
unten rechts die Summe aller Stapel. Der Cooldown eines Items ist der seines
Benutzungs-Spells. Was dem Owner nicht repliziert wird, erscheint als bereit;
der Server lehnt dann ab.

Speicher: PlayerPrefs `Riftstorm.ActionBar.Loadout.<name in Kleinbuchstaben>`,
nicht auf dem Server. Format `2|bar.slot.kind.id,...` (Bar 0 unten, 1 rechts;
Slot ab 0; `a` Fähigkeit, `i` Item), nur belegte Slots, z. B.
`2|0.0.a.81,0.1.a.82,1.3.i.4021`. Ein Text ohne `|` ist die frühere Kommaliste
und wird in die untere Bar gelesen. Ohne gespeicherte Belegung gilt die Start-Bar
(81, 82); nicht gelernte Fähigkeiten und nicht benutzbare Items werden beim
Laden entfernt.

Das [SpellbookHUD](../Assets/Scripts/Runtime/Game/UI/Spellbook/SpellbookHUD.cs)
(Aktion `ui.toggleSpellbook`, Vorgabe P) listet alle
ausführbaren Spells aus den Spell-Tabellen, die ein `abilities_tab` tragen: Tab 1
als Fähigkeiten, Tab 0 als Allgemein. Gelernte zeigen ihren Rang, nicht gelernte
sind ausgegraut und tragen „Learn“; nur gelernte lassen sich ziehen, auf einen
Slot beider Bars.

Teilt ein belegter Slot seine Taste mit `move.command` (Vorgabe: Slot 11 auf der
rechten Maustaste), castet im Tastatur-Schema jeder Druck
diesen Spell auf den Punkt unter dem Cursor (Skillshots und Boden-Spells ohne
Ziel-Reticle) und ersetzt damit Verfolgen und Auto-Attack. Bei
leerem Slot und im Maus-Schema gewinnt `move.command`. Ein per Maustaste
ausgelöster Slot feuert nie über dem HUD.

Stand der Action-Bars vom Abend des 2026-12-02: im Editor als Client über das
Modell, simulierte Tastendrücke und den UI-Baum geprüft (Belegung beider Bars,
Speicherformat, Tastenanzeige, Item-Anzahl und Item-Cooldown auf der rechten
Bar, rote Tönung ohne Ziel, keine Überlappung der HUD-Rechtecke bei 1920x1080).
Nicht ausgeführt: jede Ziehgeste, Klick auf einen Slot, Sperrknopf, Tooltips,
Rahmen während eines Casts, blaue Tönung, das Ausblenden der rechten Bar. Die
Korrektur, nach der ein Slot im Cooldown nicht mehr grau erscheint, ist nur
durch einen EditMode-Test gedeckt.

HUD-Klicks wirken nie in der Welt. [HudPointerProbe](../Assets/Scripts/Runtime/Game/UI/HudPointerProbe.cs)
fragt im Moment der Eingabe das UI-Toolkit-Panel unter dem Zeiger ab (kein
Hover-Zähler, kein Registrieren der HUDs);
[WorldPointerClaim](../Assets/Scripts/Runtime/Game/Input/WorldPointerClaim.cs)
bündelt das mit dem Anspruch des Boden-Loots unter dem Zeiger. Gesperrt sind
damit Auswählen und Abwählen, Bewegen, Verfolgen, Rechtsklick-Slot,
Bestätigen eines Bodenziels, Loot-Aufheben und Nametag-Klicks. Ein Rechtsdruck,
der auf dem HUD beginnt, bleibt bis zum Loslassen gesperrt; einer, der in der
Welt beginnt, steuert weiter, wenn der Zeiger ein Fenster kreuzt. Neue
Welt-Eingaben müssen `WorldPointerClaim.IsClaimed` prüfen. Implementiert am
2026-12-02, im laufenden Client ungeprüft. Inventar-Bedienung:
[Progression und Items](PROGRESSION_AND_ITEMS.md).

### Spell-Ausführung Und Spell-Grafik

SpellExecutor verteilt nur noch: Zielauflösung in SpellTargetResolver, je
Effekttyp ein Handler aus
[SpellEffectHandlers](../Assets/Scripts/Runtime/Game/Spells/Runtime/SpellEffectHandlers.cs)
(Dateien unter `Spells/Runtime/Effects`), Datenfeld-Regeln in
SpellEffectValueRules. Die Liste der ausführbaren Effekttypen und die
Handler-Tabelle werden beim Start und per Test gegeneinander geprüft.

Die Grafik-Pipeline (`Gameplay/Combat/Spells/Visuals`) spielt je Phase (Cast,
Flug, Einschlag, Boden, Aura) das Kit des Spells:

- Ebenen sind `.sa`-Animationen oder FLARE-Power-Sheets. Ein Kit nennt ein Sheet
  als `"power:<sheet>"` in `spranim`, `spranim_2` oder `directional_spranim`;
  die 42 Sheets liegen als JSON unter `StreamingAssets/powers`, die Bilder unter
  `Art/powers`. Sheets mit acht gezeichneten Richtungen folgen der Flugrichtung
  bzw. der Blickrichtung des Casters, alle anderen zeigen Richtung 0.
- Kit-Felder `power_scale` (sonst `scale` aus `powers/_settings.json`, 1/3) und
  `below_units` (Ebenen liegen unter allen Einheiten) sind Riftstorm-Ergänzungen.
- Aura-Kits spielen am Träger, solange die Aura hält
  ([UnitAuraVisuals](../Assets/Scripts/Runtime/Game/Combat/UnitAuraVisuals.cs) auf
  Spieler und NPC). Versatz-Ausdrücke wie `-height` und `-height/2` werden
  ausgewertet; `spranim_blend` 2 ist additiv, 3 Screen.
- Ein `go_kit` ohne Bodenziel spielt einmal zu Füßen des Casters. Das macht auch
  die Boden-Kits von 42 exportierten Spells erstmals sichtbar.
- Neun Sprite-Gruppen unter `Art/spells` hatten deckend schwarzen Hintergrund und
  wurden mit [black_to_alpha.py](../Tools/Scripts/art_tools/black_to_alpha.py) in
  echtes Alpha umgerechnet (361 Dateien; Originale unter
  `backup_stuff/art_originals`).
- Ohne Grafikgerät (Dedicated Server) wird kein Sheet gelesen.

Partikel (`psystem` eines Kits, Definitionen aus `_particles.json`, 43 Systeme)
simuliert seit dem 2026-12-02 eine eigene Portierung der Schleife des Vorbilds,
nicht mehr Unitys ParticleSystem:

- [ParticleSimulation](../Assets/Scripts/Runtime/Gameplay/Combat/Spells/Visuals/ParticleSimulation.cs)
  besitzt Emission, Bewegung und Lebensdauer (reine Klasse, höchstens 500
  Partikel je System, Emission pro Sekunde mit übertragenem Rest).
  [ParticleUnits](../Assets/Scripts/Runtime/Gameplay/Combat/Spells/Visuals/ParticleUnits.cs)
  hält die Einheiten: Quelle sind Bildschirmpixel mit Y nach unten, Radiant und
  Sekunden; Längen, Tempo und Beschleunigungen (Schwerkraft, radial, tangential)
  werden durch 64 geteilt und Y gedreht; Kantenlänge eines Partikels =
  `size * 0,5` Einheiten; Richtung 0 zeigt nach oben und wächst im Uhrzeigersinn;
  Farben sind vier Fließkommazahlen r, g, b, a; der Atlas hat 32-Pixel-Kacheln.
- [ParticleEmitterView](../Assets/Scripts/Runtime/Gameplay/Combat/Spells/Visuals/Runtime/ParticleEmitterView.cs)
  zeichnet ein Mesh je Emitter aus einem Pool unter „ParticleEmitters“;
  `CasterParticleSpawner.Spawn` gibt einen `ParticleEmitterHandle` zurück
  (`Stop`, `Resume`, `Release`). Additive Systeme nutzen den Shader der
  Spell-Sprites, die übrigen `Sprites/Default`.
- Partikel leben in Weltkoordinaten; Aura-Kits bewegen sie mit der Einheit
  (`MoveParticlesWithAnchor`). Ein Cast-System endet mit dem Cast, spätestens
  nach 8 s Emission; ein beendetes System geht in den Pool zurück.
- Vorher falsch und damit behoben: Material ohne Textur-Alpha (Quadrate), Größe
  und Tempo im falschen Maßstab, radiale und tangentiale Beschleunigung sowie
  Farb-, Alpha- und Größenstreuung nicht ausgewertet. Kit 192 nennt in `psystem`
  eine Sprite-Animation (Fehler der Originaldaten) und zeigt kein System.
- Ohne Grafikgerät wird nichts erzeugt.

Geprüft durch `ParticleSimulationTests` (37); der Projektinhaber hat die
Partikel am 2026-12-02 im Spiel gesehen und für richtig befunden. Nicht
geprüft: Build und Browser.

Geprüft durch `SpellVisualTests`, `PowerSheetTests`, `PowerSheetSpriteTests`,
`SpellDataOverlayTests` und `PowerSpellDataTests`; Größe, Anker, Sortierung und
Richtung im Flug hat am 2026-12-02 niemand im Spiel gesehen.

Kampfwerte und Formeln: [Kampf](COMBAT.md).

## HUD-Skalierung

Das HUD ist für 1920x1080 entworfen; alle Pixelwerte in `interface/*.json` und
im Code gelten für diese Fläche. Feste Fenstergrößen gibt es nicht:

- Beide PanelSettings (`TTargetFrameHUDPanel`, `ConnectScreenPanel`) stehen auf
  Scale With Screen Size, Reference Resolution 1920x1080, Match Mode Expand. Die
  Entwurfsfläche passt damit in jedes Fenster; bei anderem Seitenverhältnis wird
  die logische Fläche größer, nie kleiner. An Rändern verankerte Elemente bleiben
  an ihren Rändern.
- Nametags, Overhead-Balken und Schadenszahlen sind IMGUI und kennen keine
  PanelSettings. Sie multiplizieren ihre Maße mit
  [HudScale.Factor](../Assets/Scripts/Runtime/Game/UI/HudScale.cs), derselben
  Regel: `min(Breite/1920, Höhe/1080)`. Die Referenzauflösung steht deshalb an
  zwei Stellen und muss zusammen geändert werden.
- Im Browser füllt das Canvas das Fenster
  ([WebGL-Template](../Assets/WebGLTemplates/Riftstorm/index.html)); Unity gleicht
  die Renderauflösung laufend an.

Welt-Picking rechnet weiter in Bildschirmpixeln und ist davon unberührt.

## Chat Und Netzwerkdiagnose

Das Chatfenster unten links öffnet die Eingabe mit der Aktion `chat.toggle`
(Vorgabe Enter; bei offener Eingabe sendet sie) und schließt sie über die
Escape-Kette. `/1` wählt den voreingestellten World-Kanal, `/2` den Regionskanal
Falkenfurt; Text nach dem Kanalbefehl wird unmittelbar gesendet. Alle
Slash-Befehle, auch die beiden Kanäle, stehen in der Befehls-Registry; `/help`
listet sie nach Zugriffsstufe ([Progression und Items](PROGRESSION_AND_ITEMS.md)).
Normale Nachrichten laufen im zuletzt gewählten
Kanal über das eigene `PlayerIdentity` zum Server. Für Region-Nachrichten
bestimmt der Server die Empfänger anhand der Karte, auf der der Absender steht
(`WorldMaps.FindAt`): alle Spieler auf derselben Karte. Der Kanalname stammt
noch von der früheren Startregion. Das ist noch kein Regions- oder Instanzsystem: getrennte
Karten mit überlappenden Koordinaten benötigen eine eigene autoritative
Zuordnung. Der Server verwendet den replizierten Spielernamen, begrenzt
Nachrichten auf 200 Zeichen und 509 UTF-8-Bytes und drosselt sie kanalübergreifend
auf eine Nachricht pro 0,5 Sekunden. Es gibt
keine serverseitige Historie oder nachträgliche Zustellung; der lokale ConsoleLog
bleibt wie bisher über Szenenwechsel erhalten.

Im Editor und Development-Build startet auf Clients automatisch der Runtime Net
Stats Monitor aus Multiplayer Tools: RTT, gesendete/empfangene Bytes und Pakete.
Er ist keine FPS- oder Ursachenanalyse; für CPU-/GPU-Spitzen den Unity Profiler
verwenden. Der Monitor läuft nicht im regulären Release oder auf einem Server.
Ein lokaler Server-/Client-Roundtrip und die Anzeige des Monitors wurden am
2026-11-29 geprüft; Verteilung an einen zweiten Client bleibt zu prüfen.

## Nachweisgrenzen

Dieser Überblick basiert auf den genannten Ownern, Asmdefs und dem Szenenfluss.
Er ist kein semantischer Komplettaudit aller Combat-, Auth- oder Backend-Pfade.
Offene und verifizierte Zustände: [Projektstatus](PROJECT_STATUS.md).

Reviewed: 2026-12-03 (Regeldateien, Overlay-Bestand samt Händler- und Loot-Overlay, Adresse des Konto-Dienstes für den Game-Server, Slot-Zahl der unteren Action-Bar, Absatz zu Konten und Speicherstand; PvP-, Taschen-, Fenster-, Händler- und Social-Komponenten, die Aktionen Interact (F) und Social (O) und der Interact-Cursor sind hier nicht beschrieben, siehe Kampf und Progression); 2026-12-02 (Start und Charakter, Zugriffsstufen, datengetriebene Regeln, Stat-Katalog, NPC-Aufbau, Steuerung, Eingabe-Aktionen, Escape-Kette und Spielmenü, Action-Bars, Spellbook, HUD-Klicksperre, Spell-Ausführung und -Grafik, Partikel, Schadenszahlen, Parallax; außerdem Karten, NPC-Sichtbarkeit, Overlay, Regionskanal); 2026-12-01 (Renderpipeline und Frame-Pacing); 2026-11-30 (Bootstrap, Assemblies, Transport und HUD-Skalierung; übrige Abschnitte 2026-11-01)