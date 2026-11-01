using System;
using System.IO;
using Newtonsoft.Json;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Movement;
using Riftstorm.Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Tilemaps;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Riftstorm.EditorTools
{
    /// <summary>Builds a small playable map on the existing Game/World tilemap.</summary>
    public static class IsometricMapSetup
    {
        private const string ScenePath = "Assets/Scenes/Game.unity";
        private const string PalettePath = IsometricTileImporter.Folder + "/Riftstorm Isometric.prefab";

        /// <summary>Creates the demo and palette while preserving existing scene objects and painted tiles.</summary>
        [MenuItem("Riftstorm/2D/Build Isometric Map And Palette")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Stop Play Mode before building the map.");
            }
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); }
            if (scene.isDirty)
            {
                throw new InvalidOperationException("Game has unsaved edits. Save it, then use Riftstorm/2D/Build Isometric Map And Palette.");
            }
            Scene previous = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);
            try
            {
                MapDefinition definition = JsonConvert.DeserializeObject<MapDefinition>(
                    File.ReadAllText(Application.streamingAssetsPath + "/maps/isometric_demo.json"));
                ValidateDefinition(definition);
                ConfigurePhysics();
                Tile grass = IsometricTileImporter.Create("Grass", "Assets/Art/tiles/ground_grassland_01.png", true, false);
                Tile grassOther = IsometricTileImporter.Create("Grass Variation", "Assets/Art/tiles/ground_grassland_02.png", true, false);
                Tile dirt = IsometricTileImporter.Create("Path", "Assets/Art/tiles/dirt_cell_tile.png", true, false);
                Tile sand = IsometricTileImporter.Create("Sand", "Assets/Art/tiles/sand_cell_tile.png", true, false);
                Tile water = IsometricTileImporter.Create("Water Boundary", "Assets/Art/tiles/water_cell_tile.png", true, true);
                Tile wall = IsometricTileImporter.Create("Ruin Wall", "Assets/Art/tiles/ruin/RuinTile_1.png", false, true);
                Tile[] tiles = { grass, grassOther, dirt, sand, water, wall };
                BuildPalette(tiles);
                Tilemap world = FindWorld(scene);
                Grid grid = world.GetComponentInParent<Grid>();
                grid.cellLayout = GridLayout.CellLayout.IsometricZAsY;
                grid.cellSize = new Vector3(1f, 0.5f, 1f);
                grid.cellSwizzle = GridLayout.CellSwizzle.XYZ;
                if (world.GetUsedTilesCount() == 0)
                {
                    PaintMap(world, definition, tiles);
                    BuildSpawns(world, definition);
                }
                else if (Object.FindFirstObjectByType<IsometricMapSpawn>() == null)
                {
                    throw new InvalidOperationException("World already has painted tiles. They were preserved; add safe IsometricMapSpawn points manually.");
                }
                ConfigureCamera(scene);
                ConvertUnitPrefabs();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                ValidateWorld(world);
                Debug.Log("[IsometricMapSetup] Map, palette, player Physics2D and spawn points ready. Start via Boot as before.");
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                if (opened) { EditorSceneManager.CloseScene(scene, true); }
            }
        }

        /// <summary>Checks rectangular layout and walkable spawn cells before any assets are changed.</summary>
        private static void ValidateDefinition(MapDefinition definition)
        {
            if (definition?.Rows == null || definition.Rows.Length == 0 || definition.SpawnCells == null)
            {
                throw new InvalidDataException("isometric_demo.json needs rows and spawnCells.");
            }
            int width = definition.Rows[0].Length;
            foreach (string row in definition.Rows)
            {
                if (row.Length != width) { throw new InvalidDataException("All map rows must have equal length."); }
            }
            foreach (int[] cell in definition.SpawnCells)
            {
                if (cell.Length != 2 || cell[0] < 0 || cell[0] >= width || cell[1] < 0 || cell[1] >= definition.Rows.Length
                    || definition.Rows[cell[1]][cell[0]] == '~' || definition.Rows[cell[1]][cell[0]] == 'R')
                {
                    throw new InvalidDataException("Each spawn must be inside a walkable cell.");
                }
            }
        }

        /// <summary>Configures a dedicated wall layer and zero-gravity manual 2D movement.</summary>
        private static void ConfigurePhysics()
        {
            SerializedObject tags = new(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layer = tags.FindProperty("layers").GetArrayElementAtIndex(WorldCollision2D.ObstacleLayer);
            if (!string.IsNullOrEmpty(layer.stringValue) && layer.stringValue != "WorldObstacles")
            {
                throw new InvalidOperationException("Layer 8 is already used. Choose a free obstacle layer before setup.");
            }
            layer.stringValue = "WorldObstacles";
            tags.ApplyModifiedPropertiesWithoutUndo();
            Physics2D.gravity = Vector2.zero;
            Physics2D.queriesHitTriggers = true;
            GraphicsSettings.transparencySortMode = TransparencySortMode.CustomAxis;
            GraphicsSettings.transparencySortAxis = new Vector3(0f, 1f, -0.26f);
            EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;
        }

        /// <summary>Finds the user's World rather than replacing their Grid.</summary>
        private static Tilemap FindWorld(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Tilemap tilemap in root.GetComponentsInChildren<Tilemap>(true))
                {
                    if (tilemap.name == "World" && tilemap.GetComponentInParent<Grid>() != null) { return tilemap; }
                }
            }
            throw new InvalidOperationException("Game needs a Tilemap named World under an isometric Grid.");
        }

        /// <summary>Paints the JSON layout into the existing floor and a solid obstacle tilemap.</summary>
        private static void PaintMap(Tilemap world, MapDefinition definition, Tile[] tiles)
        {
            TilemapRenderer floorRenderer = world.GetComponent<TilemapRenderer>();
            floorRenderer.sortingOrder = -1000;
            floorRenderer.mode = TilemapRenderer.Mode.Chunk;
            Material material = new(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            string materialPath = IsometricTileImporter.Folder + "/Tile Unlit.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (existing == null) { AssetDatabase.CreateAsset(material, materialPath); }
            else { Object.DestroyImmediate(material); material = existing; }
            floorRenderer.sharedMaterial = material;
            GameObject obstacles = new("Obstacles", typeof(Tilemap), typeof(TilemapRenderer));
            obstacles.transform.SetParent(world.transform.parent, false);
            obstacles.layer = WorldCollision2D.ObstacleLayer;
            Tilemap solid = obstacles.GetComponent<Tilemap>();
            solid.tileAnchor = world.tileAnchor;
            TilemapRenderer obstacleRenderer = obstacles.GetComponent<TilemapRenderer>();
            obstacleRenderer.mode = TilemapRenderer.Mode.Individual;
            obstacleRenderer.sortOrder = TilemapRenderer.SortOrder.TopRight;
            obstacleRenderer.sharedMaterial = material;
            for (int row = 0; row < definition.Rows.Length; row++)
            {
                for (int column = 0; column < definition.Rows[row].Length; column++)
                {
                    Vector3Int cell = new(column - 10, row - 10, 0);
                    char symbol = definition.Rows[row][column];
                    Tile floor = symbol == ',' ? tiles[2] : symbol == 'S' ? tiles[3] : tiles[(column + row * 3) % 2];
                    world.SetTile(cell, floor);
                    if (symbol == '~' || symbol == 'R') { solid.SetTile(cell, symbol == '~' ? tiles[4] : tiles[5]); }
                }
            }
            Rigidbody2D body = obstacles.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            TilemapCollider2D collider = obstacles.AddComponent<TilemapCollider2D>();
            CompositeCollider2D composite = obstacles.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            collider.compositeOperation = Collider2D.CompositeOperation.Merge;
            collider.ProcessTilemapChanges();
            composite.GenerateGeometry();
            Physics2D.SyncTransforms();
        }

        /// <summary>Creates serialized walkable spawn anchors on the actual tile centres.</summary>
        private static void BuildSpawns(Tilemap world, MapDefinition definition)
        {
            GameObject root = new("Player Spawns");
            root.transform.SetParent(world.transform.parent, false);
            IsometricMapSpawn map = root.AddComponent<IsometricMapSpawn>();
            SerializedObject serialized = new(map);
            SerializedProperty points = serialized.FindProperty("m_SpawnPoints");
            points.arraySize = definition.SpawnCells.Length;
            for (int index = 0; index < definition.SpawnCells.Length; index++)
            {
                int[] cell = definition.SpawnCells[index];
                GameObject point = new("Spawn " + (index + 1));
                point.transform.SetParent(root.transform, false);
                point.transform.position = world.GetCellCenterWorld(new Vector3Int(cell[0] - 10, cell[1] - 10, 0));
                points.GetArrayElementAtIndex(index).objectReferenceValue = point.transform;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Creates a genuine Unity Tile Palette prefab with grid sizing metadata.</summary>
        private static void BuildPalette(Tile[] tiles)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PalettePath) != null) { return; }
            GridPaletteUtility.CreateNewPalette(IsometricTileImporter.Folder, "Riftstorm Isometric",
                GridLayout.CellLayout.IsometricZAsY, GridPalette.CellSizing.Manual, new Vector3(1f, 0.5f, 1f),
                GridLayout.CellSwizzle.XYZ, TransparencySortMode.CustomAxis, new Vector3(0f, 1f, -0.26f));
            GameObject palette = PrefabUtility.LoadPrefabContents(PalettePath);
            try
            {
                Tilemap tilemap = palette.GetComponentInChildren<Tilemap>();
                for (int index = 0; index < tiles.Length; index++)
                {
                    tilemap.SetTile(new Vector3Int(index * 3, 0, 0), tiles[index]);
                }
                PrefabUtility.SaveAsPrefabAsset(palette, PalettePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(palette); }
        }

        /// <summary>Uses a straight orthographic view because the tiles already contain the isometric projection.</summary>
        private static void ConfigureCamera(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                {
                    camera.orthographic = true;
                    camera.orthographicSize = 4.5f;
                    camera.transform.SetPositionAndRotation(new Vector3(0f, 0f, -12f), Quaternion.identity);
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(0.08f, 0.12f, 0.12f);
                    camera.transparencySortMode = TransparencySortMode.CustomAxis;
                    camera.transparencySortAxis = new Vector3(0f, 1f, -0.26f);
                }
            }
        }

        /// <summary>Replaces obsolete 3D unit colliders with trigger-based 2D foot and selection shapes.</summary>
        private static void ConvertUnitPrefabs()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset.GetComponentInChildren<UnitStats>(true) == null) { continue; }
                GameObject prefab = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (Rigidbody body in prefab.GetComponentsInChildren<Rigidbody>(true)) { Object.DestroyImmediate(body); }
                    foreach (Collider collider in prefab.GetComponentsInChildren<Collider>(true))
                    {
                        GameObject owner = collider.gameObject;
                        float radius = collider is SphereCollider sphere ? sphere.radius : 0.18f;
                        Object.DestroyImmediate(collider);
                        if (owner.GetComponent<Collider2D>() == null)
                        {
                            CircleCollider2D circle = owner.AddComponent<CircleCollider2D>();
                            circle.radius = radius;
                            circle.isTrigger = true;
                        }
                    }
                    if (!prefab.TryGetComponent<Rigidbody2D>(out Rigidbody2D body2D)) { body2D = prefab.AddComponent<Rigidbody2D>(); }
                    body2D.bodyType = RigidbodyType2D.Kinematic;
                    body2D.gravityScale = 0f;
                    body2D.constraints = RigidbodyConstraints2D.FreezeRotation;
                    foreach (MonoBehaviour component in prefab.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (component == null) { continue; }
                        SerializedObject serialized = new(component);
                        SerializedProperty angles = serialized.FindProperty("m_VisualEulerAngles");
                        if (angles != null) { angles.vector3Value = Vector3.zero; serialized.ApplyModifiedPropertiesWithoutUndo(); }
                    }
                    PrefabUtility.SaveAsPrefabAsset(prefab, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
            }
        }

        /// <summary>Checks real Unity collider generation and a wall sweep, writing a local verification report.</summary>
        private static void ValidateWorld(Tilemap world)
        {
            if (world.cellBounds.size.x > 40)
            {
                IsometricOpenWorldBuilder.ValidateCurrentWorld();
                return;
            }
            Tilemap obstacles = world.transform.parent.Find("Obstacles").GetComponent<Tilemap>();
            TilemapCollider2D collider = obstacles.GetComponent<TilemapCollider2D>();
            collider.ProcessTilemapChanges();
            Physics2D.SyncTransforms();
            Vector3 start = world.GetCellCenterWorld(new Vector3Int(-8, -8, 0));
            Vector3 goal = world.GetCellCenterWorld(new Vector3Int(-12, -8, 0));
            Vector3 result = WorldCollision2D.Move(start, goal - start, 0.18f);
            if ((result - goal).sqrMagnitude < 0.01f || world.GetUsedTilesCount() == 0
                || obstacles.GetComponent<CompositeCollider2D>().pathCount == 0)
            {
                throw new InvalidOperationException("Tilemap verification failed: floor or solid boundary missing.");
            }
            IsometricMapSpawn map = world.transform.parent.GetComponentInChildren<IsometricMapSpawn>();
            for (ulong clientId = 0; clientId < 15; clientId++)
            {
                if (Physics2D.OverlapCircle(map.GetPosition(clientId), 0.18f, 1 << WorldCollision2D.ObstacleLayer) != null)
                {
                    throw new InvalidOperationException("A player spawn overlaps a map obstacle.");
                }
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/isometric-map-validation.txt", "PASS: painted World, composite wall sweep, 15 clear player spawns, palette and 2D unit prefabs.\n");
        }

        /// <summary>Editor-only JSON definition; the saved tilemap is the runtime map.</summary>
        private sealed class MapDefinition
        {
            /// <summary>Rows of floor and obstacle symbols.</summary>
            public string[] Rows { get; set; }
            /// <summary>Walkable cell coordinates for up to fifteen players.</summary>
            public int[][] SpawnCells { get; set; }
        }
    }
}