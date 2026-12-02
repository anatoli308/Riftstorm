# Maps

The world consists of cell maps. Each map is a prefab in Assets/Prefabs/Maps, and
the Game scene holds thirteen of them side by side below one "Maps" object. A map
change is a server-side teleport to another map in the same scene. There is no
streaming, no instancing and no per-player loading of maps.

The maps, their NPC spawns and their passages were converted from the original
Dreadmyst data. That data now lies inside the project; nothing is read from
backup_stuff or other folders any more.

## Where Things Are

| What | Where |
|---|---|
| Map prefabs (27) | Assets/Prefabs/Maps |
| Tile assets and the tilemap material | Assets/Prefabs/Tiles, mirroring the folders of Assets/Art/tiles |
| Map images | Assets/Art/tiles (category folders such as tree, grass, cave) |
| Source data of the prefabs | Assets/StreamingAssets/maps |
| Runtime code | Assets/Scripts/Runtime/Game/World |
| Builder, placement, checks | Assets/Scripts/Editor/Maps |
| Reference renderer and comparison | Tools/Scripts/map_tools |

Assets/StreamingAssets/maps holds the 28 `.map` files, `maps.json` (id, name,
start position), `sprite_hotspots.json`, `npc_spawns.json`,
`object_templates.json`, `object_spawns.json`, `object_models.json`, three
`.sa` animation descriptions and `parallax.json`. Two of them are read at
runtime: `maps.json` (map id to name,
[MapNames](../Assets/Scripts/Runtime/Game/World/MapNames.cs)) and
`parallax.json`; the web client preloads exactly these two. Everything else is
read by the builder only and carries no leading underscore, so that the web
client does not preload it. Object names in `object_templates.json` still contain
the original place name "Dreadmyst Island".

## Cell Map Format

Read by [CellMapFile](../Assets/Scripts/Runtime/Game/World/CellMapFile.cs) and by
[map_file.py](../Tools/Scripts/map_tools/map_file.py). Both were checked by
parsing all 28 files to their exact end. Little endian:

- `int32 size` (the map is square), `int32 textureCount`, zero-terminated names.
- `int32 cellCount`; per cell `int32 id` (`y * size + x`), `uint8 flags` and three
  layers, each `uint8 has` followed, if set, by `int32 textureIndex` and
  `float32 scale`. Scale 0 keeps the image size; a negative value mirrors it.
- `int32 terrainTextureCount` and names; if not zero, `int32 count` and pairs
  `(terrainId, textureIndex)`, then optional zone and area pair tables.
- Flag `0x20` marks a cell unwalkable. `0x40` appears on walls and trees and is
  read as sight blocking; that meaning is inferred and not used yet.

## Coordinates, Drawing And Distances

[CellMapSpace](../Assets/Scripts/Runtime/Game/World/CellMapSpace.cs) owns the
conversion. A cell is 64x32 pixels at 64 pixels per unit. Map position `(x, y)`
maps to the grid cell `(size - 1 - y, size - 1 - x)` and to the grid position
`((x - y) / 2, (2 * size - x - y) / 4)`. Images are anchored at the cell centre
with the pivot from `sprite_hotspots.json`; without an entry the pivot is
`(w / 2, h / 1.25)`.

- World: soft-edged ground blocks, one per 13x13 cells, in Chunk mode. Only
  fanadin, arena and gmisland have ground blocks.
- Layer 1 and Layer 2: always below units. Layer 3: sorted against units per tile.
  Each layer is split into tilemaps of 20x20 cells, because the renderer prepares
  every tile of a visible tilemap each frame. Each region's culling bounds are
  widened by the overhang of its sprites, otherwise tall trees just outside the
  view disappear.
- Map images keep their size and are imported uncompressed (most sizes are not
  divisible by four). fanadin alone uses 2780 of the 3088 images.

The projection squeezes the map: one cell is 0.71 world units along the screen's
horizontal and 0.35 along its vertical. `CellMapSpace.CellDistance` measures a
world offset in cells. Since 2026-12-02 every combat range uses it: NPC ranges,
spell ranges, projectiles, area radii and movement effects (see
[Combat](COMBAT.md)).

## Sorting Orders And Parallax

| Sorting order | What |
|---|---|
| -1100 (+ layer index) | parallax layers with depth `behind` |
| -1000 | ground blocks (World) |
| -900, -800 | Layer 1, Layer 2 |
| -700 (+ layer index) | parallax layers with depth `ground` |
| -600 | ground loot at rest ([Progression and Items](PROGRESSION_AND_ITEMS.md)) |
| 0 | Layer 3, units, loot in flight; sorted by Y |
| 10000 (+ layer index) | parallax layers with depth `overlay` (also above spell effects) |

