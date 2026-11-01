# Unity MCP

## Auswahl Und Version

[MCP for Unity von CoplayDev](https://github.com/CoplayDev/unity-mcp) ist ein
Community-Bridge-Projekt, kein offizielles Unity-Produkt. Der geprüfte Release
[v10.3.0](https://github.com/CoplayDev/unity-mcp/releases/tag/v10.3.0) unterstützt
Unity ab 2021.3 und Python ab 3.10, also die verwendete Unity-6-/Python-Umgebung.

Das Editor-Paket ist in [manifest.json](../Packages/manifest.json) auf
`https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#v10.3.0` gepinnt.
Der Server verwendet `mcpforunityserver==10.3.0`, nicht latest/main/beta.

## Lokaler Aufbau

- Unity-Paket: MCP for Unity im Package Manager, nach Unitys Paketauflösung.
- Server: lokaler Python-Prozess, ausschließlich `127.0.0.1:8080`.
- VS Code: [mcp.json](../.vscode/mcp.json) verbindet unity-riftstorm mit `/mcp`.
- [Start-Task](../.vscode/tasks.json): Riftstorm: Start Unity MCP.
- Der Start-Task deaktiviert Server-Telemetrie. Er startet nicht automatisch beim
  Öffnen des Projekts; globale Freigaben oder Remote-Zugriff werden nicht aktiviert.

Die vorhandene `.vscode/mcp.json` wird verwendet. Der neue portable VS-Code-Ansatz
mit `.mcp.json` hat ein anderes Schema; nicht beide parallel mit gleichen Servern
anlegen. Die aktuelle lokale VS-Code-Konfiguration bleibt nutzbar.

## Einmalige Einrichtung

1. Unity öffnen und die Paketauflösung/Scriptkompilierung abschließen lassen.
2. Im vorhandenen Projekt-Python uv installieren: `python -m pip install uv`.
   Auf dieser Maschine liegt der Runner im Projekt-venv; der Windows-Task nutzt ihn.
3. Den Task Riftstorm: Start Unity MCP starten. Bei belegtem Port nicht den fremden
   Prozess stoppen; URL/Task/Unity-Panel bewusst auf einen freien Port abstimmen.
4. Unity: Window > MCP for Unity. Lokalen HTTP-Modus mit
   `http://127.0.0.1:8080` wählen und die Verbindung/Session starten.
   Bei extern gestarteter Task keinen zweiten Server über das Panel starten.
5. VS Code: MCP: List Servers, unity-riftstorm starten und Konfiguration prüfen.
   Nur verstandene Vertrauens-/Tool-Abfragen bestätigen.

Server manuell, mit deaktivierter Telemetrie in der Umgebung:

```text
uvx --from mcpforunityserver==10.3.0 mcp-for-unity --transport http --http-url http://127.0.0.1:8080 --default-instance Riftstorm
```

Stoppen über den Task/Terminal, der den Prozess gestartet hat. Unity darf keine
fremden Serverprozesse übernehmen oder mehrere Instanzen unbemerkt teilen.

## Verbindung Nachweisen

- `/health` prüft nur den Server, nicht die Editor-Verbindung.
- `/api/instances` zeigt verbundene Unity-Instanzen; zuerst Riftstorm identifizieren.
- Im Copilot-Chat die MCP-Ressourcen/Tools auflisten, Riftstorm ausdrücklich als
  aktive Instanz wählen und nur Editor-State/Console lesen. Andere offene Projekte
  wie RemakeSoF dürfen nicht als stiller Default für Mutationen dienen.
- Erst eine erfolgreiche, sichtbare Tool-Antwort aus unity-riftstorm beweist,
  dass dieser Chat den Editor erreicht. Fehlende Tools ggf. nach Reload freigeben.
- Ein Serverprozess, installierter UPM-Eintrag oder plausibler Antworttext allein
  ist kein vollständiger Integrationsnachweis.

Sicherheitsvertrag: [MCP Instructions](../.github/instructions/mcp-security.instructions.md).
Publisher-Befehle: [Server README](https://github.com/CoplayDev/unity-mcp/blob/v10.3.0/Server/README.md).
Schema/Trust: [VS Code MCP](https://code.visualstudio.com/docs/copilot/customization/mcp-servers).

## Nachweis Vom 2026-11-01

- Unity hat das Editor-Paket 10.3.0 in die Lockdatei aufgelöst.
- Python-Server 10.3.0 installiert und seine tatsächlichen CLI-Optionen geprüft.
- Temporärer loopback HTTP-Server antwortete auf `/health` mit Version 10.3.0.
- `/api/instances` enthielt noch keine verbundene Unity-Session. Native Unity-MCP-
   Tools waren in diesem Chat noch nicht verfügbar; keine vollständige Integration
   behauptet. Zum Verbinden Start-Task und Unity-Session wie oben verwenden.
- Der temporäre Testserver wurde anschließend gestoppt; kein heimlicher Dauerserver.

## Späterer Verbindungsnachweis

Die vom Nutzer gestartete Session wurde am 2026-11-01 erfolgreich verwendet:
Riftstorm als einzige Instanz identifiziert, Custom-Tools/Editorzustand gelesen,
native Console-/Menüaufrufe und project-scoped Codeausführung ausgeführt.
Map-Aufbau und die Bewegungs-/Terrainprüfungen liefen über diese Editorverbindung.
Einzelne Domain-Reloads können laufende Calls unterbrechen; schwere Kartenimports
sollen nicht nach einem Timeout blind doppelt gestartet werden.

Reviewed: 2026-11-01 (Quellen und Konfiguration; Live-Verbindungsstatus separat prüfen)