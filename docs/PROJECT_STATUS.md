# Aktueller Projektstatus

Status beschreibt überprüfbare Implementierung, nicht automatisch getestetes Gameplay.

| System | Implementiert / belegt | Verifikation / Grenzen |
|---|---|---|
| Bootstrap | Awake-Service-Registrierung, persistenter EntryPoint, Boot/Metagame/Game-Fluss | Editor-Start als Client und als Server am 2026-11-30 geprüft; kein Standalone-Starttest |
| Web-Build | Browser-Client über WebSockets, Content per HTTP, Art-Kopie und Content-Index im Build-Schritt, Build-Menü für Web-Client, Windows-Client und Windows-Server ([Web-Build](WEB_BUILD.md)) | Development-Builds am 2026-11-30 über das Menü gebaut; Browser-Client lokal in Chromium mit dem Dedicated-Server-Build verbunden und die Game-Szene betreten; Grenzen siehe unten |
| Bewegung | Server-Commands, Owner-Prediction/Replay, Remote-Interpolation, XY-Wandsweeps | Echter Player-Prefab-Simulationspfad für Hoch/Runter, Wandkontakt-Freigabe/Gleiten und acht FLARE-Richtungen geprüft; Live-Multiplayer offen |
| Map | 192x192 Region mit Hausansichten, Wäldern, Dorfobjekten, Brücken und weichen Terrain-Overlays | 36.864 Bodenzellen, 15 freie Spawns, 33.566 verbundene begehbare Zellen, Hauptwege/Brücken, Kantenpixel und Gebäude-Sweep geprüft |
| Rendering | Orthografische XY-Kamera, FLARE-Layer, Y-Sortierung und getrennte Map-Layer | Dorf-/Gesamtvorschau gerendert; kein kompletter Combat-Playtest |
| Kampf / Equipment / Spells | Bestehende datengetriebene Runtime und Netcode-Pfade | Ältere Audits sind Quellen, kein heutiger Vollständigkeitsnachweis |
| Chat | `/1 World` und `/2 Falkenfurt`, serverseitige Filterung anhand der Startkartenfläche | Zehn EditMode-Tests am 2026-11-29 bestanden; Region-Routing mit mehreren Clients offen |
| Tests | Python-Importer-Tests und gezielte Unity-EditMode-Tests für Chat und Content-Index vorhanden | Kein Ersatz für Multiplayer-Tests |
| Copilot-Pflege | Thematisch getrennte Regeln, aktuelle Docs, historische Referenztrennung | 5 Regressionstests, 18 Dokumente und strikte Pylance-Diagnostik geprüft; kein semantischer Komplettaudit |
| Unity MCP | Laufende Riftstorm-Editorverbindung | Native Console-/Menü- und Custom-Tool-Aufrufe erfolgreich; Instanz und Editorzustand gelesen |

## Nicht Als Fertig Behandeln

- Fixed-Tick-Migration der autoritativen Simulation.
- Live-Multiplayer-Verifikation der umgestellten XY-/Physics2D-Pfade.
- Persistente Charakter-/Weltzustände oder echtes Chunk-/Region-Streaming.
- Betretbare Dorfinteriors, Quests und vollständige NPC-Dorfinteraktionen.
- Vollständige Combat-/Spell-Abdeckung aus einem historischen Audit ableiten.
- Web-Client im Internet: HTTPS/`wss`, Release-Build, Hosting und Ladezeiten über
  eine echte Leitung sind ungeprüft.

Für Persistenz und Streaming wurde hier kein umfassender Repository-Beweis geführt;
sie sind ausdrücklich nicht als fertig verifiziert, nicht pauschal als überall absent.

## Evidenz

- [Map-Vertrag und Checks](ISOMETRIC_MAP.md).
- [Owner und Szenenfluss](ARCHITECTURE.md).
- [Datiertes Quellenmaterial](../referenzen/README.md).
- Lokale Logs/Previews sind generierte Evidenz und werden nicht als Quellcode gepflegt.
- Der Gameplay-Build blieb nach der MCP-Paketinstallation erfolgreich. Der neue
	GitHub-Workflow ist lokal vorbereitet, aber noch nicht auf GitHub ausgeführt.
- Web-Build 2026-11-30: WebGL-Development-Build erfolgreich (IL2CPP, Rolle Client).
	Im Browser von `127.0.0.1` geladen: Content-Index, 3.229 Anfragen, alle mit
	Status 200; Item-, Affix- und Spell-Tabellen deserialisiert; Verbindung zu
	`ws://127.0.0.1:7777`, zuerst gegen den Editor in der Server-Rolle, dann gegen
	den Windows-Dedicated-Server-Build (Mono, Rolle Server, kein Art-Ordner, Log
	ohne Ausnahme); Game-Szene mit Karte, Spieler-Atlas, HUD, Icons und Fonts
	gerendert. Der erste Server-Lauf warf beim Spieler-Spawn eine Ausnahme im
	`GroundTargetPicker` (kein Shader im Server-Build); behoben und erneut geprüft.
	Nicht geprüft: Kampf, Spells und Sounds im Browser, mehrere Clients,
	Windows-Client-Build, Release-Builds, andere Browser als Chromium.

Reviewed: 2026-11-30 (Bootstrap, Web-Build, Tests; übrige Zeilen 2026-11-01)