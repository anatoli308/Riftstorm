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
| NPCs | 817 Original-Spawns als Flare_NPC in den Karten-Prefabs; serverseitige Sichtbarkeit nach Entfernung; Lebensbalken nur für Ziel oder Gegner im Kampf; Reichweiten in Kartenzellen; seit 2026-12-02 Haltung nach `ai_type`, Spell-Slot-Plan mit Zieltypen, Evade, Respawn, Leiche, Umherlaufen, Hilferuf, Heil-Bedrohung; 25 Templates mit Riftstorm-Fähigkeiten ([Architektur](ARCHITECTURE.md), [Kampf](COMBAT.md)) | Am 2026-12-02 im Editor geprüft: Verbindung als Client, Aggro und Nahkampf-Abstand als Host (vor dem KI-Umbau). KI-Umbau: nur EditMode-Tests und Kompilierung, kein Spiel im laufenden Client; Respawn und Umherlaufen brauchen neu gebaute Karten-Prefabs ([Maps](ISOMETRIC_MAP.md)); zweiter Client, Late Join und ein ganzer Kampf offen. Am 2026-12-02 abends hat der Projektinhaber am Bild bestätigt: ein Antling greift an und stirbt mit den richtigen Animationen; als Client gemessen wurden `run`, `swing`, `hit`, `cast`, `die`. Das Modell `cursed_grave` (24 Spawns) hat weder `run` noch `swing` |
| Rendering | Orthografische XY-Kamera, FLARE-Layer, Y-Sortierung und getrennte Map-Layer; Stufe PC ohne SSAO, Depth- und Opaque-Kopie, Client mit vSync ([Architektur](ARCHITECTURE.md)) | Renderkosten am 2026-12-01 im Editor gemessen, auch mit der Karte fanadin und 22 sichtbaren NPCs; nicht in einem Build und nicht auf einer integrierten GPU; Kartenbilder unkomprimiert (rund 317 MiB); kein kompletter Combat-Playtest |
| Kampf / Equipment / Spells | Datengetriebene Runtime und Netcode-Pfade; Formeln am 2026-11-30 gegen den Dreadmyst-Server abgeglichen; seit 2026-12-02 Koeffizienten in `combat/formulas.json` und `npc/_scaling.json`, Schulen und Effektwerte nach den Daten, Ränge, Cast-Voraussetzungen, Mechaniken und Unterbrechungen, Absorb, Schild-Block, Kampfzustand, Swing-Timer, Regeneration, alle Reichweiten in Kartenzellen; am Abend Stat-Modell (sechs Hauptwerte mit abgeleiteten Werten, Stats 42..62 für Power, Crit-Schaden, Tempo, Steal, Thorns, Find-Stats), Zauberzeit und Cooldown je Caster, Rüstungsregel `Rüstung / (Rüstung + 40 + 15 * Level des Angreifers)`, Stat-Ids nach den Originaldaten ([Kampf](COMBAT.md)) | EditMode-Tests und Kompilierung; Spieltests über Zustandsabfragen vor den Änderungen des Abends (siehe Evidenz); am Bild bestätigt sind nur Antling-Kampf und Schadenszahlen. Stat-Modell, Rüstungsregel und Stat-Ids in keinem laufenden Kampf gemessen; Balance ungespielt; offene Regeln im Kampf-Dokument |
| Progression | Klassenloser Charakter aus `progression/character.json` (sechs Hauptwerte, 25 Stat- und 3 Skill-Punkte zum Start), 25 Level als Daten, Erfahrung aus Kills, Stat- und Skill-Punkte, gelernte Spells mit Rängen, HUD (Erfahrungsbalken, Charakterfenster mit Stat-Blöcken, Spellbook), Zugriffsstufen 0..3 mit `gm.json` auf dem Server, Befehls-Registry mit `/help` ([Progression und Items](PROGRESSION_AND_ITEMS.md)) | Am 2026-12-02 implementiert; EditMode-Tests und Kompilierung; eine Prüfung als Client über Zustandsabfragen (frischer Charakter, `/help`, `/level`, Punkt auf Fortitude), vor dem Stat-Modell. Ablehnung für Stufe 0 nur durch Tests gedeckt; Charakterfenster ungesehen; keine Persistenz, keine Konten |
| Loot / Items | Drop-Regeln als Daten, Boden-Loot mit Reservierung und Verfall, Aufheben, Gold, Item-Benutzung, Anlege-Regeln, Inventar per Drag-and-drop, Tooltips, Rüstung auf der Figur; HUD-Klicks wirken nicht in der Welt; am Abend Qualitätsstufen mit Affix-Zahlen als Daten (`items/_rarity.json`), sechs Affix-Plätze, Grundwerte nach Item-Level und Qualität (`items/_base_stats.json`), 80 Riftstorm-Affixe für die neuen Stats, Magic und Gold Find ([Progression und Items](PROGRESSION_AND_ITEMS.md)) | Am 2026-12-02 implementiert; EditMode-Tests und Kompilierung; Fallenlassen, Aufheben und Trank im Spieltest vor dem Abend. Die Änderungen des Abends liefen in keinem Spiel (neues Netzformat der Item-Instanz, Grundwerte, Tooltips); Sprite-Größe und Etiketten ungesehen; keine Händler; Nebenhand nur Schilde |
| Start / Charaktererstellung | Formular für Name, Körper und Kopf ohne Klasse; Auswahl im Verbindungs-Payload (`char2`), Server-Validierung, eindeutige Namen unter Verbundenen, frischer Charakter, Action-Bars je Charakter ([Progression und Items](PROGRESSION_AND_ITEMS.md)) | Am 2026-12-02 implementiert; EditMode-Tests und Kompilierung; als Client gegen den Server im zweiten Editor verbunden (Zustandsabfragen, kein Bild); nicht gegen einen Server-Build; keine Vorschau der Figur; alte Clients erhalten „Version mismatch“ |
| FLARE-Powers | 42 Power-Sheets als Ebenen der Spell-Grafik, Overlay-Dateien für eigene Spells und NPC-Zeilen, 23 Fähigkeiten (1001..1023) ([Architektur](ARCHITECTURE.md)) | Am 2026-12-02 implementiert; nur EditMode-Tests und Kompilierung, kein Spiel im laufenden Client; Größen, Anker und Zahlen ungespielt; 23 der 25 erweiterten NPC-Templates stehen auf keiner Karte |
| Parallax | Ebenen-Sets je Karte aus `maps/parallax.json`, Client-Komponente an der Kamera, Einstellung „Weather effects“ ([Maps](ISOMETRIC_MAP.md)) | Am 2026-12-02 implementiert; EditMode-Tests, Kompilierung und eine Render-Probe im Editor ohne Play Mode; Nebel ist den beiden Höhlen wolf_cave_1 und goblin_cave zugeordnet, im laufenden Client ungesehen |
| Partikel | Eigene Simulation nach der Schleife des Vorbilds (Einheiten, Schwerkraft, radiale und tangentiale Beschleunigung, Streuungen), Mesh-Emitter aus einem Pool ([Architektur](ARCHITECTURE.md)) | Am 2026-12-02 implementiert; 37 EditMode-Tests; vom Projektinhaber am selben Tag im Spiel gesehen und für richtig befunden; nicht in Build oder Browser |
| Eingabe / Tastenbelegung / Spielmenü | Eine Aktions-Registry für jede Taste, umbelegbar mit zwei Tasten und Modifikatoren, Speicherung je Rechner, Escape-Kette, Spielmenü mit Options, Key Bindings und Leave Game ([Architektur](ARCHITECTURE.md)) | Am 2026-12-02 implementiert; EditMode-Tests und Kompilierung; im Editor als Client über simulierte Tastendrücke und den UI-Baum geprüft, ein Bildausschnitt des Menüs betrachtet; echte Tasten und Maus, Options-Seite, deutsche Tastatur, Browser und Standalone offen |
| Action-Bar / Spellbook | Zwei Bars (unten zwölf, rechts zwölf Slots) für Fähigkeiten und Items, Belegung per Drag-and-drop und Klick, Slot-Zustände (Cooldown, Mana, Reichweite, Ziel, unbenutzbar), Sperre, Option „Show right action bar“, lokale Speicherung je Charaktername; Spellbook-Overlay mit Lernen und Rängen ([Architektur](ARCHITECTURE.md)) | Stand vom 2026-11-30 im Editor-Client und im Browser-Client am Dedicated Server geprüft (siehe Evidenz). Stand vom 2026-12-02 abends: EditMode-Tests und Kompilierung; als Client über Modell, simulierte Tasten und UI-Baum geprüft, zwei Bildausschnitte betrachtet; Ziehgesten, Klicks, Sperre, Tooltips und die meisten Tönungen im laufenden Spiel offen |
| PvP | Offenes PvP: Schalter, zeitweise Markierung nach PvP-Aktionen, Hardcore-Modus mit Verlust von Inventar, Ausrüstung, Taschen und Gold beim Tod; Zahlen in `combat/pvp.json`; Fenster (H), Kontextmenü, Totenkopf an Namen und Rahmen, Befehl `/pvp`; seit 2026-12-03 schaltet ein Hardcore-Tod Hardcore aus ([Kampf](COMBAT.md)) | EditMode-Tests und Kompilierung. Den Stand der Nacht zum 2026-12-03 hat der Projektinhaber selbst gespielt („sieht soweit alles gut aus“), ohne Messung; das Abschalten beim Tod ist ungespielt; keine sicheren Zonen; Hardcore-Verlust läuft vor Reincarnation |
| Taschen / Fenster | Rucksack mit 20 Plätzen, vier Taschenplätze, sechs Taschen als Items (`items/_inventory.json`), gemeinsamer Fensterrahmen für Inventar und Charakterfenster ([Progression und Items](PROGRESSION_AND_ITEMS.md)) | In der Nacht zum 2026-12-03 implementiert; EditMode-Tests und Kompilierung; vom Projektinhaber gespielt, ohne Messung. Namensschilder und Loot-Etiketten zeichnen über den Fenstern |
| Talente / Procs / Ränge | 44 passive Talente mit eigenem Punktetopf (1 je Level), Proc-Engine mit 13 Ereignissen, Rang-Schritte für Mana, Cooldown, Zauberzeit, Dauer, Reichweite, Radius, Zielzahl und Proc-Cooldown, eigener Höchstrang je Fähigkeit (ausgeliefert 3 bis 15, möglich bis 100), Formel-Tokens für alle Hauptwerte und Power-Werte, zehn Instant-Fähigkeiten (1024..1033), Spellbook-Abschnitt „Talents“ ([Kampf](COMBAT.md), [Progression und Items](PROGRESSION_AND_ITEMS.md)) | Proc-Kern und sechs Talente in der Nacht zum 2026-12-03 (vom Projektinhaber gespielt), alles Übrige am 2026-12-03: EditMode-Tests und Kompilierung, kein laufendes Spiel; Zahlen geschätzt; die Rang-Vorgaben ändern Mana, Cooldown und Zauberzeit aller rangfähigen Fähigkeiten |
| Händler / Interaktion | Interact-Taste F und Interact-Cursor, 25 Händler-NPCs mit fester und gewürfelter Ware aus den Originaltabellen, Kauf, Verkauf, Rückkauf, Händlerfenster; freundliche NPCs sind für Spieler nicht mehr angreifbar ([Progression und Items](PROGRESSION_AND_ITEMS.md)) | Am 2026-12-03 implementiert; EditMode-Tests, Kompilierung, Fensteraufbau im Editor ohne Play Mode; der ganze Netzpfad und die Bedienung sind ungespielt; Preise unabgeglichen; Cursor-Grafik ist ein Platzhalter |
| Konten / Speicherung / Online-Liste | Eigener Konto-Dienst (`authserver-riftstorm`), Login, Charakterliste und -erstellung im Client, Beitritt mit Token, Speicherstand des Charakters beim Verlassen, alle 120 s und per `/saveall`, Social-Fenster (O) und `/who` ([Progression und Items](PROGRESSION_AND_ITEMS.md)) | Am 2026-12-03 implementiert; 166 pytest-Tests des Dienstes, EditMode-Tests, echter Client gegen den laufenden Dienst ohne Play Mode. Kein Spieler hat sich je im Spiel eingeloggt; kein TLS, kein Passwort-Zurücksetzen; Release-Builds mit `http`-Adresse ungeprüft; Dockerfile, `docker-compose.yaml` und nginx-Block für `auth.tolikwebsolutions.de` liegen im Ordner des Dienstes, sind aber weder gebaut noch gestartet noch auf dem Host eingerichtet ([Distribution](DISTRIBUTION.md)) |
| Töne | Spell-Kits spielen ihre Töne; seit 2026-12-03 hörbare Lautstärke (One-Shots in der Ebene des Listeners) und Töne für Nahkampf-Schwung und -Einschlag aus `combat/_attack_sounds.json` ([Kampf](COMBAT.md)) | EditMode-Tests und Kompilierung; nichts davon gehört; keine Lautstärke-Einstellung; sechs verlangte Dateien fehlen (siehe unten) |
| Chat | `/1 World` und `/2 Falkenfurt`, serverseitige Filterung auf die Karte des Absenders | Zehn EditMode-Tests am 2026-11-29 bestanden; Region-Routing mit mehreren Clients offen |
| Tests | Python-Tests für Importer, Doku-Checks und Distribution; Unity-EditMode-Tests für Chat, Content-Index, Verbindungs-Handshake, HUD-Maßstab, Karten, Wandsweep, Kampfregeln, NPC-KI, Spells, Tuning, Progression, Loot, Inventar, Startablauf, Power-Sheets, Parallax, Partikel, Stat-Modell, Stat-Ids, Rüstungsregel, Zugriffsstufen, Items, Tastenbelegung, Action-Bars, PvP, Taschen, Procs, Talente, Ränge, Händler, Speicherstand, Konten und Social-Fenster (am 2026-12-03 spät abends 2322 Tests: 2320 bestanden, 0 fehlgeschlagen, 2 bewusst übersprungene Live-Tests); pytest für den Konto-Dienst (166 bestanden) | Prüfen reine Regeln und ausgelieferte Daten; kein Ersatz für Play-Mode- und Multiplayer-Tests |
| Copilot-Pflege | Thematisch getrennte Regeln, aktuelle Docs, historische Referenztrennung | 5 Regressionstests, 18 Dokumente und strikte Pylance-Diagnostik am 2026-11-01 geprüft; Strukturcheck am 2026-12-02 mit 22 Dokumenten bestanden; kein semantischer Komplettaudit |
| Unity MCP | Laufende Riftstorm-Editorverbindung | Native Console-/Menü- und Custom-Tool-Aufrufe erfolgreich; Instanz und Editorzustand gelesen |

