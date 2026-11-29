# Aktueller Projektstatus

Status beschreibt überprüfbare Implementierung, nicht automatisch getestetes Gameplay.

| System | Implementiert / belegt | Verifikation / Grenzen |
|---|---|---|
| Bootstrap | Awake-Service-Registrierung, persistenter EntryPoint, Boot/Metagame/Game-Fluss | Owner und BuildSettings gelesen; kein heutiger kompletter Starttest |
| Bewegung | Server-Commands, Owner-Prediction/Replay, Remote-Interpolation, XY-Wandsweeps | Echter Player-Prefab-Simulationspfad für Hoch/Runter, Wandkontakt-Freigabe/Gleiten und acht FLARE-Richtungen geprüft; Live-Multiplayer offen |
| Map | 192x192 Region mit Hausansichten, Wäldern, Dorfobjekten, Brücken und weichen Terrain-Overlays | 36.864 Bodenzellen, 15 freie Spawns, 33.566 verbundene begehbare Zellen, Hauptwege/Brücken, Kantenpixel und Gebäude-Sweep geprüft |
| Rendering | Orthografische XY-Kamera, FLARE-Layer, Y-Sortierung und getrennte Map-Layer | Dorf-/Gesamtvorschau gerendert; kein kompletter Combat-Playtest |
| Kampf / Equipment / Spells | Bestehende datengetriebene Runtime und Netcode-Pfade | Ältere Audits sind Quellen, kein heutiger Vollständigkeitsnachweis |
| Chat | `/1 World` und `/2 Falkenfurt`, serverseitige Filterung anhand der Startkartenfläche | Zehn EditMode-Tests am 2026-11-29 bestanden; Region-Routing mit mehreren Clients offen |
| Tests | Python-Importer-Tests und gezielte Unity-EditMode-Tests für Chat vorhanden | Kein Ersatz für Multiplayer-Tests |
| Copilot-Pflege | Thematisch getrennte Regeln, aktuelle Docs, historische Referenztrennung | 5 Regressionstests, 18 Dokumente und strikte Pylance-Diagnostik geprüft; kein semantischer Komplettaudit |
| Unity MCP | Laufende Riftstorm-Editorverbindung | Native Console-/Menü- und Custom-Tool-Aufrufe erfolgreich; Instanz und Editorzustand gelesen |

## Nicht Als Fertig Behandeln

- Fixed-Tick-Migration der autoritativen Simulation.
- Live-Multiplayer-Verifikation der umgestellten XY-/Physics2D-Pfade.
- Persistente Charakter-/Weltzustände oder echtes Chunk-/Region-Streaming.
- Betretbare Dorfinteriors, Quests und vollständige NPC-Dorfinteraktionen.
- Vollständige Combat-/Spell-Abdeckung aus einem historischen Audit ableiten.

Für Persistenz und Streaming wurde hier kein umfassender Repository-Beweis geführt;
sie sind ausdrücklich nicht als fertig verifiziert, nicht pauschal als überall absent.

## Evidenz

- [Map-Vertrag und Checks](ISOMETRIC_MAP.md).
- [Owner und Szenenfluss](ARCHITECTURE.md).
- [Datiertes Quellenmaterial](../referenzen/README.md).
- Lokale Logs/Previews sind generierte Evidenz und werden nicht als Quellcode gepflegt.
- Der Gameplay-Build blieb nach der MCP-Paketinstallation erfolgreich. Der neue
	GitHub-Workflow ist lokal vorbereitet, aber noch nicht auf GitHub ausgeführt.

Reviewed: 2026-11-01