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

Welt-, Gebäude-, Dach- und Detailgrafiken sind von den unsichtbaren Kollisionszellen
getrennt. FLARE-Richtung ist Datenzustand; Sprite-Roots werden nicht dafür verkippt.
Weitere Verträge: [Map](ISOMETRIC_MAP.md), [Animation](ANIMATION.md).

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
Escape. `/1` wählt den voreingestellten World-Kanal, `/2` die Startregion
Falkenfurt; Text nach dem Kanalbefehl wird unmittelbar gesendet. Andere
Slash-Befehle bleiben lokal. Normale Nachrichten laufen im zuletzt gewählten
Kanal über das eigene `PlayerIdentity` zum Server. Für Region-Nachrichten
bestimmt der Server die Empfänger anhand ihrer Position auf der vorhandenen
Startkarten-Tilemap. Das ist noch kein Regions- oder Instanzsystem: getrennte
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

Reviewed: 2026-11-30 (Bootstrap, Assemblies, Transport, Steuerung, Action-Bar, Spellbook und HUD-Skalierung; übrige Abschnitte 2026-11-01)