Die Zeilen mit Stand 2026-12-02 fassen in der rechten Spalte zusammen, was
geprüft wurde. Die Einzelheiten stehen unter Evidenz („Spieltest 2026-12-02“
und „Abend des 2026-12-02“); alles dort nicht Genannte bleibt ungeprüft.

## Nicht Als Fertig Behandeln

- Fixed-Tick-Migration der autoritativen Simulation.
- Live-Multiplayer-Verifikation der umgestellten XY-/Physics2D-Pfade.
- Persistente Charakter-/Weltzustände oder echtes Chunk-/Region-Streaming. Jede
  Sitzung beginnt mit einem frischen Charakter der Stufe 1; Level, Inventar und
  Gold werden nicht gespeichert.
- Konten, Login und dauerhafte Charaktere: seit 2026-12-03 implementiert, aber
  in keinem laufenden Spiel benutzt und nicht in Betrieb genommen (kein TLS,
  kein Dienst auf dem Host, Gäste weiter erlaubt; die Dateien für Docker und
  nginx sind seit 2026-12-03 vorbereitet, aber unbenutzt). Der Auth-Server des anderen
  Projekts wurde nur gelesen und wird nicht benutzt. Welt-Zustände
  (Boden-Loot, Händlerware, NPCs) werden nicht gespeichert.
