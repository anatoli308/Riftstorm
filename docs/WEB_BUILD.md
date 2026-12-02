# Web-Build (Browser-Client)

Der Browser-Client ist ein zusätzliches Ziel für die Client-Rolle. Der Dedicated
Server bleibt ein Standalone-Build; Gameplay-Autorität und Szenenfluss ändern sich
nicht. Diese Seite beschreibt, was im Browser anders ist und wem es gehört.

## Was Der Browser Nicht Kann

| Einschränkung | Lösung im Projekt |
|---|---|
| Kein UDP | UnityTransport in der Boot-Szene nutzt WebSockets, für Server und alle Clients |
| Kein Dateisystem, nur HTTP | [RuntimeContent](../Assets/Scripts/Runtime/Core/Content/RuntimeContent.cs) statt `File`/`Directory` |
| Keine Ordner-Scans | [ContentIndex](../Assets/Scripts/Runtime/Core/Content/ContentIndex.cs) aus `content_index.txt` |
| Kein blockierendes Warten | Sounds und Addressables-Prefabs laden asynchron |
| Keine Editor-`AssetDatabase` | UI-Fonts sind serialisierte Referenzen am ApplicationEntryPoint |

## Content-Auslieferung

Zur Laufzeit aus Dateien geladene Grafiken und Sounds liegen im Editor unter
`Assets/Art`, im Build unter `StreamingAssets/Art`; `RuntimeContent.ArtParentPath`
liefert den jeweils gültigen Elternordner. Der
[Build-Schritt](../Assets/Scripts/Editor/RuntimeContentBuildStep.cs) läuft nach
jedem Web-, Windows- und Linux-Build:

- kopiert `Assets/Art` ohne `tiles`, `fonts` und `Shaders` in das gebaute
  `StreamingAssets/Art`. Diese drei Ordner sind importierte Assets und kommen über
  Szenen- und Asset-Referenzen in den Build. Dedicated-Server-Builds erhalten
  keine Art-Kopie.
- schreibt `StreamingAssets/content_index.txt`, eine Zeile je Datei relativ zu
  `StreamingAssets`.

Das behebt zugleich die fehlende Art-Auslieferung im Standalone-Client.

## Start-Reihenfolge

[ApplicationEntryPoint](../Assets/Scripts/Runtime/ApplicationLifecycle/ApplicationEntryPoint.cs)
registriert die Services in Awake. Mit Dateisystem indexieren TextureManager und
SoundManager dort sofort und die asynchronen Kataloge starten, wie bisher. Im
Browser läuft stattdessen:

1. `RuntimeContent.PreloadAsync` lädt den Index und alle synchron gelesenen
   Dateien: `interface/`, Tabellen `_*.json`, `*.stats.json`,
   `particles/particles.png`, `combat/formulas.json`, `combat/equipment.json`,
   `progression/`,
   `maps/maps.json`, `maps/parallax.json` sowie `Art/interface`,
   `Art/item_icons` und `Art/spell_icons`. Unter die `_`-Regel fallen auch die
   am 2026-12-02 hinzugekommenen Tabellen: `npc/_scaling.json`,
   `items/_drop_rules.json`, `_loot_visuals.json`, `_armor_visuals.json`,
   `items/_rarity.json`, `_base_stats.json`,
   `powers/_settings.json` und die Overlays `*_riftstorm.json`.
2. TextureManager und SoundManager indexieren, die asynchronen Kataloge starten,
   danach `RuntimeContent.MarkReady`. Die Tuning- und Progression-Loader hängen
   an `RunWhenReady` und laufen damit vor der Rollenlogik.
3. Rollenlogik und Szenenfluss wie bisher.
4. Im Hintergrund folgen `Art/spells`, `Art/spells2`, `Art/powers` (7,6 MB) und
   `Art/misc/parallax` (1,3 MB). Bis sie da sind, liefert `SpellSpriteCache` für
   diese Frames `null`, und ein Power-Sheet zeigt nichts.

Code, der direkt nach dem Szenen-Load synchron Content liest (z. B.
`SelectionIndicatorBootstrap`), hängt sich an `RuntimeContent.RunWhenReady`.
Ein Zugriff vor dem Index wird mit einer Warnung protokolliert und liefert
"nicht vorhanden"; ein `JsonConfigFile` würde dann dauerhaft Defaults cachen.

