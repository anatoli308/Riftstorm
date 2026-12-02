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

ApplicationEntryPoint bleibt mit DontDestroyOnLoad bestehen. Awake registriert
Services, indexiert Texturen und Sounds und beginnt die Katalog-Preloads. Im
Browser geschieht das Indexieren erst nach dem Content-Preload im
Runtime-Initialize-Pfad (siehe [Web-Build](WEB_BUILD.md)). Die Rollenlogik startet
über denselben Pfad. Die asynchronen Kataloge werden weiterhin nicht gemeinsam
awaited; ein einheitliches Ready-Gate für sie ist damit nicht belegt. Server laden Game
nach erfolgreichem Start über NGO, Clients laden Metagame. Host ist in diesem
Einstieg nicht offiziell unterstützt. Der Transport ist WebSocket für alle Rollen.

## Start Und Charakter

Der Metagame-Screen ist ein Charakter-Formular (Name, Körper, Kopf, Klasse,
Server), kein bloßer Connect-Screen mehr. Die Auswahl ist ein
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
   zu einem Charakter der Stufe 1 mit Klasse und Startgegenständen.
   [PlayerIdentity](../Assets/Scripts/Runtime/Game/Player/PlayerIdentity.cs)
   repliziert Name, Geschlecht und Kopf; jeder Client baut den Körper aus dem
   Ordner des Geschlechts. Das Prefab trägt keine Standardausrüstung mehr.

Regeln, Payload und Startausrüstung: [Progression und Items](PROGRESSION_AND_ITEMS.md).
Implementiert am 2026-12-02; der Ablauf gegen einen echten Server ist ungeprüft.

## Datengetriebene Regeln

Balance-Zahlen liegen in StreamingAssets, nicht im Code: `combat/formulas.json`,
`npc/_scaling.json`, `progression/*.json`, `items/_drop_rules.json`. Statische
Loader lesen sie vor der ersten Szene über RuntimeContent (im Browser nach dem
Boot-Preload) in unveränderliche Einstellungen mit einem Zugriffspunkt
(`CombatTuning.Current`, `NpcTuning.Current`, `ProgressionRules.Current`,
`DropRules.Current`); reine Regeln und Tests berühren keine Datei.
[TuningJson](../Assets/Scripts/Runtime/Core/Configuration/TuningJson.cs) liest
das gemeinsame Format. Die reinen Progression-Regeln und ihr Loader liegen in der
Gameplay-Assembly, die Netzwerk-Komponenten in Game. Server und Clients lesen
jeweils ihre eigene Kopie; ein Abgleich der Dateien findet nicht statt.

Exportierte Tabellen bleiben unverändert. Riftstorm-eigene Einträge stehen in
Overlay-Dateien daneben und werden beim Laden nach Schlüssel ergänzt oder
ersetzt ([SpellDataOverlay](../Assets/Scripts/Runtime/Gameplay/Combat/Spells/SpellDataOverlay.cs),
[NpcTemplateOverlay](../Assets/Scripts/Runtime/Game/Npc/NpcTemplateOverlay.cs)):
`spells/_templates_riftstorm.json`, `_visuals_riftstorm.json`,
`_visual_kits_riftstorm.json` und `npc/_templates_riftstorm.json`. Spell- und
Kit-Ids 1000..1999 sind für Riftstorm reserviert. Stand 2026-12-02: 23
Fähigkeiten (1001..1023) und 25 NPC-Teilzeilen; nur zwei dieser NPC-Templates
(Antipede 97, Fasthorn 91) stehen auf einer Karte.

## Abhängigkeiten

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

Tab wählt reihum die nächste lebende feindliche Einheit (Fraktion Hostile), die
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
des Metagame-Screens gewählt:

- Tastatur (Standard): W/A/S/D nach Tastenposition, Bildschirm-oben ist Welt-+Y.
  Boden-Klicks bewegen nicht. Eine gehaltene Bewegungstaste bricht Follow und
  Auto-Attack ab. Während eines Casts entscheidet der Spell: die meisten Casts
  mit Zauberzeit bricht der Server bei Bewegung ab; fünfzehn (darunter Ranged
  Attack) halten die Figur stattdessen am Ort, und der Owner sendet so lange
  keine Bewegung (siehe [Kampf](COMBAT.md)).
- Maus: Rechtsklick auf den Boden läuft zum Punkt, gehaltene Taste zieht nach.

In beiden Schemata verfolgt ein Rechtsklick auf einen Gegner das Ziel und löst
den Auto-Attack aus. Ohne registrierten Service (Szene ohne Boot) gilt Tastatur.

### Action-Bar Und Spellbook

[PlayerSpellInput](../Assets/Scripts/Runtime/Game/Input/PlayerSpellInput.cs) hält
die Belegung des Owners: zehn Hotkey-Slots (Tasten 1 bis 0) und ganz rechts den
Rechtsklick-Slot. Die Belegung liegt lokal in den PlayerPrefs je Charaktername
(`Riftstorm.ActionBar.Loadout.<name>`), nicht auf dem Server; ohne gespeicherte
Belegung gilt die Start-Bar der Klasse, und nicht gelernte Spells werden
entfernt. Der Server prüft weiterhin jeden Cast selbst.

Das [SpellbookHUD](../Assets/Scripts/Runtime/Game/UI/Spellbook/SpellbookHUD.cs)
(Taste P, einstellbar in `interface/spellbook_config.json`) listet alle
ausführbaren Spells aus den Spell-Tabellen, die ein `abilities_tab` tragen: Tab 1
als Fähigkeiten, Tab 0 als Allgemein. Gelernte zeigen ihren Rang, nicht gelernte
sind ausgegraut und tragen „Learn“; nur gelernte lassen sich ziehen. Ein Spell
wird mit gedrückter linker Maustaste auf einen Slot der
[ActionBarHUD](../Assets/Scripts/Runtime/Game/UI/ActionBarHUD.cs) gezogen. In der
Bar tauscht Ziehen zwei Slots; Loslassen außerhalb leert den Slot.

Ist der Rechtsklick-Slot belegt, castet im Tastatur-Schema jeder Rechtsklick
diesen Spell auf den Punkt unter dem Cursor (Skillshots und Boden-Spells ohne
Ziel-Reticle) und ersetzt damit Verfolgen und Auto-Attack per Rechtsklick. Bei
leerem Slot und im Maus-Schema bleibt der Rechtsklick wie oben beschrieben.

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

Das Chatfenster unten links öffnet die Eingabe mit Enter und schließt sie mit
Escape. `/1` wählt den voreingestellten World-Kanal, `/2` den Regionskanal
Falkenfurt; Text nach dem Kanalbefehl wird unmittelbar gesendet. Andere
Slash-Befehle bleiben lokal. Normale Nachrichten laufen im zuletzt gewählten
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

Reviewed: 2026-12-02 (Start und Charakter, datengetriebene Regeln, NPC-Aufbau, Steuerung, Action-Bar, Spellbook, HUD-Klicksperre, Spell-Ausführung und -Grafik, Parallax; außerdem Karten, NPC-Sichtbarkeit, Overlay, Regionskanal); 2026-12-01 (Renderpipeline und Frame-Pacing); 2026-11-30 (Bootstrap, Assemblies, Transport und HUD-Skalierung; übrige Abschnitte 2026-11-01)