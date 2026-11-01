# Copilot-Setup Und Dokumentationspflege

## Übernommen Und Angepasst

Das Setup übernimmt RemakeSoFs Organisationsprinzip: kleiner Einstieg, gescopte
Themenregeln und ein System-/Dokumentationsindex. Es kopiert keine FPS-Bewegung,
Einheitenumrechnung, XZ-Physik, SoF-Service-Namen oder fremde Package-Versionen.

[Copilot-Einstieg](../.github/copilot-instructions.md) und die vier verlinkten
Instruction-Dateien sind die Regelquelle. Es gibt keine parallel eingebetteten
paths-Blöcke, keine automatischen Install-Hooks und keine zweite Regelkopie in README.

## Arbeitsablauf

1. Aktuelle Systemdoku und passende Regeln lesen; historische Referenzen erkennen.
2. Die relevante Implementierung und einen fokussierten Gegencheck identifizieren.
3. Kleine Änderung durchführen, unmittelbar prüfen, dann Dokumentation nachziehen.
4. Verifikation nach Rollen/Ebenen nennen: Code, Unity, Physics, Rendering, Multiplayer.
5. Ungeprüfte Ziele nicht als fertig dokumentieren.

Prompt-Vorlagen unter `.github/prompts/` bieten Implementierung, Review und
gezielten Doku-Abgleich. Sie referenzieren Regeln statt sie zu duplizieren.

## Strukturelle Checks

```text
python -m pip install -r Tools/Scripts/project_checks/requirements.txt
python Tools/Scripts/project_checks/check_project_docs.py
```

In VS Code: Task Riftstorm: Check Documentation. Der Check prüft gültige
Frontmatter/Globs, lokale Links, Datumsfelder, Referenzindex, manifeste Versionen
in der README und die lokale MCP-Konfiguration. Die GitHub-Workflow-Datei führt
denselben Check bei Pull Requests und Pushes aus.

Das erzwingt überprüfbare Struktur, nicht semantische Wahrheit. Verhalten, offene
Punkte, RPCs und historische Audit-Aussagen müssen beim betroffenen Change weiterhin
gegen Code und Tests geprüft werden. Keine Datumsstempel als Ersatz für Review.

## Aktuelle Grenzen

Die Docs enthalten geprüfte Bootstrap-/Authority-/Map-Fakten, aber keinen heutigen
vollständigen Combat-, Backend- oder Multiplayer-Audit. Details und offene Punkte:
[Projektstatus](PROJECT_STATUS.md). Quellenhistorie: [Referenzen](../referenzen/README.md).

Unity MCP ist getrennt beschrieben: [Setup und Prüfgrenzen](UNITY_MCP.md).

Lokale Verifikation am 2026-11-01: fünf Checker-Regressionstests erfolgreich,
18 gepflegte Dokumente ohne Strukturfehler, keine strikten Pylance-Diagnosen am
Checker. Der GitHub-Workflow wurde noch nicht remote ausgeführt.

Reviewed: 2026-11-01