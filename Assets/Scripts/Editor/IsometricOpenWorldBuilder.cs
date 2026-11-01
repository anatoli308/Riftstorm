using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Riftstorm.Game.Movement;
using Riftstorm.Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Riftstorm.EditorTools
{
    /// <summary>Authors a connected, finite starter region on the user's existing World grid.</summary>
    public static class IsometricOpenWorldBuilder
    {
        private const string ScenePath = "Assets/Scenes/Game.unity";


        /// <summary>Backs up the saved scene, then replaces only generated map layers and spawn anchors.</summary>
        [MenuItem("Riftstorm/2D/Build Starter Open World")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { throw new InvalidOperationException("Stop Play Mode before building the world."); }
            Definition definition = JsonConvert.DeserializeObject<Definition>(File.ReadAllText(Application.streamingAssetsPath + "/maps/starter_world.json"));
            if (definition == null || definition.Width < 32 || definition.Height < 32 || definition.SpawnCells.Length != 15)
            {
                throw new InvalidDataException("Starter world needs a valid size and fifteen spawn cells.");
            }
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); }
            if (scene.isDirty) { throw new InvalidOperationException("Save Game before building the starter world; unsaved edits were preserved."); }
            Scene previous = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);
            try
            {
                string backup = "Assets/Scenes/Backups/Game_before_detail_upgrade.unity";
                Directory.CreateDirectory("Assets/Scenes/Backups");
                if (!File.Exists(backup)) { AssetDatabase.CopyAsset(ScenePath, backup); }
                Tilemap world = FindWorld(scene);
                Grid grid = world.GetComponentInParent<Grid>();
                world.ClearAllTiles();
                foreach (string name in new[] { "Obstacles", "Player Spawns", "Buildings", "Roofs", "Ground Details", "Terrain Transitions", "Water Edges" })
                {
                    Transform child = grid.transform.Find(name);
                    if (child != null) { Object.DestroyImmediate(child.gameObject); }
                }
                Material material = AssetDatabase.LoadAssetAtPath<Material>(IsometricTileImporter.Folder + "/Tile Unlit.mat");
                world.GetComponent<TilemapRenderer>().sortingOrder = -1000;
                world.GetComponent<TilemapRenderer>().sharedMaterial = material;
                Dictionary<string, ContinuousTerrainTile> terrain = new();
                foreach (KeyValuePair<string, string> entry in definition.Terrain) { terrain.Add(entry.Key, IsometricTerrainTiles.Create(entry.Key, entry.Value)); }
                Dictionary<string, Tile> tiles = new();
                Dictionary<string, Tile[]> families = IsometricEnvironmentArt.Import(definition);
                foreach (KeyValuePair<string, string> entry in definition.Tiles)
                {
                    tiles.Add(entry.Key, IsometricTileImporter.Create(entry.Key, entry.Value, entry.Key == "Water", false));
                }
                Tile footprint = GetFootprint();
                Tilemap solids = CreateLayer(grid, "Obstacles", material, 0);
                solids.gameObject.layer = WorldCollision2D.ObstacleLayer;
                Tilemap buildings = CreateLayer(grid, "Buildings", material, 0);
                Tilemap roofs = CreateLayer(grid, "Roofs", material, 20);
                roofs.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                roofs.color = new Color(0.7f, 0.72f, 0.68f);
                Tilemap details = CreateLayer(grid, "Ground Details", material, -900);
                PaintTerrain(world, solids, definition, terrain, terrain["Water"], footprint);
                IsometricVillageBuilder.Build(definition, world, solids, buildings, roofs, tiles, terrain["Paving"], footprint, families);
                Decorate(definition, world, solids, buildings, details, tiles, footprint);
                IsometricEnvironmentArt.Decorate(definition, world, solids, buildings, details, families, footprint);
                Tilemap transitions = CreateLayer(grid, "Terrain Transitions", material, -990);
                Tilemap waterEdges = CreateLayer(grid, "Water Edges", material, -980);
                IsometricTerrainTransitions.Apply(world, transitions, waterEdges);
                BuildSpawns(grid, world, definition);
                BuildColliders(solids);
                ExtendPalette(terrain, tiles);
                Validate(world, solids, definition);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[StarterWorld] 192x192 connected terrain, village, river crossings and clear player spawns saved.");
                EditorApplication.delayCall += IsometricMapPreview.Capture;
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                if (opened) { EditorSceneManager.CloseScene(scene, true); }
            }
        }

        /// <summary>Runs focused checks against the saved authored world without regenerating its layout.</summary>
        [MenuItem("Riftstorm/2D/Validate Starter World")]
        public static void ValidateCurrentWorld()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            Definition definition = JsonConvert.DeserializeObject<Definition>(File.ReadAllText(Application.streamingAssetsPath + "/maps/starter_world.json"));
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); }
            try
            {
                Tilemap world = FindWorld(scene);
                Tilemap solids = world.transform.parent.Find("Obstacles").GetComponent<Tilemap>();
                Physics2D.SyncTransforms();
                Validate(world, solids, definition);
                foreach (string name in definition.Terrain.Keys)
                {
                    ContinuousTerrainTile tile = AssetDatabase.LoadAssetAtPath<ContinuousTerrainTile>(IsometricTileImporter.Folder + "/" + name + " Terrain.asset");
                    IsometricTerrainTiles.ValidateEdges(tile);
                }
                File.AppendAllText("Logs/starter-world-validation.txt", "PASS: matching opaque tile-edge pixels for all five terrain atlases, building sweep and unobstructed plaza movement.\n");
            }
            finally { if (opened) { EditorSceneManager.CloseScene(scene, true); } }
        }

        /// <summary>Locates the existing user-created World tilemap.</summary>
        private static Tilemap FindWorld(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Tilemap map in root.GetComponentsInChildren<Tilemap>(true)) { if (map.name == "World") { return map; } }
            }
            throw new InvalidOperationException("Game needs its existing Grid/World tilemap.");
        }

        /// <summary>Creates paintable visual layers with the established material and Y sorting.</summary>
        private static Tilemap CreateLayer(Grid grid, string name, Material material, int order)
        {
            GameObject owner = new(name, typeof(Tilemap), typeof(TilemapRenderer));
            owner.transform.SetParent(grid.transform, false);
            Tilemap map = owner.GetComponent<Tilemap>();
            TilemapRenderer renderer = owner.GetComponent<TilemapRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.mode = order == 0 ? TilemapRenderer.Mode.Individual : TilemapRenderer.Mode.Chunk;
            return map;
        }

        /// <summary>Returns an invisible Grid-collision tile so art silhouettes do not define walkability.</summary>
        private static Tile GetFootprint()
        {
            string path = IsometricTileImporter.Folder + "/Solid Footprint.asset";
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (tile != null) { return tile; }
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.colliderType = Tile.ColliderType.Grid;
            AssetDatabase.CreateAsset(tile, path);
            return tile;
        }

        /// <summary>Paints continuous meadow, roads, village paving, shores and two river crossings.</summary>
        private static void PaintTerrain(Tilemap world, Tilemap solids, Definition definition,
            Dictionary<string, ContinuousTerrainTile> terrain, Tile water, Tile footprint)
        {
            int left = -definition.Width / 2;
            int bottom = -definition.Height / 2;
            BoundsInt bounds = new(left, bottom, 0, definition.Width, definition.Height, 1);
            TileBase[] floor = new TileBase[definition.Width * definition.Height];
            for (int row = 0; row < definition.Height; row++)
            {
                for (int column = 0; column < definition.Width; column++)
                {
                    int horizontal = left + column;
                    int vertical = bottom + row;
                    Vector3Int cell = new(horizontal, vertical, 0);
                    int river = definition.RiverX + Mathf.RoundToInt(Mathf.Sin(vertical * 0.075f) * 4f);
                    int riverDistance = Mathf.Abs(horizontal - river);
                    bool crossing = Mathf.Abs(vertical) <= 2 || Mathf.Abs(vertical + 38) <= 2;
                    bool pond = Mathf.Pow((horizontal + 43f) / 12f, 2f) + Mathf.Pow((vertical + 32f) / 9f, 2f) < 1f;
                    bool road = Mathf.Abs(horizontal) <= 2 || Mathf.Abs(vertical) <= 2
                        || Mathf.Abs(vertical + 38) <= 1 && horizontal >= 0 && horizontal <= 59;
                    bool plaza = Mathf.Abs(horizontal) <= 5 && Mathf.Abs(vertical) <= 5;
                    TileBase tile = terrain["Meadow"];
                    if (riverDistance < 6 || pond) { tile = terrain["Shore"]; }
                    if (road) { tile = terrain["Track"]; }
                    if (plaza || riverDistance < 6 && crossing) { tile = terrain["Paving"]; }
                    if (riverDistance <= 3 && !crossing || pond)
                    {
                        tile = water;
                        solids.SetTile(cell, footprint);
                    }
                    if (horizontal >= -22 && horizontal <= -16 && vertical >= -3 && vertical <= 4)
                    {
                        tile = terrain["Track"];
                    }
                    floor[row * definition.Width + column] = tile;
                    if (column == 0 || row == 0 || column == definition.Width - 1 || row == definition.Height - 1)
                    {
                        solids.SetTile(cell, footprint);
                    }
                }
            }
            world.SetTilesBlock(bounds, floor);
            world.RefreshAllTiles();
        }

        /// <summary>Places patch flowers, garden rows and scattered rocks without blocking the main routes.</summary>
        private static void Decorate(Definition definition, Tilemap world, Tilemap solids, Tilemap buildings,
            Tilemap details, Dictionary<string, Tile> tiles, Tile footprint)
        {
            Tile flowers = IsometricTileImporter.Create("Meadow Flowers", "Assets/Art/tiles/patch/white_flower_patch.png", false, false);
            Tile garden = IsometricTileImporter.Create("Garden Flowers", "Assets/Art/tiles/patch/orange_flower_patch.png", false, false);
            for (int horizontal = -definition.Width / 2 + 5; horizontal < definition.Width / 2 - 5; horizontal += 3)
            {
                for (int vertical = -definition.Height / 2 + 5; vertical < definition.Height / 2 - 5; vertical += 3)
                {
                    Vector3Int cell = new(horizontal, vertical, 0);
                    if (solids.HasTile(cell) || Mathf.Abs(horizontal) < 26 && Mathf.Abs(vertical) < 23
                        || Mathf.Abs(horizontal) <= 4 || Mathf.Abs(vertical) <= 4 || Mathf.Abs(vertical + 38) <= 3) { continue; }
                    float noise = Mathf.PerlinNoise((horizontal + definition.Seed) * 0.23f, (vertical + definition.Seed) * 0.23f);
                    if (noise > 0.7f)
                    {
                        buildings.SetTile(cell, tiles["Rock"]);
                        solids.SetTile(cell, footprint);
                    }
                    else if (noise < 0.3f) { details.SetTile(cell, flowers); }
                    else if (noise > 0.58f && horizontal < -35)
                    {
                        buildings.SetTile(cell, tiles["Mushrooms"]);
                    }
                }
            }
            for (int horizontal = -21; horizontal <= -17; horizontal += 2)
            {
                for (int vertical = -2; vertical <= 3; vertical++) { details.SetTile(new Vector3Int(horizontal, vertical, 0), garden); }
            }
        }

        /// <summary>Authors clear spawn anchors in the southern half of the village plaza.</summary>
        private static void BuildSpawns(Grid grid, Tilemap world, Definition definition)
        {
            GameObject owner = new("Player Spawns");
            owner.transform.SetParent(grid.transform, false);
            IsometricMapSpawn map = owner.AddComponent<IsometricMapSpawn>();
            SerializedObject serialized = new(map);
            SerializedProperty points = serialized.FindProperty("m_SpawnPoints");
            points.arraySize = definition.SpawnCells.Length;
            for (int index = 0; index < definition.SpawnCells.Length; index++)
            {
                int[] cell = definition.SpawnCells[index];
                GameObject point = new("Spawn " + (index + 1));
                point.transform.SetParent(owner.transform, false);
                point.transform.position = world.GetCellCenterWorld(new Vector3Int(cell[0], cell[1], 0));
                points.GetArrayElementAtIndex(index).objectReferenceValue = point.transform;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Builds one static composite collision surface for the starter region.</summary>
        private static void BuildColliders(Tilemap solids)
        {
            Rigidbody2D body = solids.gameObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            TilemapCollider2D collider = solids.gameObject.AddComponent<TilemapCollider2D>();
            CompositeCollider2D composite = solids.gameObject.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            collider.compositeOperation = Collider2D.CompositeOperation.Merge;
            collider.ProcessTilemapChanges();
            composite.GenerateGeometry();
            Physics2D.SyncTransforms();
        }

        /// <summary>Adds the new auto-phased terrain and village props to the existing palette.</summary>
        private static void ExtendPalette(Dictionary<string, ContinuousTerrainTile> terrain, Dictionary<string, Tile> tiles)
        {
            string path = IsometricTileImporter.Folder + "/Riftstorm Isometric.prefab";
            GameObject palette = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Tilemap map = palette.GetComponentInChildren<Tilemap>();
                int index = 0;
                foreach (ContinuousTerrainTile tile in terrain.Values) { map.SetTile(new Vector3Int(index++ * 3, 3, 0), tile); }
                index = 0;
                foreach (Tile tile in tiles.Values)
                {
                    map.SetTile(new Vector3Int(index % 6 * 3, 6 + index / 6 * 3, 0), tile);
                    index++;
                }
                PrefabUtility.SaveAsPrefabAsset(palette, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(palette); }
        }

        /// <summary>Checks actual solid geometry, all spawn circles and connections to the region's four routes.</summary>
        private static void Validate(Tilemap world, Tilemap solids, Definition definition)
        {
            IsometricMapSpawn map = world.transform.parent.GetComponentInChildren<IsometricMapSpawn>();
            if (solids.GetComponent<CompositeCollider2D>().pathCount == 0)
            {
                throw new InvalidOperationException("Starter world has no generated collision geometry.");
            }
            BuildingDefinition building = definition.Buildings[0];
            Vector3 approach = world.GetCellCenterWorld(new Vector3Int(building.Cell[0] + 2, building.Cell[1] - 3, 0));
            Vector3 inside = world.GetCellCenterWorld(new Vector3Int(building.Cell[0] + 2, building.Cell[1] + 1, 0));
            if ((WorldCollision2D.Move(approach, inside - approach, WorldCollision2D.DefaultFootRadius) - inside).sqrMagnitude < 0.01f)
            {
                throw new InvalidOperationException("A building footprint did not stop the foot-circle sweep.");
            }
            Vector3 free = map.GetPosition(0);
            Vector3 expected = free + Vector3.right * 0.25f;
            if ((WorldCollision2D.Move(free, expected - free, WorldCollision2D.DefaultFootRadius) - expected).sqrMagnitude > 0.0001f)
            {
                throw new InvalidOperationException("Plaza movement is unexpectedly blocked.");
            }
            for (ulong client = 0; client < 15; client++)
            {
                if (Physics2D.OverlapCircle(map.GetPosition(client), WorldCollision2D.DefaultFootRadius, 1 << WorldCollision2D.ObstacleLayer) != null)
                {
                    throw new InvalidOperationException("Starter world spawn intersects an obstacle.");
                }
            }
            HashSet<Vector3Int> visited = new();
            Queue<Vector3Int> pending = new();
            pending.Enqueue(new Vector3Int(0, -3, 0));
            Vector3Int[] neighbours = { Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down };
            while (pending.Count > 0)
            {
                Vector3Int cell = pending.Dequeue();
                if (!world.HasTile(cell) || solids.HasTile(cell) || !visited.Add(cell)) { continue; }
                foreach (Vector3Int neighbour in neighbours) { pending.Enqueue(cell + neighbour); }
            }
            foreach (Vector3Int destination in new[] { new Vector3Int(-70, 0), new Vector3Int(70, 0), new Vector3Int(0, 70), new Vector3Int(0, -70), new Vector3Int(48, -38) })
            {
                if (!visited.Contains(destination)) { throw new InvalidOperationException("A main starter-world route is disconnected: " + destination); }
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/starter-world-validation.txt", "PASS: " + definition.Width * definition.Height + " ground cells, 15 clear spawn circles, " + visited.Count + " connected walkable cells and both river routes.\n");
        }

        /// <summary>JSON authoring definition for the finite starter region.</summary>
        internal sealed class Definition
        {
            /// <summary>Width in isometric cells.</summary>
            public int Width { get; set; }
            /// <summary>Height in isometric cells.</summary>
            public int Height { get; set; }
            /// <summary>Deterministic environmental variation seed.</summary>
            public int Seed { get; set; }
            /// <summary>Main river cell coordinate.</summary>
            public int RiverX { get; set; }
            /// <summary>Directional detailed environment families.</summary>
            public Dictionary<string, IsometricEnvironmentArt.Family> AssetFamilies { get; set; }
            /// <summary>Walkable player spawn cells.</summary>
            public int[][] SpawnCells { get; set; }
            /// <summary>Continuous terrain source images.</summary>
            public Dictionary<string, string> Terrain { get; set; }
            /// <summary>Existing environment artwork paths.</summary>
            public Dictionary<string, string> Tiles { get; set; }
            /// <summary>Starter settlement and ruined outpost plans.</summary>
            public BuildingDefinition[] Buildings { get; set; }
            /// <summary>Hand-placed village props.</summary>
            public PropDefinition[] Props { get; set; }
        }

        /// <summary>Tile footprint and roof plan for one building.</summary>
        internal sealed class BuildingDefinition
        {
            /// <summary>Scene marker name.</summary>
            public string Name { get; set; }
            /// <summary>Lower grid corner.</summary>
            public int[] Cell { get; set; }
            /// <summary>Width and height in tiles.</summary>
            public int[] Size { get; set; }
            /// <summary>Occupied buildings have roofs; ruins remain open.</summary>
            public bool Roof { get; set; }
            /// <summary>Detailed building family, or absent for tile-based ruins.</summary>
            public string Art { get; set; }
            /// <summary>Baked view index; no rotation is applied to the sprite.</summary>
            public int View { get; set; }
        }

        /// <summary>A configured village prop and its collision intent.</summary>
        internal sealed class PropDefinition
        {
            /// <summary>Artwork key from the tile dictionary.</summary>
            public string Tile { get; set; }
            /// <summary>World grid cell.</summary>
            public int[] Cell { get; set; }
            /// <summary>Whether the prop blocks foot movement.</summary>
            public bool Solid { get; set; }
        }
    }
}