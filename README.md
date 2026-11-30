# Riftstorm

Isometrisches 2D-MMORPG/ARPG in Unity mit FLARE-Grafiken, datengetriebenem Kampf
und serverautoritativen Multiplayer-Intentionen. Die aktuelle Karte ist eine
endliche Startregion, keine bereits gestreamte persistente MMO-Welt.

https://riftstorm.tolikwebsolutions.de/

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

## Release Veröffentlichen

Browser-Client und Linux-Server werden zusammen als eine Version veröffentlicht:

1. Unity: Project Settings > Player > Version erhöhen.
2. Unity: Riftstorm > Builds > Build Release (Linux Server And Web Client).
3. `python Tools/Distribution/publish.py --deploy`

Zurück auf eine veröffentlichte Version:
`python Tools/Distribution/set_version.py --version 0.1.0 --deploy`.
Einrichtung, Zugangsdaten, Host und nginx: [Distribution](docs/DISTRIBUTION.md).

## Dokumentation Und Copilot

- [Dokumentationsindex](docs/README.md): aktuelle Systemverträge und Setup.
- [Copilot-Einstieg](.github/copilot-instructions.md): passende Entwicklungsregeln.
- [Referenzindex](referenzen/README.md): ältere Notizen und datierte Audits.
- [Unity MCP](docs/UNITY_MCP.md): lokale Editor-Anbindung und Sicherheitsgrenzen.
- [Pflegeablauf](docs/AI_WORKFLOW.md): Prompt-Vorlagen, Checks und CI.

Die Schadensformeln der früheren README stehen unverändert als historische Notiz
in [Legacy-Formeln](docs/LEGACY_STATS.md); sie sind kein heutiger Komplettaudit.

Reviewed: 2026-11-30 (Release veröffentlichen; übrige Abschnitte 2026-11-01)


## Ablauf pro Release
In Unity unter Project Settings > Player die Version erhöhen.
In Unity Riftstorm > Builds > Build Release (Linux Server And Web Client) ausführen.
python publish.py --deploy ausführen.
Bauen: publish.py baut nicht selbst. Es prüft die Ordner aus Schritt 2 und lädt sie hoch; den Build machst du vorher in Unity.
--deploy: Ohne diesen Schalter wird nur hochgeladen, der Host bleibt beim alten Stand.
Version: Ohne erhöhte Version bricht publish.py ab, weil sie schon veröffentlicht ist. Mit --overwrite ersetzt du sie bewusst.
Umschalten: Ja, python set_version.py --version 0.1.0 --deploy schaltet eine bereits veröffentlichte Version live, ohne Upload.

Der Riftstorm-Server läuft als systemd-Service, und die Ports (9000, 9001, 8000) kollidieren nicht.


Ran terminal command: curl -s -o NUL -m 15 -w "https %{http_code} ssl_verify=%{ssl_verify_result} http_version=%{http_version}\n" https://riftstorm.tolikwebsolutions.de/ & curl -s -m 15 https://riftstorm.tolikwebsolutions.de/build_info.json & echo. & curl -s -o NUL -m 8 -w "ws-upgrade %{http_code}\n" --http1.1 -H "Connection: Upgrade" -H "Upgrade: websocket" -H "Sec-WebSocket-Version: 13" -H "Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==" https://riftstorm.tolikwebsolutions.de/ws

Replacing 6 lines with 9 lines in 


```

```
Ja, `publish.py --deploy` startet den Server selbst neu; du musst nichts von Hand tun.

Auf dem Host läuft dabei automatisch:

1. Das neue Release wird geladen und jede Datei gegen ihre Prüfsumme geprüft.
2. `current` wird auf das neue Release umgehängt, damit liefert nginx sofort den neuen Web-Client aus.
3. `riftstorm-server` wird neu gestartet und es wird bis zu 90 Sekunden gewartet, bis er wieder auf Port 7777 lauscht.
4. Kommt er nicht hoch, wird das vorige Release wiederhergestellt und der Befehl endet mit einem Fehler.

Dasselbe gilt für `set_version.py --version X --deploy`. Beim zweiten Deploy vorhin lief genau das so durch. Den Rückfall bei fehlgeschlagenem Start habe ich auf dem echten Host nicht ausgelöst, der ist nur durch Unit-Tests abgedeckt.

- **Verbundene Spieler:** Der Neustart trennt alle ohne Vorwarnung.
- **Offene Tabs:** Sie haben noch den alten Client und bekommen beim Verbinden „Version mismatch“, bis die Seite neu geladen wird.
- **Absturz:** Stürzt der Server zwischendurch ab, startet systemd ihn nach 5 Sekunden von selbst neu, ebenso nach einem Reboot des Hosts.

Die öffentliche Adresse habe ich gerade von außen geprüft: HTTPS antwortet mit 200 und gültigem Zertifikat, `build_info.json` zeigt 0.1.0, und der WebSocket-Handshake auf `/ws` ergibt 101. Im Browser gespielt habe ich darüber nicht. Den Nachweis habe ich in `PROJECT_STATUS.md` nachgetragen.

Ob `http2` an der `listen 443`-Zeile schon aktiv ist, konnte ich mit meinem curl nicht feststellen; falls du es noch nicht ergänzt hast, lohnt es sich wegen der vielen kleinen Dateien.

Made changes.