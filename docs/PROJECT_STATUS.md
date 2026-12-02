# Aktueller Projektstatus

Status beschreibt überprüfbare Implementierung, nicht automatisch getestetes Gameplay.

| System | Implementiert / belegt | Verifikation / Grenzen |
|---|---|---|
| Bootstrap | Awake-Service-Registrierung, persistenter EntryPoint, Boot/Metagame/Game-Fluss | Editor-Start als Client und als Server am 2026-11-30 geprüft; kein Standalone-Starttest |
| Web-Build | Browser-Client über WebSockets, Content per HTTP, Art-Kopie und Content-Index im Build-Schritt, Build-Menü für Web-Client, Windows-Client, Windows- und Linux-Server ([Web-Build](WEB_BUILD.md)) | Development- und Release-Builds am 2026-11-30 über das Menü gebaut; Browser-Client lokal in Chromium mit dem Dedicated-Server-Build verbunden und die Game-Szene betreten; Grenzen siehe unten |
| HUD-Skalierung | PanelSettings Scale With Screen Size 1920x1080 (Expand), IMGUI-Overlays über `HudScale`, fensterfüllendes Web-Canvas ([Architektur](ARCHITECTURE.md)) | Action-Bar im Browser bei fünf Fenstergrößen per Pixelvergleich geprüft (siehe Evidenz); Nametags und Schadenszahlen nicht geprüft |
| Distribution | Version aus den Player Settings, Versionsabgleich bei der Verbindung, Release-Upload nach MinIO, Deploy-Skript und systemd-Service auf dem Game-Host ([Distribution](DISTRIBUTION.md)) | Siehe Evidenz |
| Bewegung | Server-Commands, Owner-Prediction/Replay, Remote-Interpolation, XY-Wandsweeps; Steuerung per W/A/S/D (Standard) oder Rechtsklick, wählbar im Settings-Panel | Echter Player-Prefab-Simulationspfad für Hoch/Runter, Wandkontakt-Freigabe/Gleiten und acht FLARE-Richtungen geprüft; beide Steuerungsschemata am 2026-11-30 mit zwei Clients am Dedicated Server geprüft (siehe Evidenz); Wandsweep am 2026-12-01 korrigiert (Spieler konnte in Hindernissen stecken bleiben), drei EditMode-Tests und Laufprüfung auf der Karte; Kampf im Tastatur-Schema offen |
| Map | 27 Karten als Prefabs aus den Original-Kartendateien, 13 davon in der Game-Szene; Kartenwechsel über Durchgänge als Teleport des Servers ([Maps](ISOMETRIC_MAP.md)) | Am 2026-12-02: 40 von 40 Kartenprüfungen bestanden, Pixelvergleich mit Referenz-Renderer auf drei Karten, Kartenwechsel im Editor als Host geprüft; nicht mit entferntem Client, keine Instanzen, keine Truhen, Wegpunkte oder Zonennamen |
| NPCs | 817 Original-Spawns als Flare_NPC in den Karten-Prefabs; serverseitige Sichtbarkeit nach Entfernung; Lebensbalken nur für Ziel oder Gegner im Kampf; Reichweiten in Kartenzellen ([Architektur](ARCHITECTURE.md), [Kampf](COMBAT.md)) | Am 2026-12-02 im Editor geprüft: Verbindung als Client, Aggro und Nahkampf-Abstand als Host; zweiter Client, Late Join und ein ganzer Kampf offen |
| Rendering | Orthografische XY-Kamera, FLARE-Layer, Y-Sortierung und getrennte Map-Layer; Stufe PC ohne SSAO, Depth- und Opaque-Kopie, Client mit vSync ([Architektur](ARCHITECTURE.md)) | Renderkosten am 2026-12-01 im Editor gemessen, auch mit der Karte fanadin und 22 sichtbaren NPCs; nicht in einem Build und nicht auf einer integrierten GPU; Kartenbilder unkomprimiert (rund 317 MiB); kein kompletter Combat-Playtest |
| Kampf / Equipment / Spells | Datengetriebene Runtime und Netcode-Pfade; Formeln und Stat-Auswertung am 2026-11-30 gegen den Dreadmyst-Server abgeglichen ([Kampf](COMBAT.md)) | 17 EditMode-Tests der Formeln bestanden; kein Kampf im laufenden Spiel geprüft; Regeneration und Angriffstempo ohne Wirkung (siehe Kampf-Dokument) |
| Action-Bar / Spellbook | Spellbook-Overlay (Taste P), Belegung per Drag-and-drop, Rechtsklick-Slot, lokale Speicherung ([Architektur](ARCHITECTURE.md)) | Im Editor-Client und im Browser-Client am Dedicated Server geprüft (siehe Evidenz) |
| Chat | `/1 World` und `/2 Falkenfurt`, serverseitige Filterung auf die Karte des Absenders | Zehn EditMode-Tests am 2026-11-29 bestanden; Region-Routing mit mehreren Clients offen |
| Tests | Python-Tests für Importer, Doku-Checks und Distribution; Unity-EditMode-Tests für Chat, Content-Index, Kampf-Formeln, Verbindungs-Handshake, HUD-Maßstab, Kartenformat, Kartenwechsel und Wandsweep (57 am 2026-12-02 bestanden) | Kein Ersatz für Multiplayer-Tests |
| Copilot-Pflege | Thematisch getrennte Regeln, aktuelle Docs, historische Referenztrennung | 5 Regressionstests, 18 Dokumente und strikte Pylance-Diagnostik geprüft; kein semantischer Komplettaudit |
| Unity MCP | Laufende Riftstorm-Editorverbindung | Native Console-/Menü- und Custom-Tool-Aufrufe erfolgreich; Instanz und Editorzustand gelesen |