- Beschwörungen (Begleiter, beschworene Objekte): nicht implementiert.
- Kartenzugänge (aus den Portalen der Karten-Prefabs gelesen am 2026-12-03,
  nicht abgelaufen): von fanadin frei nach wolf_cave_1, goblin_cave und
  stormrock_ruins; mit Schlüssel nach fort_nasu (1131), fort_amir (1127),
  st_maria_1 (1156) und von dort nach temple_of_mez_1 (1155); die Schlüssel für
  dilapidated_sewers (1134) und wizards_tower_2 (1139, dahinter st_maria_3 mit
  1147) verkauft seit 2026-12-03 der Händler Jipples, außerdem fallen sie
  selten von Gegnern der Stufe 25 und 30 und häufiger von zwei Bossen
  ([Progression und Items](PROGRESSION_AND_ITEMS.md)); gekauft, gefunden oder
  am Portal benutzt wurde keiner; zur arena und zu gmisland führt kein
  Durchgang. Jede Karte führt zurück nach fanadin.
- Kanalisierte Fähigkeiten und Fähigkeiten, die man zum Zielen gedrückt hält:
  nicht implementiert.
- Nebenhand-Items außer Schilden: in den Daten gibt es keine (keine Kugeln,
  Folianten, Köcher, Fackeln).