Neue synchron gelesene Dateien müssen unter eine der Regeln aus Schritt 1 fallen,
sonst fehlen sie im Browser. FLARE-Atlanten, Waffen-, Offhand- und
Spell-Visual-Kataloge laden per `UnityWebRequest` bei Bedarf und brauchen keinen
Preload; das gilt auch für die Loot-Atlanten (`loot/*.json`, `Art/loot`), die
Power-Sheet-Beschreibungen (`powers/*.json`) und die Rüstungs-Atlanten.

`SoundManager.PlayAtPoint` spielt, sobald der Clip geladen ist, und verwirft den
Ton, wenn das länger als 0,75 Sekunden dauert. `GetClip` liefert nur bereits
geladene Clips und stößt sonst das Laden an.

## Bauen Und Lokal Testen

Das [Build-Menü](../Assets/Scripts/Editor/BuildMenu.cs) unter Riftstorm > Builds
stellt die Plattform selbst um und baut in feste Ordner:

| Menüpunkt | Ausgabe |
|---|---|
| Build Web Client | `Builds/Client/Web` |
| Build Windows Client | `Builds/Client/Windows/Riftstorm.exe` |
| Build Windows Server | `Builds/Server/Windows/Riftstorm.exe` |
| Build Windows Server And Web Client | beide, Server zuerst; der Editor steht danach auf Web |
| Build Linux Server | `Builds/Server/Linux/Riftstorm.x86_64` |
| Build Release (Linux Server And Web Client) | beide ohne Development-Flag; das Paar für [Distribution](DISTRIBUTION.md) |

Der Haken Development Build gilt für die einzelnen Punkte und ist anfangs gesetzt.
Er bestimmt beim Web-Client auch die Wasm-Code-Optimierung: mit Haken Shorter
Build Time (baut deutlich schneller, läuft langsamer), ohne Haken und im
Release-Build Runtime Speed. Jeder Build schreibt `build_info.json` mit Version
und Paket in seinen Ausgabeordner.

Web-Einstellungen im Projekt: eigenes
[Template](../Assets/WebGLTemplates/Riftstorm/index.html) mit fensterfüllendem
Canvas, Build-Dateien nach Inhalts-Hash benannt, gzip mit Decompression Fallback
(nur ohne Development-Flag; Development-Builds sind unkomprimiert), IL2CPP Code
Generation auf Faster (smaller) builds.

Laufzeit-Einstellungen, Stand 2026-11-30:

| Einstellung | Wert | Grund |
|---|---|---|
| Graphics API | Automatisch (WebGL 2) | läuft über die GPU; WebGPU ist nicht aktiviert |
| Auflösung | Canvas-Größe mal `devicePixelRatio` | das Template setzt keinen eigenen Wert, Unity rendert in Gerätepixeln des Fensters |
| Power Preference | High Performance | fordert bei zwei GPUs die dedizierte an |
| WebAssembly 2023 | an | native Wasm-Exceptions, SIMD und Bulk Memory: kleinerer, schnellerer Code |
| Threads Support | aus | betrifft nur nativen C++-Code, C# bleibt einthreadig; bräuchte COOP/COEP-Header in nginx |
| Memory | 32 MB Start, 2048 MB Maximum, geometrisches Wachstum | der Heap wächst beim Laden nach Bedarf; der tatsächliche Bedarf ist nicht gemessen |
| Run In Background | an | sonst hält der Client an, sobald Canvas oder Fenster den Fokus verliert, und die Verbindung läuft in den Timeout. Gilt auch für den Windows-Client |
| Quality Level | Mobile ([Mobile_RPAsset](../Assets/Settings/Mobile_RPAsset.asset)) | Forward ohne SSAO, Depth- und Opaque-Kopie; Render Scale 1 statt der Vorlage 0,8, damit Sprites nicht hochskaliert werden |
| Static Batching | aus | Sprites und Tilemaps nutzen es nicht; der SRP Batcher ist an |

WebAssembly 2023, Run In Background und Render Scale 1 wurden am 2026-11-30
gesetzt und sind noch in keinem Web-Build geprüft.

Jeder Plattformwechsel lässt Unity alle plattformabhängigen Assets neu
verarbeiten. `Assets/Art` wird vollständig von Unity importiert, auch die
Dateien, die zur Laufzeit nur roh geladen werden; beim Wechsel von Windows Server
zurück auf Web waren das am 2026-11-30 6.646 Art-Dateien. Der Web-Build dauerte
mit Wechsel 475 Sekunden, ohne Wechsel 144. Das Menü spart die Handgriffe, nicht
diese Zeit. Die Art-Kopie selbst dauert rund sechs Sekunden.

