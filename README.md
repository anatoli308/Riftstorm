# Riftstorm

Isometrisches 2D-MMORPG/ARPG in Unity mit FLARE-Grafiken, datengetriebenem Kampf
und serverautoritativen Multiplayer-Intentionen. Die aktuelle Karte ist eine
endliche Startregion, keine bereits gestreamte persistente MMO-Welt.

## Stack

| Bereich | Stand aus den Projektdateien |
|---|---|
| Unity | 6000.3.8f1 |
| Rendering | Universal Render Pipeline 17.3.0 |
| Networking | Netcode for GameObjects 2.11.2 |
| Server | Dedicated Server 2.0.2 |
| Input | Input System 1.18.0 |
| Assets | Addressables 2.8.1 |
| Tiles | 2D Tilemap 1.0.0 / Tilemap Extras 6.0.3 |
| Tests | Unity Test Framework 1.6.0 |

Quellen: [manifest.json](Packages/manifest.json),
[packages-lock.json](Packages/packages-lock.json),
[ProjectVersion](ProjectSettings/ProjectVersion.txt).

## Einstieg

1. Das Projekt mit der angegebenen Unity-Version öffnen und Pakete auflösen lassen.
2. Über [Boot](Assets/Scenes/Boot.unity) starten. Boot hält die langlebigen Manager;
	Clients wechseln ins Metagame, Server laden Game über den vorhandenen NGO-Fluss.
3. Den bestehenden Server-/Client-Workflow verwenden. Host ist derzeit nicht
	offiziell unterstützt; Play Mode in Game allein ersetzt den Bootstrap nicht.
4. Die Karte in [Game](Assets/Scenes/Game.unity) bearbeiten. Regeneration ersetzt
	bewusst die generierten Map-Layer; vorher sichern. Details: [Map](docs/ISOMETRIC_MAP.md).

## Architektur

- Szenen-MVC mit BaseApplication, Model, View und Controller.
- CRTP-State-Machines und typisierte Events koordinieren Manager und Übergänge.
- Manager besitzen Zustand, Loader laden JSON/Assets, Applier wenden Daten an.
- ApplicationEntryPoint registriert Engine-Services in Awake. Katalog-Preloads
  laufen teilweise asynchron; Registrierung bedeutet nicht vollständige Bereitschaft.
- Clients senden Intentionen. Server entscheidet Gameplay; Owner predicten und
  reconciliieren, Remote-Clients interpolieren.
- Gameplay verwendet XY/Physics2D. Z und Isometric Z As Y dienen der Darstellung.

Details: [Architektur](docs/ARCHITECTURE.md) und [aktueller Status](docs/PROJECT_STATUS.md).

## Dokumentation Und Copilot

- [Dokumentationsindex](docs/README.md): aktuelle Systemverträge und Setup.
- [Copilot-Einstieg](.github/copilot-instructions.md): passende Entwicklungsregeln.
- [Referenzindex](referenzen/README.md): ältere Notizen und datierte Audits.
- [Unity MCP](docs/UNITY_MCP.md): lokale Editor-Anbindung und Sicherheitsgrenzen.
- [Pflegeablauf](docs/AI_WORKFLOW.md): Prompt-Vorlagen, Checks und CI.

Die Schadensformeln der früheren README stehen unverändert als historische Notiz
in [Legacy-Formeln](docs/LEGACY_STATS.md); sie sind kein heutiger Komplettaudit.

Reviewed: 2026-11-01