- Fehlende Sounddateien, die Spell-Kits verlangen (118 verschiedene, 112
  vorhanden): `alert_levelup_a.ogg` (Kit 141), `alert_useitem_a.ogg` (154),
  `skill_empowerwater.wav` (45), `sys_gathering_success.ogg` (170),
  `use_item.ogg` (140, 195) und der Platzhalter `0` (Kits 94, 95, 142 und
  weitere), der als Dateiname gelesen und still nicht gefunden wird. In den
  Sicherungen liegt keine davon. Waffen- und Item-Sounds fordert kein Code an.
- Die am 2026-12-02 implementierten Systeme (Kampfregeln, NPC-KI, Progression,
  Loot und Inventar, Charaktererstellung, FLARE-Powers, Parallax, Stat-Modell,
  Items mit Affixen und Grundwerten, Zugriffsstufen, Tastenbelegung und
  Spielmenü, Action-Bars) im laufenden
  Spiel: Play Mode mit echter Bedienung, Dedicated Server, zweiter Client und
  Web-Build stehen aus.
- Balance: Auto-Attack-Tempo, Block-Werte, Drop-Raten, Erfahrungskurve, die 23
  neuen Fähigkeiten, die Startwerte des klassenlosen Charakters, die neue
  Rüstungsminderung, Waffen- und Rüstungs-Grundwerte nach Level, Affix-Werte und
  die Werte der NPCs dagegen sind ungespielt.