Den Rest der Zeit braucht IL2CPP: jede C#-Änderung erzeugt C++ neu, das Emscripten
zu Wasm kompiliert; eine einzelne große Übersetzungseinheit lief am 2026-11-30
allein über fünf Minuten. Gemessen am selben Tag ohne Development-Flag: 642
Sekunden nach Code-Änderungen mit den alten Einstellungen, 459 Sekunden beim
ersten Build nach der Umstellung auf Faster (smaller) builds (alles neu
kompiliert), 50 Sekunden ohne Code-Änderung. Wie lange ein Build nach einer
Code-Änderung mit den neuen Einstellungen dauert, ist noch nicht gemessen; seit
dem 2026-11-30 bauen Builds ohne Development-Flag zudem immer mit Runtime Speed.
Burst
übersetzt für Web nichts und spielt dabei keine Rolle. Der Linux-Server (Mono)
baute in 77 Sekunden.

Lokal testen:

1. Server starten, nur auf Loopback:
   `Builds\Server\Windows\Riftstorm.exe --listen-address 127.0.0.1 --port 7777`.
   Alternativ den Editor in der Play-Mode-Rolle Server starten.
2. Den Web-Ordner über einen lokalen HTTP-Server ausliefern, nicht per `file://`
   öffnen: `python -m http.server 8090 --bind 127.0.0.1 --directory Builds/Client/Web`.
   Decompression Fallback ist aktiv, daher genügt ein einfacher statischer Server.
3. Im Browser `http://127.0.0.1:8090` öffnen und mit Adresse und Port des Servers
   verbinden.

Entwickelt wird weiterhin im Editor; er läuft unabhängig von der aktiven
Plattform mit Dateisystem. Der Web-Build ist nur nötig, um die oben genannten
Browser-Unterschiede zu prüfen.

## Bekannte Grenzen

- Liegt die Seite auf HTTPS, verlangt der Browser `wss`. Der Client nutzt dann den
  Host der Seite und den Pfad `/ws`; TLS endet am Reverse-Proxy
  ([Distribution](DISTRIBUTION.md)). Der Game-Server selbst spricht kein TLS.
- WebSockets laufen über TCP, auch für Standalone-Clients. Bei Paketverlust
  entstehen eher kurze Hänger als mit UDP.
- Der Boot-Preload holte am 2026-11-30 rund 800 Einzeldateien, der
  Hintergrund-Preload rund 2.300; mit den Dateien vom 2026-12-02 sind es mehr,
  ungezählt. Das ist über HTTP/1.1 langsam; Bündeln in wenige Pakete oder Atlanten
  ist offen.
- Vorgeladene Dateien bleiben als Bytes im Speicher, darunter die Item-Tabelle
  mit rund 7 MB.
- Webserver unterscheiden Groß- und Kleinschreibung. Abweichende Schreibweisen
  in JSON-Verweisen fallen unter Windows nicht auf.
- Browser drosseln Hintergrund-Tabs; Verbindungsabbrüche sind dort möglich.
  Run In Background hilft nur, solange der Tab sichtbar bleibt.
- WebAssembly 2023 setzt laut Unity-Dokumentation Chrome 91, Firefox 89 oder
  Safari 16.4 voraus; ältere Browser laden den Client nicht.
- OGG-Sounds spielen im Browser nicht: beim ersten Spell-Sound am 2026-11-30 in
  Chromium meldete Unity `Streaming of 'ogg' on this platform is not supported`,
  der `LazyAudioLoader` bekam keinen Clip. Die Sounds unter `Art/sounds` liegen
  als OGG vor.

## Nachweis

Siehe [Projektstatus](PROJECT_STATUS.md) für den geprüften Umfang. Die
Preload-Listen wurden am 2026-12-02 erweitert, ohne dass ein Web-Build gebaut
oder im Browser geladen wurde; ob Charakter-Formular, Progression, Loot,
Power-Sheets und Parallax im Browser laden, ist ungeprüft.

Reviewed: 2026-12-02 (Start-Reihenfolge und Preload-Listen gegen den Code, abends um `combat/equipment.json` und die Item-Regeldateien ergänzt; kein Web-Build); 2026-11-30
