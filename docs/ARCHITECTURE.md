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

Reviewed: 2026-11-30 (Bootstrap, Assemblies und Transport; übrige Abschnitte 2026-11-01)