- Betretbare Dorfinteriors, Quests und vollständige NPC-Dorfinteraktionen.
- Dungeon-Instanzen mit Gruppengröße und Levelgrenze, Truhen, Wegpunkte und
  Zonen-/Gebietsnamen; vierzehn Karten-Prefabs ohne Zugang in der Szene.
- Die Karten im Web- oder Standalone-Build und auf dem Laptop:
  Downloadgröße, Speicher und Ladezeit sind ungemessen.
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
- Systeme vom 2026-12-02 (Kampfregeln und Mechaniken, Swing-Timer, NPC-KI,
	Spell-Regeln, Tuning-Dateien, Progression mit HUD, Loot und Inventar,
	Charaktererstellung, FLARE-Powers mit 23 Fähigkeiten, Parallax, Reichweiten
	in Kartenzellen): Kompilierung ohne Fehler, 943 von 943 EditMode-Tests
	bestanden. Im Editor ohne Play Mode zusätzlich gelesen: die Loader der
	neuen Datendateien ohne Warnung, PlayerCharacter.prefab und Flare_NPC.prefab
	ohne fehlende Skripte, eine Render-Probe der Parallax-Ebenen. Alle vernetzten
	Pfade und alles auf dem Bildschirm sind nur durch Lesen des Codes geprüft.
	Server und Client müssen gemeinsam neu gebaut werden (Payload,
	NetworkVariables und RPCs geändert). Karten-Prefabs und Szene wurden am
	selben Tag neu gebaut: 40 von 40 Kartenprüfungen bestanden, 817 NPCs mit
	„0 never respawning, 497 wandering, 817 calling for help“, 818 verschiedene
	Netzwerk-IDs in der Szenendatei.