`parallax.json` assigns a named layer set to each map:
`fadeSeconds` (cross-fade on a map change), `sets` (name to `scale` and
`layers[]`) and `maps` (map name to set name or null). A layer has `image`
(texture key below Art), `speed` (FLARE's unit-free factor: 0 is glued to the
map, -1 to the screen), `fixedSpeed` `[x, y]` (map cells per frame at 60 fps),
`depth` (`behind`, `ground`, `overlay`) and optional `opacity` and `tint`. The
shipped file defines four sets (space, rain, snow, fog) at scale 1/3. It assigns
`space` to `hyperspace`, the one map whose FLARE source names parallax layers
(not placed in the Game scene), and, as a Riftstorm choice to make the feature
visible, `fog` at half opacity to the two caves `wolf_cave_1` and `goblin_cave`.
All other maps have no set. [MapParallax](../Assets/Scripts/Runtime/Game/Parallax/MapParallax.cs)
draws the layers on clients only, as quads below the owner's camera; the
"Weather effects" setting turns them off. Implemented on 2026-12-02 and checked
by 35 EditMode tests and a render probe in the editor; not seen in a running
client.

## Map Prefabs

A map prefab is a Grid (Isometric Z As Y, cell 1 x 0.5) with a
[WorldMap](../Assets/Scripts/Runtime/Game/World/WorldMap.cs) and these children:

- World, Layer 1 to 3: artwork as described above.
- Obstacles: movement blocking, see below.
- Player Spawns: up to fifteen anchors on the walkable cells nearest the map's
  start position. Players respawn on the map they are on.
- NPCs: one Flare_NPC instance per spawn, with its `npc_template` entry and
  facing. Its level between `min_level` and `max_level` follows from the spawn
  position, so that server and clients agree without replication. The placer
  ([MapContentPlacer](../Assets/Scripts/Editor/Maps/MapContentPlacer.cs)) also
  writes the spawn row of `npc_spawns.json` into `NpcController.m_Spawn`:
  `respawn_time` (seconds; 0 or less never respawns), `wander_distance` (cells,
  only with `movement_type` 1) and `call_for_help`. A hand-placed NPC has the
  defaults: no respawn, no wandering, calls for help. Behaviour:
  [Combat](COMBAT.md).
- Portals: one [MapPortal](../Assets/Scripts/Runtime/Game/World/MapPortal.cs) per
  passage, with target map id, arrival cell, required item and reach.

Maps can be edited by hand in the prefab: paint on the tilemaps with the Tile
assets, move or add Flare_NPC instances, add MapPortal objects. New obstacle
cells need the Solid Footprint tile on an Obstacles tilemap (layer 8, tile anchor
`(0.5, 0.5, 0.5)`).

Menu Riftstorm/Maps/Build All Map Prefabs
([MapPrefabBuilder](../Assets/Scripts/Editor/Maps/MapPrefabBuilder.cs)) rebuilds
every prefab from the source data and overwrites hand edits. It is only needed
again if the conversion itself changes. `debug.map` has no cells and gets no
prefab.

## Game Scene And Map Changes

Menu Riftstorm/Maps/Place Maps In Game Scene
([GameSceneMaps](../Assets/Scripts/Editor/Maps/GameSceneMaps.cs)) replaces the
scene's "Maps" object with instances of the prefabs of all maps that have a
start position in `maps.json`: fanadin (id 1) at the origin, then wolf_cave_1,
goblin_cave, arena, stormrock_ruins, fort_nasu, fort_amir, dilapidated_sewers,
gmisland, wizards_tower_2, st_maria_3, st_maria_1 and temple_of_mez_1 to its
right, 100 units apart. The other fourteen prefabs are not in the scene; the
original data has neither an entry, NPCs nor passages for them. After placing, it
assigns the in-scene network ids of the NPCs and saves the scene.

"Maps" carries [WorldMaps](../Assets/Scripts/Runtime/Game/World/WorldMaps.cs)
(lookup by id or position, start map, placing players),
[MapTransitions](../Assets/Scripts/Runtime/Game/World/MapTransitions.cs), the
shared NPC atlas cache and the NPC visibility (see
[Architecture](ARCHITECTURE.md)). The scene root "GroundLoot" (a NetworkObject
outside "Maps") does not belong to the map menus; after placing maps again,
check that it still exists once and rerun the network id check.

MapTransitions runs on the server only. Every three network ticks it compares
each player's cell with the portals of the map the player stands on. Entering a
portal's cell teleports the player to the target cell, makes the target map the
respawn map, and the camera jumps instead of gliding. A portal inside a wall has
reach 1 and also triggers from the neighbouring cells. A player arriving on a
portal cell must step off it before it triggers again. A portal with a required
item does nothing for a player who does not carry that item; there is no message
yet.

Deviations from the original: there, passages are clicked, dungeons are instanced
and have a party size and level requirement. Here they trigger by walking, all
players share one copy of each map, and only the required item is checked.
Animated passage models (obelisk, instance entrance) show their first frame as a
still image; its placement is derived from the animation data, not confirmed
against the original client. Chests, waypoints, zone and area names, the
sight-blocking flag and `.psi` particle entries are not converted.

## Physics

Gameplay positions, picking, range checks and projectiles use XY; Z is rendering
depth. The camera is orthographic and looks straight into XY.

