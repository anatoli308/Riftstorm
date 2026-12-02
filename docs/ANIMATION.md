# FLARE-Animation Und Layer

Aktueller Einstieg: [GamePlayerBootstrap](../Assets/Scripts/Runtime/Game/Bootstrap/GamePlayerBootstrap.cs).
Die Visuals werden als Child-Hierarchie des Player-NetworkObjects aufgebaut.
Ein Dedicated Server ohne Client-Rolle baut dort keine Sprites/Kamera; nur der
Owner erhält die automatisch angebundene Kamera.

## Datenfluss

1. FlareAtlasLoader lädt JSON aus dem Atlas-Ordner des gewählten Körpers
	(StreamingAssets/player_male oder player_female, aus
	`progression/appearance.json`) und Texturen aus dem gleichnamigen Art-Ordner
	über den vorhandenen Loader-/Cache-Pfad. Art liegt im Editor
	unter Assets, im Build unter StreamingAssets.
2. FlareLayerAnimator stellt einzelne Körper-/Ausrüstungs-Layer dar.
3. FlareCharacter koordiniert Animation und FLARE-Richtungsindex.
4. PlayerMovement bindet Visuals; PlayerCombatVisuals und EquipmentVisuals übernehmen
	Kampf- bzw. Ausrüstungsdarstellung. PlayerArmorVisuals tauscht die Körper-Layer
	für angelegte Rüstung ([Progression und Items](PROGRESSION_AND_ITEMS.md)).

Körperlayer und dedizierte MainHand/OffHand/Ranged-Layer bleiben getrennt.
SortingGroup hält den Charakter bei der Y-Sortierung als Einheit zusammen;
Layer-Reihenfolge entscheidet innerhalb des Charakters.

## Koordinaten Und Grenzen

Sprites bleiben in XY. Der isometrische Eindruck kommt aus Artwork/Grid, nicht aus
90-Grad-X-Rotation. UnitDirectionUtil konvertiert Gameplay-Richtungen in FLARE-Indizes;
PlayerCombat/NpcController-Facing ist Datenzustand, kein gekippter Root-Transform.

Die tatsächlichen importierten Player-Atlasreihen sind 0=W, 1=NW, 2=N, 3=NE,
4=E, 5=SE, 6=S, 7=SW. UnitDirectionUtil bildet die Gameplay-Richtungen zentral
darauf ab. Die frühere umgekehrte Nord-/Süd-Annahme wurde gegen reale Atlasbilder
korrigiert; der Test umfasst alle acht Hin-/Rückkonvertierungen und echte
Player-Prefab-Simulation. NPC-Facing und MUGEN-Hitboxrotation sind nachgezogen.

Die Art-Texturen kopiert ein Build-Schritt nach StreamingAssets/Art; Details und
Nachweisgrenzen stehen im [Web-Build](WEB_BUILD.md). Dedicated-Server-Builds
erhalten keine Art-Kopie.

Ältere Import-/Richtungsnotizen: [Referenzindex](../referenzen/README.md).
Welt-/Kameravertrag: [Map](ISOMETRIC_MAP.md). Diese Seite ist kein MUGEN-Vollständigkeitsaudit.

Reviewed: 2026-12-02 (Körperordner je Geschlecht, Rüstungs-Layer; ohne Spieltest); 2026-11-30 (Texturpfad; übrige Abschnitte 2026-11-01)
