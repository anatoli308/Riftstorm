# Isometric 2D Map

The Game scene uses the existing Grid/World (Isometric Z As Y), with a 192x192
starter region built from Assets/Art/tiles. It includes six village buildings,
a spawn plaza, garden plots, two river crossings, a pond and a ruined outpost.
This is a finite authored starting region, not an infinite streamed MMO world.
The editor builder uses the configured seed for parts of the decoration; it does
not generate a random settlement or synchronize a persistent world seed at runtime.
There is currently no separate enterable cave or dungeon in this map flow.

The read-only Dreadmyst reference separates map-cell terrain, collision, zone and
area data from client rendering and loads server maps through a map manager.
Riftstorm does not yet have an equivalent runtime map/instance lifecycle.

## Editing

- Open Assets/Scenes/Game.unity.
- Select the "Riftstorm Isometric" palette in Unity's Tile Palette window.
- Paint Meadow, Track, Paving, Shore and Water terrain on Grid/World.
- The terrain tiles select their atlas phase automatically from the cell position.
- Paint visible walls and props on Grid/Buildings and roofs on Grid/Roofs.
- Paint Solid Footprint on Grid/Obstacles wherever movement must be blocked.
- Paint transparent flowers on Grid/Ground Details.
- Directional houses, trees, bridges and settlement props are separate palette
	entries. Choose the baked view rather than rotating a sprite in XY.
- Terrain Transitions and Water Edges contain faded neighbour-aware overlays;
	World retains the continuous meadow beneath them.
- Paint Soft terrain palette entries on Terrain Transitions (roads/paving/shore)
	or Water Edges (water) for neighbour-aware fading when manually extending the map.
- Move the fifteen Player Spawns to clear, walkable tile centres.
- Save the scene before starting the existing server/client workflow through Boot.

Palette and generated Tile assets: Assets/Art/tiles/IsometricDemo/.
Original images are unchanged. Ground uses 128x64-pixel diamonds in 1 by 0.5
unit cells, with slight alpha coverage beyond the diamond boundary. The earlier
64x32 downsample and strict mask caused visible cracks; per-tile texture repetition
also made the original grass look like separate patches.

ContinuousTerrainTile samples the larger patch images across world coordinates.
Each terrain material needs one texture atlas and one paintable Tile asset, not
a texture for every cell. Source image changes invalidate the generated cache.
Raised artwork uses a foot pivot and keeps its native isometric projection.

Detailed props preserve source resolution, crop empty canvas margins and remove
only border-connected opaque backgrounds when a keyed image needs it. Their world
width is configured per family in starter_world.json. Houses replace the old
repeated stone-wall/flat-roof placeholders; trees, bushes, a well, carts, camp props
and plank bridges add environmental detail.

The isometric grid itself need not be visibly angular. Hard material boundaries
and placeholder buildings caused that appearance. SoftTerrainTile fades terrain
at exposed neighbour edges while retaining its continuous phase. These overlays
are visual, not the source of server walkability.

## Physics And Networking

Gameplay positions, picking, range checks and projectiles use XY; Z is rendering
depth. The camera is orthographic and looks straight into XY. Do not tilt it to
obtain isometry: the artwork and Grid already supply that projection.

World and the visual layers have no blocking collider. Obstacles uses layer 8 (WorldObstacles), a static
Rigidbody2D, TilemapCollider2D and CompositeCollider2D. Solid Tiles use Grid
collider geometry rather than the tall artwork outline. Buildings are blocked
scenery, while the ruined outpost is accessible. Interiors, quests and village
NPC interactions are not implemented by this world authoring tool. Keep collision cells at
Z=0; use separate visual layers for elevated Z-as-Y artwork.

Player and NPC prefabs use kinematic 2D bodies and selection triggers. Manual
foot-circle sweeps stop/slide at walls on both server and predicted client.
Initial touching/partial overlap hits allow separating and tangential movement;
moving into the wall is still stopped. The movement-contact menu reproduces this
case against a real BoxCollider2D.
Movement remains intent-driven and server authoritative. This does not add
pathfinding: a click still requests straight-line movement.

IsometricMapSpawn places new players and players already connected during map
loading on authored spawn anchors. The same positions are used for respawning.

## Verification

Editor tools are under Riftstorm/2D. Build Starter Open World deliberately replaces
the generated map layers, but preserves HUDs, managers and other scene objects.
It refuses unsaved scenes and first backs up the original saved Game scene to
Assets/Scenes/Backups/Game_before_open_world.unity; the later detailed upgrade also
keeps Assets/Scenes/Backups/Game_before_detail_upgrade.unity. The JSON layout is in
Assets/StreamingAssets/maps/starter_world.json. Save manual map changes before
testing, and back them up before deliberately regenerating the region.

Validate Starter World checks tile edges, real building sweeps, spawn clearance
and connections to the four main roads and both river routes. Capture Map Preview
renders real player atlas layers without entering Play Mode.

Validate Movement Contacts checks touching-wall release, tangential sliding,
blocking and all eight direction round-trips. The actual FLARE player rows are
0=W, 1=NW, 2=N, 3=NE, 4=E, 5=SE, 6=S, 7=SW. The earlier reversed North/South mapping
made vertical walking animations appear inverted; resetting the prefab is not
the fix. Movement and input stay on the same XY plane.

The check also invokes the real PlayerCharacter prefab's shared movement simulator
with up/down inputs. Validate Terrain Transitions measures opaque interiors and
faded exposed edges in all four soft-terrain atlases. These are focused engine
checks, not a complete live multiplayer playtest.

The player nametag anchor is at the prefab origin; UnitNameTag adds 0.8 world units
in screen-up direction. The separately authored NPC anchors are unchanged.

Logs/starter-world-validation.txt records the actual Unity checks.
The existing saved world was revalidated on 2026-11-29; all 15 spawn anchors
also resolved to the Falkenfurt region's ground tiles. This does not verify
multiplayer region routing or future dungeon transitions.
Logs/isometric-map-preview.png shows the village, and Logs/starter-world-overview.png
shows the whole region. Runtime and editor builds
were checked; a live server/client Play Mode session remains to be tested.

Reviewed: 2026-11-01 (map authoring, render/physics checks; live multiplayer unverified)