Movement blocking comes from the cell flags, not from artwork.
[MapObstacleBuilder](../Assets/Scripts/Editor/Maps/MapObstacleBuilder.cs) builds
Obstacles on layer 8 (WorldObstacles): tilemaps of 16x16 cells without a
renderer, each with a static Rigidbody2D and a TilemapCollider2D holding one grid
shape per unwalkable cell, plus a blocked ring around the map. Three engine
facts shape this:

- A CompositeCollider2D drops cells that touch others only at a corner (2811 of
  39672 on fanadin), so there is no composite.
- On a Z-as-Y grid the cell collider sits 0.125 units below the drawn cell unless
  the tilemap's `tileAnchor` is `(0.5, 0.5, 0.5)`.
- `Collider2D.ClosestPoint` visits every shape of its collider: 2.6 ms on one
  collider with 40000 shapes, 15 microseconds with 256. Hence the regions.

[WorldCollision2D](../Assets/Scripts/Runtime/Game/Movement/WorldCollision2D.cs)
sweeps a foot circle that stops and slides at walls, on the server and in the
predicted client. A circle cast reports one hit per collider. While the circle
touches a wall and moves along or away from it, that touch is the only hit and
hides every wall behind it; the sweep therefore steps 0.02 units clear of the
touched wall and casts again. Teleport spell effects (`ServerTeleportTo`) still
place a unit without a collision check. Movement remains intent-driven and server
authoritative, without pathfinding.

## Verification

Riftstorm/Maps/Validate Placed Maps
([MapChecks](../Assets/Scripts/Editor/Maps/MapChecks.cs)) writes
Logs/map-validation.txt. Result on 2026-12-02 for the saved scene, 40 of 40
checks passed:

- Per map: every blocked cell has a collider, no walkable data cell is blocked or
  too tight for the foot circle (fanadin: 39672 blocked, 33355 walkable).
- Per map: spawn anchors free and on the map; twelve walkers x 1000 steps in
  changing directions, every fourth at 0.8 units per step, none ended inside an
  obstacle or off the map.
- Per map: every passage stands on its map, leads to a placed map and arrives on
  a free position (33 passages).
- 817 NPCs, 817 distinct in-scene network ids, none without a template, none
  spawning with observers. Three stand on blocked cells, as in the source data.

Since 2026-12-02 the NPC line also reports the spawn data without failing on it.
Prefabs and scene were rebuilt that day (Build All Map Prefabs, Place Maps In
Game Scene, Validate Placed Maps): 40 of 40 checks passed and the NPC line ends
with "0 never respawning, 497 wandering, 817 calling for help". Prefabs built
before that day show "817 never respawning, 0 wandering" and nothing respawns or
wanders.

[check_scene_network_ids.py](../Tools/Scripts/map_tools/check_scene_network_ids.py)
confirmed 818 distinct ids in the saved scene file: the 817 NPCs and the
"GroundLoot" object.

`MapChecks.Capture` renders a map position at the original pixel scale;
[render_reference.py](../Tools/Scripts/map_tools/render_reference.py) draws the
same view from the map file, and
[compare_views.py](../Tools/Scripts/map_tools/compare_views.py) compares both.
Mean difference per channel on 2026-12-02: fanadin 3.08 and 2.90 of 255 (two
positions, at most 0.10 % of the pixels differing by more than 48), wolf_cave_1
0.13, fort_amir 0.03; best alignment at a shift of zero pixels each time. The
images were compared by script only, not judged by eye.

EditMode tests: CellMapTests (format, coordinates, cell distance),
MapTransitionTests (which cells trigger a passage, where it arrives),
WorldCollisionTests (a walled room on two colliders), WorldChatTests (map
bounds). 57 of 57 EditMode tests passed on 2026-12-02 when the maps were
verified; 943 of 943 at the end of that day, including CellRangeTests,
ParallaxTests and the NPC spawn rules in NpcAiTests.

Play Mode on 2026-12-02 in the editor:

- Client at the Multiplayer Play Mode server: connected with all thirteen maps in
  the scene, 22 NPCs shown near the start, console without errors. Longest frame
  while loading the scene 3.6 s; afterwards PlayerLoop 12.3 ms on average.
- The editor as host (not a supported setup, used because the server process
  cannot be driven by the tooling): walking onto "Wolf's Den" arrived on
  wolf_cave_1 at cell (56.5, 65.5) with the camera on the player; the return
  passage led back; touching a wall passage of goblin_cave from the neighbouring
  cell arrived on fanadin; "Abandoned Barracks" did nothing without item 1131 and
  led to fort_nasu with it.

Not tested: map changes with a remote client, a second client, a standalone or
web build, the laptop; respawn, wandering, call for help and parallax in a
running game. Validate Movement Contacts (Riftstorm/2D) still checks the
sweep against a BoxCollider2D.

Reviewed: 2026-12-02 (maps as before; NPC spawn data, sorting orders, parallax and ranges added the same day without a play test)