- Spieltest 2026-12-02, im Editor über Abfragen des Spielzustands, nicht mit
	dem Auge (keine Bildprüfung möglich):
	- Als Client gegen den Server im zweiten Editor (Multiplayer Play Mode):
		Charakterformular ausgefüllt (weiblich, Mage) und verbunden; auf dem
		Client Level 1, 40 Leben, 70 Mana, bekannte Spells 81, 82, 245, 273, 31,
		27, 29; Stoff-Set und Stab angelegt, fünf plus fünf Tränke im Inventar;
		Körper-Ebenen aus `player_female` mit `cloth_*`, `head_long` und
		`staff_grey`; 22 NPCs sichtbar; keine Fehler oder Warnungen in der
		Konsole. `/xp 260` ergab Level 3 mit 120 Leben, 210 Mana, zehn Stat- und
		zwei Skill-Punkten; zwei Punkte auf Intelligence (20 auf 22), Spell 1001
		gelernt, Spell 29 auf Rang 2. Zwei Tränke fallen gelassen: ein Eintrag in
		der Loot-Liste des Clients mit Sprite auf Ordnung −600, danach aufgehoben.
	- Als Host in einem Prozess (nicht unterstützter Aufbau, nur für die
		Server-Logik; Paladin als Vorgabeklasse): Antipede (Level 5) greift bei
		3,7 Zellen an und trifft für 13 bis 26, sein neuer Gift-Zauber tickt mit 6;
		Spieler stirbt und erscheint am Kartenstart, der NPC steht wieder mit
		vollem Leben am Platz. Mit Level 6 getötet: 35 Erfahrung, 11 Gold
		automatisch eingesammelt, ein Trank am Boden für den Töter reserviert und
		aufgehoben, Trank benutzt (Stapel 5 auf 4); der NPC erschien nach seiner
		Respawn-Zeit von 60 Sekunden wieder und griff erneut an. Caster (Seer of
		Atmar): bleibt bei 4,5 Zellen stehen und trifft mit Zaubern für rund 135
		bis 155; nach einem Sprung des Spielers auf 16 Zellen rückt er bis etwa
		12 Zellen nach. Fernkämpfer (Terror Clan Archer): bleibt bei 4,5 Zellen
		stehen und trifft aus der Distanz; bei 1,5 Zellen trifft er weiter.
	- Zweiter Host-Lauf nach einer Korrektur am NPC-Halteabstand (943 von 943
		EditMode-Tests danach): Spielerzauber gegen einen Gegner (Holy Wrath,
		Blazing Orb, Shock, Earthquake mit Betäubung, Force Shield, Mending
		Light, Mighty Blow) und der NPC-Halteabstand von 2,75 Zellen in drei
		Richtungen; Zahlen im [Kampf-Dokument](COMBAT.md). Ein Lauf mit 17
		Sekunden ohne Nahkampfschaden des NPCs ist ungeklärt und ließ sich in
		drei Wiederholungen nicht nachstellen.
	- HUD im Client bei 1920x1080 über den UI-Baum gelesen: Spielerrahmen,
		Action-Bar, Erfahrungsbalken („Level 1 — 0 / 100 XP“) und Chat-Zeile
		liegen innerhalb des Panels; der Text des Erfahrungsbalkens ist 11 Pixel
		hoch in einem 12 Pixel hohen Balken. Zwei Bildschirmfotos wurden erzeugt
		(nicht einfarbig), konnten aber nicht betrachtet werden.
	- Nicht geprüft: alles Sichtbare (Formular, HUD, Fenster, Etiketten,
		Sprite-Größen, Zauber- und Power-Grafik, Parallax, Leiche), Bedienung
		per Maus und Tastatur, zweiter Client, Late Join, eindeutige Namen,
		Dedicated-Server- und Web-Build, Balance.