## Nicht Als Fertig Behandeln

- Fixed-Tick-Migration der autoritativen Simulation.
- Live-Multiplayer-Verifikation der umgestellten XY-/Physics2D-Pfade.
- Persistente Charakter-/Weltzustände oder echtes Chunk-/Region-Streaming.
- Betretbare Dorfinteriors, Quests und vollständige NPC-Dorfinteraktionen.
- Dungeon-Instanzen mit Gruppengröße und Levelgrenze, Truhen, Wegpunkte und
  Zonen-/Gebietsnamen; vierzehn Karten-Prefabs ohne Zugang in der Szene.
- Die Karten im Web- oder Standalone-Build und auf dem Laptop:
  Downloadgröße, Speicher und Ladezeit sind ungemessen.
- Spell- und Waffenreichweiten der Spieler in Kartenzellen (siehe Kampf).
- Vollständige Combat-/Spell-Abdeckung aus einem historischen Audit ableiten.
- Web-Client im Internet: Release-Build auf anderen Browsern als Chromium und
  Ladezeiten über eine echte Leitung sind ungeprüft.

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
	Nicht geprüft: Kampf, Spells und Sounds im Browser, zwei Browser-Clients
	gleichzeitig, Windows-Client-Build, Release-Builds, andere Browser als Chromium.
- Steuerung 2026-11-30: Browser-Client und Editor-Client gleichzeitig am
	Dedicated-Server-Build. Tastatur-Schema: D zwei Sekunden gehalten bewegt die
	Browser-Figur von x=1,50 auf x=9,39, abgelesen am zweiten Client; im Editor
	W+A diagonal, Owner- und Server-Position nach dem Loslassen identisch.
	Maus-Schema: D bewegt nicht, Rechtsklick auf den Boden bewegt. Die Auswahl
	übersteht ein Neuladen der Seite. Nicht geprüft: Rechtsklick-Angriff, Casts
	und Chat-Eingabe im Tastatur-Schema.
