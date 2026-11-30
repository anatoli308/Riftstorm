# Distribution: Version, Release Und Deployment

Ein Release besteht aus dem Browser-Client und dem Linux-Dedicated-Server
derselben Version. Die Skripte unter
[Tools/Distribution](../Tools/Distribution/publish.py) laden beide in den
MinIO-Bucket hinter dem CDN; der Game-Host holt sie von dort. Was im Browser
technisch anders ist, steht in [Web-Build](WEB_BUILD.md).

## Kurzablauf

1. Unity: Project Settings > Player > Version erhöhen (z. B. 0.1.0 auf 0.1.1).
2. Unity: Riftstorm > Builds > Build Release (Linux Server And Web Client).
3. Terminal: `python Tools/Distribution/publish.py --deploy`.

Danach läuft die neue Version unter `https://riftstorm.tolikwebsolutions.de/`.
`publish.py` baut nicht selbst; es prüft und lädt die Ordner hoch, die Schritt 2
erzeugt hat. Ohne `--deploy` wird nur hochgeladen, der Host bleibt beim alten
Stand. Ohne erhöhte Version bricht `publish.py` ab, weil die Version schon
veröffentlicht ist; `--overwrite` ersetzt sie bewusst.

Zurück auf eine ältere, bereits veröffentlichte Version:
`python Tools/Distribution/set_version.py --version 0.1.0 --deploy`.

## Version

Die Version steht an genau einer Stelle: Unity, Project Settings > Player >
Version (`bundleVersion`, Format MAJOR.MINOR.PATCH). Daraus folgt alles Weitere:

- Jeder Build über Riftstorm > Builds schreibt `build_info.json` in den
  Build-Ordner ([BuildInfoBuildStep](../Assets/Scripts/Editor/BuildInfoBuildStep.cs)):
  Version, Paket (`web`, `server`, `client`), Plattform, Development-Flag, Build-GUID.
  Die Skripte lesen Version und Paket nur daraus, nie aus Ordnernamen oder Argumenten.
- Der Client sendet seine `Application.version` mit der Verbindungsanfrage
  ([ConnectionPayload](../Assets/Scripts/Runtime/Management/ConnectionManagement/ConnectionPayload.cs)).
  Der Server lehnt jede andere Version ab; der Connect-Screen zeigt dann beide
  Versionen. Ein Client ohne Versionsangabe gilt als veraltet.
- Der Connect-Screen zeigt die eigene Version in der Statuszeile.

Eine neue Version entsteht also durch: Version in Unity erhöhen, Release bauen,
veröffentlichen.

## Bauen

Riftstorm > Builds > Build Release (Linux Server And Web Client) baut beide Pakete
ohne Development-Flag nach `Builds/Server/Linux` und `Builds/Client/Web`. Das
Linux-Modul (Linux Dedicated Server Build Support) muss im Unity Hub installiert
sein; nach der Installation den Editor neu starten, sonst meldet Unity einen
Erfolg ohne Ausgabe, was das Build-Menü als Fehler wertet.

## Veröffentlichen

Zugangsdaten stehen in `Tools/Distribution/.env` (von git ignoriert, Vorlage
`.env.example`) oder in der Umgebung: `MINIO_ACCESS_KEY`, `MINIO_SECRET_KEY` und
optional `SSH_PASSWORD`. Ist `SSH_PASSWORD` gesetzt, beantwortet es die
Passphrase- oder Passwortabfrage von ssh über ein Askpass-Skript; es steht nie auf
einer Kommandozeile. Ohne die Variable nutzt ssh den Agent oder fragt im Terminal.

```text
pip install -r Tools/Distribution/requirements.txt
python Tools/Distribution/publish.py --dry-run     prüft nur die Builds
python Tools/Distribution/publish.py               lädt hoch, setzt latest.json
python Tools/Distribution/publish.py --deploy      zusätzlich: Host installiert das Release
python Tools/Distribution/set_version.py --version 0.1.0 [--deploy]   Rollback ohne Upload
```

`publish.py` bricht ab, wenn Client und Server verschiedene Versionen haben, der
Server nicht für Linux gebaut ist, ein Paket ein Development-Build ist
(`--allow-development`) oder die Version schon veröffentlicht ist (`--overwrite`).

Bucket `riftstorm` auf `cdn.tolikwebsolutions.de`, anonym lesbar:

```text
objects/<sha256>                     Dateiinhalte, über alle Versionen dedupliziert
manifests/<paket>/<version>.json     Dateiliste eines Pakets (Pfad, SHA-256, Größe)
releases/<version>.json              die Pakete eines Releases
latest.json                          Zeiger auf das aktuelle Release
```

Hochgeladen werden nur Inhalte, die noch nicht im Bucket liegen.

## Game-Host

Auf dem Host liegt:

```text
/opt/riftstorm/releases/<version>-<zeitstempel>/web|server   ein Ordner je Veröffentlichung
/opt/riftstorm/current                                       Symlink auf das aktive Release
/usr/local/bin/riftstorm-deploy                              Deploy-Skript
/etc/systemd/system/riftstorm-server.service                 Game-Server, Benutzer riftstorm
```

Einmalig (und nach Änderungen an den Dateien unter
[Tools/Distribution/server](../Tools/Distribution/server/install.sh)):
`python Tools/Distribution/install_host.py`. Das kopiert Deploy-Skript und
Service-Unit per ssh auf den Host und legt Benutzer und Ordner an.

[riftstorm-deploy](../Tools/Distribution/server/riftstorm_deploy.py) liest
`latest.json` (oder `--version`), lädt nur Dateien, die kein installiertes Release
schon hat, prüft jede gegen ihren SHA-256, hängt `current` atomar um und startet
den Service neu. Hört der Server danach nicht innerhalb von 90 Sekunden auf Port
7777, wird das vorige Release wiederhergestellt. Es bleiben drei Release-Ordner.

Der Game-Server lauscht nur auf `127.0.0.1:7777` (WebSocket, Pfad `/`). Nach außen
geht alles über nginx auf Port 443: Seite und Game-Verbindung teilen sich
`riftstorm.tolikwebsolutions.de`. Eine eigene Subdomain oder ein offener Port für
den Server ist nicht nötig. Der Server läuft als systemd-Service, nicht in Docker.

### Logs Und Zustand

Der Server schreibt sein Unity-Log auf die Standardausgabe; systemd sammelt es im
Journal. Auf dem Host (`ssh root@oncamchat.com`):

```text
journalctl -u riftstorm-server -f               live mitlesen
journalctl -u riftstorm-server -n 200           die letzten 200 Zeilen
journalctl -u riftstorm-server -b               seit dem letzten Boot des Hosts
journalctl -u riftstorm-server --since "1 hour ago" | grep -iE "exception|error"
systemctl status riftstorm-server               läuft er, seit wann, letzte Zeilen
readlink /opt/riftstorm/current                 welches Release aktiv ist
```

### nginx

Der Server-Block für `riftstorm.tolikwebsolutions.de` wird von Hand gepflegt, in
derselben nginx-Datei wie die übrigen Sites des Hosts (Arbeitskopie:
`backup_nginx_default` im authserver-Repository). Er liefert
`/opt/riftstorm/current/web` aus und leitet `/ws` an den Game-Server weiter:

- `/Build/`: von Unity nach Inhalts-Hash benannt, dauerhaft cachebar. Für
  `*.unityweb` (gzip) setzt nginx `Content-Encoding: gzip` und den passenden
  `Content-Type`, damit der Browser selbst entpackt und Wasm beim Laden kompiliert.
- alles andere (`index.html`, `StreamingAssets/`): `Cache-Control: no-cache`, weil
  die Namen über Releases gleich bleiben.
- Erstes Einrichten: den Block ohne TLS-Zeilen einfügen (nur `listen 80`),
  `nginx -t`, neu laden, dann `certbot --nginx -d riftstorm.tolikwebsolutions.de`.
  Certbot ergänzt `listen 443 ssl`, die Zertifikatszeilen und die Umleitung von
  HTTP. Danach `http2` an der `listen 443`-Zeile ergänzen: der Client lädt
  mehrere tausend kleine Dateien. Jede Subdomain, die Certbot mitbekommt, braucht
  einen DNS-Eintrag.
- Vor jedem Neuladen `nginx -t`: eine ungültige Konfiguration nimmt beim Neustart
  alle Sites des Hosts vom Netz.

Ein Client, der von einer HTTPS-Seite geladen wurde, verbindet sich mit
`wss://<host der seite>:443/ws`
([HostedPage](../Assets/Scripts/Runtime/Core/Web/HostedPage.cs),
[OfflineState](../Assets/Scripts/Runtime/Management/ConnectionManagement/ConnectionStates/OfflineState.cs));
Adresse und Port sind im Connect-Screen entsprechend vorbelegt. Von einer
HTTP-Seite (lokaler Test) bleibt es bei `ws://adresse:port/`.

## Grenzen

- Die MinIO-Zugangsdaten sind die des Root-Benutzers der MinIO-Instanz. Ein eigener
  Schlüssel mit Schreibrecht nur auf den Bucket `riftstorm` wäre enger.
- `StreamingAssets` wird bei jedem Seitenaufruf Datei für Datei revalidiert (rund
  3.200 Anfragen). Versionierte Pfade oder gebündelte Inhalte sind offen.
- Ein Release-Wechsel trennt alle verbundenen Spieler; es gibt keine Vorwarnung
  und keinen Zustand, der den Neustart überlebt.
- Offene Browser-Tabs behalten den alten Client und werden nach dem Wechsel mit
  dem Hinweis auf die Versionen abgelehnt, bis die Seite neu geladen wird.

## Nachweis

Siehe [Projektstatus](PROJECT_STATUS.md) für den geprüften Umfang.

Reviewed: 2026-11-30