- Abend des 2026-12-02 (Partikel, Schadenszahlen, klassenloser Charakter und
	Zugriffsstufen, Stat-Modell, Items, Stat-Ids und Rüstungsregel,
	Tastenbelegung und Spielmenü, Action-Bars): Kompilierung ohne Fehler, beim
	letzten Lauf 1209 EditMode-Tests bestanden, 0 fehlgeschlagen. Server und
	Client müssen gemeinsam neu gebaut werden (Payload `char2`, Netzformat der
	Item-Instanz, neue NetworkVariable für das maximale Mana).
	- Vom Projektinhaber am Bild bestätigt: die Partikel sehen richtig aus; ein
		Antling greift an und stirbt mit den richtigen Animationen; Schadenszahlen
		sind sichtbar.
	- Als echter Client gegen den Server im zweiten Editor, über
		Zustandsabfragen und einzelne Bildausschnitte: Antling im Nah- und
		Fernkampf mit `run`, `swing`, `hit`, `cast`, `die`; Schadenszahlen lesbar
		über Lebensbalken, über Lebens- und Zauberbalken und über dem eigenen
		Namen (vorher standen sie hinter dem Stapel).
	- Klassenloser Charakter als Client: Formular ohne Klasse, Verbindung mit
		`char2`, frischer Charakter mit 25 und 3 Punkten, Stufe Administrator ohne
		`gm.json`, `/help` mit 13 Befehlen, `/level 5`, Punkt auf Fortitude. Lief
		vor dem Stat-Modell (55 Leben, 50 Mana).
	- Tastenbelegung und Menü als Client über simulierte Tastendrücke und den
		UI-Baum: Menü, Seite Key Bindings, Aufnahme von Shift+1, Konfliktmeldung,
		Escape-Kette, Leave Game bis zum Charakter-Formular; ein Bildausschnitt des
		Menüs betrachtet.
	- Action-Bars als Client über Modell, simulierte Tasten und UI-Baum bei
		1920x1080: Rechtecke beider Bars, des Chats, des Spielerrahmens und des
		Inventars ohne Überlappung; Belegung und Speicherformat; Trank auf der
		rechten Bar benutzt (Anzahl 8 auf 7, Cooldown-Anzeige); zwei
		Bildausschnitte betrachtet. Die danach gemachte Korrektur der
		Cooldown-Tönung ist nur durch einen EditMode-Test gedeckt.
	- Ohne Play Mode: Stat-Modell an einer ungespeicherten Kopie des
		Spieler-Prefabs abgefragt; 818 verschiedene Netzwerk-IDs in der Szene nach
		dem Einfügen des Menü-Objekts.
	- Nicht geprüft: Stat-Modell, Rüstungsregel, Steal, Thorns, Zauberzeit und
		Cooldown-Reduktion im Kampf; Items mit Affixen und Grundwerten im Spiel;
		Ablehnung eines GM-Befehls für Stufe 0; echte Tasten und Maus; Ziehgesten
		und Klicks auf den Bars; Options-Seite; zweiter Client; Server- und
		Web-Build.
- Nacht zum 2026-12-03 (PvP, zusätzlicher linker Action-Bar-Slot, Taschen,
	Fensterrahmen, Proc-Kern mit sechs Talenten): Kompilierung ohne Fehler, 1411
	EditMode-Tests bestanden. Der Projektinhaber hat diesen Stand selbst gespielt
	und gemeldet, es sehe soweit gut aus; Einzelheiten hat er nicht genannt,
	gemessen wurde nichts. Ein Ergebnis des für den Abend des 2026-12-02
	vorgesehenen eigenen Laufs wurde nicht festgehalten.