- Action-Bar und Spellbook 2026-11-30, jeweils am Dedicated-Server-Build. Im
	Editor-Client: P öffnet und schließt das Spellbook mit 91 Spells; Ziehen aus
	dem Spellbook belegt den Rechtsklick-Slot und schreibt die PlayerPrefs; in
	der Bar tauscht Ziehen zwei Slots, Loslassen außerhalb leert den Slot; ein
	Rechtsklick castete den Spell des Rechtsklick-Slots dreimal (Mana 100 auf 76).
	Im neu gebauten Web-Client (Chromium): P, Ziehen auf den Rechtsklick-Slot und
	auf Slot 1, Rechtsklick-Cast mit Mana-Abzug, Buff und Cooldown-Anzeige. Der
	Server-Build stammt von vor den Kampf-Änderungen. Nicht geprüft: Skillshot
	und Boden-Spell über den Rechtsklick-Slot gegen ein Ziel, das Spellbook bei
	anderen Auflösungen. Im 960x600-Canvas überdeckt es das Chatfenster.
- Kampf 2026-11-30: 33 EditMode-Tests bestanden, davon 17 für die
	Kampf-Formeln. Kein Kampf im laufenden Spiel geprüft; auf dem Testserver
	standen keine NPCs.
- HUD-Skalierung 2026-11-30: Web-Client in Chromium bei 960x600, 1280x720,
	1920x1080, 2560x1080 und 1024x1024. Das Canvas hatte jeweils die Größe des
	Fensters. Die Action-Bar-Zeile wurde per Pixelvergleich gegen die
	1920x1080-Aufnahme geprüft: mittlere Abweichung 22,9 / 10,0 / 0,0 / 13,5 bei
	angenommener Skalierung gegenüber 60,6 / 67,1 / 0,0 / 63,1 ohne. Nicht
	geprüft: Nametags, Schadenszahlen und NPC-Castbars (IMGUI), Hochformat,
	Browser-Zoom, andere Browser.
- Distribution 2026-11-30, Version 0.1.0:
	- Release-Builds (ohne Development-Flag) für Web und Linux-Server gebaut;
		41 EditMode-Tests und 27 Python-Tests der Distribution bestanden.
	- `publish.py` hat beide Pakete in den Bucket `riftstorm` geladen (4.295
		Objekte, rund 271 MB, etwa 16 Minuten); `latest.json` über das CDN abrufbar.
	- Probe in einem Docker-Container (nginx mit dem Riftstorm-Block samt
		TLS-Zeilen, wie Certbot sie ergänzt, selbstsigniertes Zertifikat):
		`riftstorm-deploy` holte das Release vom echten CDN, der Linux-Server
		startete, der Web-Client lud über HTTPS, verband sich über
		`wss://localhost:8443/ws` und erreichte die Game-Szene.
	- Versionsabgleich: Editor-Client mit Version 0.1.1 gegen den
		0.1.0-Linux-Server; abgelehnt mit „Version mismatch: client 0.1.1,
		server 0.1.0“.
	- Game-Host: `install_host.py` und `set_version.py --version 0.1.0 --deploy`
		ausgeführt. Der Service `riftstorm-server` läuft als Benutzer `riftstorm`,
		lauscht nur auf `127.0.0.1:7777` und beantwortet einen
		WebSocket-Handshake mit 101; der Web-Ordner ist für `www-data` lesbar.
	- Wiederholung mit `publish.py --overwrite --deploy`: kein neues Objekt
		hochgeladen, auf dem Host alle 4.779 Dateien aus dem vorigen Ordner
		wiederverwendet, `current` umgehängt, Service neu gestartet und wieder
		erreichbar.
	- Öffentliche Adresse, nachdem nginx-Block und Zertifikat von Hand
		eingerichtet waren: `https://riftstorm.tolikwebsolutions.de/` antwortet
		mit 200 und gültigem Zertifikat, `build_info.json` zeigt 0.1.0, ein
		WebSocket-Handshake auf `/ws` ergibt 101. Kein Spiel im Browser über die
		öffentliche Adresse durch mich geprüft.
	- Nicht geprüft: Rollback bei fehlgeschlagenem Start auf dem echten Host,
		ein Release mit geändertem Inhalt, das Aufräumen alter Ordner außerhalb
		der Unit-Tests, mehrere Spieler.

Reviewed: 2026-12-02 (Map, NPCs, Chat, Tests); 2026-12-01 (Rendering, Bewegung); 2026-11-30 (Bootstrap, Web-Build, HUD-Skalierung, Distribution, Kampf, Action-Bar; übrige Zeilen 2026-11-01)