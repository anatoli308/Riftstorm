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
Services und beginnt Katalog-Preloads. Manche Loads werden nicht gemeinsam awaited;
ein einheitliches Ready-Gate ist damit nicht belegt. Die Rollenlogik startet separat
über den Runtime-Initialize-Pfad. Server laden Game nach erfolgreichem Start über
NGO, Clients laden Metagame. Host ist in diesem Einstieg nicht offiziell unterstützt.

## Abhängigkeiten

Die Assemblies trennen Core, Gameplay, Management, ApplicationLifecycle, Networking,
Game und Metagame. Game und Metagame haben getrennte MVC-Owner und referenzieren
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

## Nachweisgrenzen

Dieser Überblick basiert auf den genannten Ownern, Asmdefs und dem Szenenfluss.
Er ist kein semantischer Komplettaudit aller Combat-, Auth- oder Backend-Pfade.
Offene und verifizierte Zustände: [Projektstatus](PROJECT_STATUS.md).

Reviewed: 2026-11-01