- 2026-12-03 (Hardcore endet beim Tod, Rang-Schritte und Höchstrang je
	Fähigkeit, Formel-Tokens, Procs auf Talent-Rang, 38 weitere Talente, zehn
	Instant-Fähigkeiten, Spellbook-Abschnitt „Talents“ mit Talentpunkten):
	Kompilierung ohne Fehler, 1681 EditMode-Tests bestanden, 0 fehlgeschlagen;
	zwei Gegenproben an den Datentests ([Kampf](COMBAT.md)). Kein Play Mode, kein
	zweiter Client, kein Build. Server und Client müssen gemeinsam neu gebaut
	werden (neue Spell-Daten und Regeldateien).
- 2026-12-03 nachmittags und abends (Power-Anteil und Tick-Minderung, Töne,
	Interact-Taste und -Cursor, Händler, Speicherstand, Konto-Dienst, Login und
	Charakterauswahl, Social-Fenster, Fraktionsregel): Kompilierung ohne Fehler;
	2311 EditMode-Tests, davon 2309 bestanden, 0 fehlgeschlagen, 2 bewusst
	übersprungene Live-Tests; 166 pytest-Tests des Konto-Dienstes bestanden.
	- Ohne Play Mode live: der echte Client (UnityWebRequest) gegen den laufenden
		Konto-Dienst auf 127.0.0.1:8010 mit Anlegen, Login, Charakter, Beitritt,
		Speichern, Verlassen und erneutem Beitritt mit demselben Stand; der Dienst
		ist danach beendet worden.
	- Im Editor ohne Play Mode: Händler- und Social-Fenster mit Beispieldaten
		aufgebaut (Größen, Zeilen, Beschriftungen abgefragt, kein Bild betrachtet);
		die Portale aller Karten-Prefabs ausgelesen.
	- Szene und Prefab: `Game.unity` hat zwei neue Wurzelobjekte (VendorHUD,
		SocialHUD; 138 Zeilen hinzugefügt, keine geändert, 818 Netzwerk-Ids
		unverändert); `PlayerCharacter.prefab` trägt `PlayerVendor` als letzte
		Komponente.
	- Nicht gelaufen: alles im Play Mode. Kein Login im Spiel, kein gespeicherter
		und wiedergeladener Charakter, kein Handel, kein Ton gehört, kein zweiter
		Client, kein Build. Server und Client müssen gemeinsam neu gebaut werden
		(neues Schadens-RPC, neue RPCs für Händler und Online-Liste, Payload
		`acct1`).
- 2026-12-03 spät abends (Schlüssel 1134 und 1139 bei Jipples und als Drop,
	Zeilenpreis fester Ware, `items/_loot_riftstorm.json`, `RIFTSTORM_AUTH_URL`
	für den Game-Server, Dockerfile, `docker-compose.yaml` und `nginx_default`
	des Konto-Dienstes, `EnvironmentFile` der Server-Unit): Kompilierung ohne
	Fehler; 2322 EditMode-Tests, davon 2320 bestanden, 0 fehlgeschlagen, 2 bewusst
	übersprungene Live-Tests. Nicht gelaufen: Docker-Build und -Start, nginx mit
	dem neuen Block, certbot, die geänderte Server-Unit auf dem Host, ein Client
	gegen `https://auth.tolikwebsolutions.de`; kein Play Mode.

Reviewed: 2026-12-03 (spät abends: Kartenzugänge, Konten-Zeile, Tests, Evidenz; davor: PvP, Taschen / Fenster, Talente / Procs / Ränge, Händler / Interaktion, Konten / Speicherung / Online-Liste, Töne, Kartenzugänge, Tests; ohne eigenen Spieltest, siehe Evidenz); 2026-12-02 (Map, NPCs, Chat, Tests, Kampf, Action-Bar, Eingabe, Partikel, Progression, Loot, Start, FLARE-Powers, Parallax; Spieltests nur über Zustandsabfragen im Editor, Sichtprüfung des Inhabers nur für Partikel, Antling-Kampf und Schadenszahlen, siehe Evidenz); 2026-12-01 (Rendering, Bewegung); 2026-11-30 (Bootstrap, Web-Build, HUD-Skalierung, Distribution; übrige Zeilen 2026-11-01)