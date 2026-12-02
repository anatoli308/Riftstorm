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
| Sprite-Layer / Owner-Kamera | [GamePlayerBootstrap](../Assets/Scripts/Runtime/Game/Bootstrap/GamePlayerBootstrap.cs) |

ApplicationEntryPoint bleibt mit DontDestroyOnLoad bestehen. Awake registriert
Services, indexiert Texturen und Sounds und beginnt die Katalog-Preloads. Im
Browser geschieht das Indexieren erst nach dem Content-Preload im
Runtime-Initialize-Pfad (siehe [Web-Build](WEB_BUILD.md)). Die Rollenlogik startet
über denselben Pfad. Die asynchronen Kataloge werden weiterhin nicht gemeinsam
awaited; ein einheitliches Ready-Gate für sie ist damit nicht belegt. Server laden Game
nach erfolgreichem Start über NGO, Clients laden Metagame. Host ist in diesem
Einstieg nicht offiziell unterstützt. Der Transport ist WebSocket für alle Rollen.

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
auf dem Bildschirm und höchstens 30 Einheiten entfernt ist; freundliche NPCs und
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
  Auto-Attack ab und läuft während eines Casts weiter, sodass der Server Casts mit
  Zauberzeit wie bei jeder Bewegung abbricht.
- Maus: Rechtsklick auf den Boden läuft zum Punkt, gehaltene Taste zieht nach.

In beiden Schemata verfolgt ein Rechtsklick auf einen Gegner das Ziel und löst
den Auto-Attack aus. Ohne registrierten Service (Szene ohne Boot) gilt Tastatur.

### Action-Bar Und Spellbook

[PlayerSpellInput](../Assets/Scripts/Runtime/Game/Input/PlayerSpellInput.cs) hält
die Belegung des Owners: zehn Hotkey-Slots (Tasten 1 bis 0) und ganz rechts den
Rechtsklick-Slot. Die Belegung liegt lokal in den PlayerPrefs, nicht auf dem
Server; das Inspector-Array ist nur die Startbelegung. Der Server prüft weiterhin
jeden Cast selbst.

Das [SpellbookHUD](../Assets/Scripts/Runtime/Game/UI/Spellbook/SpellbookHUD.cs)
(Taste P, einstellbar in `interface/spellbook_config.json`) listet alle Spells aus
`spells/_templates.json`, die ein `abilities_tab` tragen: Tab 1 als Fähigkeiten,
Tab 0 als Allgemein. Es gibt kein Lern-System, jeder Spieler sieht alle. Ein Spell
wird mit gedrückter linker Maustaste auf einen Slot der
[ActionBarHUD](../Assets/Scripts/Runtime/Game/UI/ActionBarHUD.cs) gezogen. In der
Bar tauscht Ziehen zwei Slots; Loslassen außerhalb leert den Slot.

Ist der Rechtsklick-Slot belegt, castet im Tastatur-Schema jeder Rechtsklick
diesen Spell auf den Punkt unter dem Cursor (Skillshots und Boden-Spells ohne
Ziel-Reticle) und ersetzt damit Verfolgen und Auto-Attack per Rechtsklick. Bei
leerem Slot und im Maus-Schema bleibt der Rechtsklick wie oben beschrieben.

Welt-Klicks prüfen nicht, ob der Zeiger über einem HUD-Element liegt: ein Klick
auf Spellbook, Inventar oder Action-Bar wirkt zusätzlich in der Welt.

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

Reviewed: 2026-12-02 (Karten, NPC-Sichtbarkeit, Overlay, Regionskanal); 2026-12-01 (Renderpipeline und Frame-Pacing); 2026-11-30 (Bootstrap, Assemblies, Transport, Steuerung, Action-Bar, Spellbook und HUD-Skalierung; übrige Abschnitte 2026-11-01)