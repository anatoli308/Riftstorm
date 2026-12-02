using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Riftstorm.Game.Npc;
using Riftstorm.Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Riftstorm.EditorTools
{
    /// <summary>
    /// Builds one prefab per cell map file in <c>Assets/StreamingAssets/maps</c>: artwork layers,
    /// movement blocking, player spawn anchors, NPCs and passages. A build replaces the prefab of
    /// the same name, including edits made to it by hand.
    /// </summary>
    public static class MapPrefabBuilder
    {
        /// <summary>Folder of the map prefabs.</summary>
        internal const string PrefabFolder = "Assets/Prefabs/Maps";

        private const string MaterialPath = MapSpriteLibrary.TilesFolder + "/Tile Unlit.mat";
        private const string ReportPath = "Logs/map-build.txt";
        private const string SpawnRootName = "Player Spawns";
        private const int SpawnCount = 15;

        /// <summary>Builds the prefabs of all maps in the map list.</summary>
        [MenuItem("Riftstorm/Maps/Build All Map Prefabs")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Stop Play Mode before building the maps.");
            }
            List<MapSources.MapEntry> entries = MapSources.LoadMaps();
            List<MapSources.NpcSpawn> npcSpawns = MapSources.LoadNpcSpawns();
            List<MapSources.ObjectSpawn> objectSpawns = MapSources.LoadObjectSpawns();
            Dictionary<int, MapSources.ObjectTemplate> templates = MapSources.LoadObjectTemplates();
            Dictionary<int, MapSources.ObjectModel> models = MapSources.LoadObjectModels();
            HashSet<int> knownMaps = new(entries.Select(entry => entry.Id));
            MapSpriteLibrary library = new();
            Material material = LoadMaterial();
            NpcCatalogLoader.ResetCacheForTesting();
            Directory.CreateDirectory(PrefabFolder);

            List<string> report = new();
            Scene stage = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (MapSources.MapEntry entry in entries)
                {
                    CellMapFile map = MapSources.ReadMap(entry.Name);
                    if (map.Cells.Count == 0)
                    {
                        report.Add($"{entry.Name}: no cells, skipped.");
                        continue;
                    }
                    library.Prepare(CollectTextures(map)
                        .Concat(MapContentPlacer.PortalImages(entry.Id, objectSpawns, templates, models)));

                    GameObject root = new(entry.Name);
                    SceneManager.MoveGameObjectToScene(root, stage);
                    Grid grid = root.AddComponent<Grid>();
                    grid.cellLayout = GridLayout.CellLayout.IsometricZAsY;
                    grid.cellSize = new Vector3(1f, 0.5f, 1f);
                    MapLayerPainter.Build(grid, map, library, material);
                    MapObstacleBuilder.Build(grid, map);
                    int spawnCount = BuildWorldMap(grid, map, entry);
                    (int placed, int skipped) = MapContentPlacer.PlaceNpcs(grid, map, entry.Id, npcSpawns);
                    int portals = MapContentPlacer.PlacePortals(grid, map, entry.Id, objectSpawns, templates, models,
                        knownMaps, library, material);
                    PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{entry.Name}.prefab");
                    UnityEngine.Object.DestroyImmediate(root);

                    report.Add(
                        $"{entry.Name} (id {entry.Id}): {map.Size}x{map.Size} cells, {map.Terrains.Count} ground blocks, " +
                        $"{map.Cells.Count} cells with data, {map.Cells.Count(cell => cell.IsUnwalkable)} blocked, " +
                        $"{spawnCount} player spawns, {placed} NPCs ({skipped} skipped), {portals} passages.");
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(stage);
                EditorUtility.ClearProgressBar();
            }
            AssetDatabase.SaveAssets();
            report.Add($"{library.ReimportedCount} images reimported.");
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllLines(ReportPath, report);
            Debug.Log("[MapPrefabBuilder] " + string.Join(" | ", report));
        }

        private static Material LoadMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) { return material; }
            Directory.CreateDirectory(MapSpriteLibrary.TilesFolder);
            material = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }

        private static IEnumerable<string> CollectTextures(CellMapFile map)
        {
            foreach (string texture in map.Terrains.Values) { yield return texture; }
            foreach (CellMapFile.Cell cell in map.Cells)
            {
                foreach (CellMapFile.Layer layer in cell.Layers)
                {
                    if (layer.Texture != null) { yield return layer.Texture; }
                }
            }
        }

        /// <summary>Adds the map component and spawn anchors on walkable cells next to the map's start.</summary>
        private static int BuildWorldMap(Grid grid, CellMapFile map, MapSources.MapEntry entry)
        {
            List<Vector2Int> cells = FindSpawnCells(map, entry.Start);
            Transform owner = new GameObject(SpawnRootName).transform;
            owner.SetParent(grid.transform, false);
            SerializedObject serialized = new(grid.gameObject.AddComponent<WorldMap>());
            serialized.FindProperty("m_MapId").intValue = entry.Id;
            serialized.FindProperty("m_Size").intValue = map.Size;
            SerializedProperty points = serialized.FindProperty("m_SpawnPoints");
            points.arraySize = cells.Count;
            for (int index = 0; index < cells.Count; index++)
            {
                Transform point = new GameObject("Spawn " + (index + 1)).transform;
                point.SetParent(owner, false);
                point.position = grid.transform.TransformPoint(CellMapSpace.CellCentreLocal(map.Size, cells[index].x, cells[index].y));
                points.GetArrayElementAtIndex(index).objectReferenceValue = point;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return cells.Count;
        }

        /// <summary>
        /// Walkable cells nearest the start, without the start cell itself, which usually holds an
        /// object. A missing start means the map centre; a blocked start the nearest walkable cell.
        /// </summary>
        private static List<Vector2Int> FindSpawnCells(CellMapFile map, float[] start)
        {
            HashSet<Vector2Int> blocked = new();
            foreach (CellMapFile.Cell cell in map.Cells)
            {
                if (cell.IsUnwalkable) { blocked.Add(new Vector2Int(cell.X, cell.Y)); }
            }
            Vector2Int origin = start != null
                ? new Vector2Int(Mathf.FloorToInt(start[0]), Mathf.FloorToInt(start[1]))
                : new Vector2Int(map.Size / 2, map.Size / 2);
            origin = Flood(origin, map.Size, _ => true, cell => !blocked.Contains(cell), 1).First();
            return Flood(origin, map.Size, cell => !blocked.Contains(cell), cell => cell != origin, SpawnCount);
        }

        /// <summary>Breadth-first search from a cell through passable cells, collecting accepted ones.</summary>
        private static List<Vector2Int> Flood(Vector2Int origin, int size, Predicate<Vector2Int> passable,
            Predicate<Vector2Int> accepted, int count)
        {
            origin.Clamp(Vector2Int.zero, new Vector2Int(size - 1, size - 1));
            List<Vector2Int> found = new();
            HashSet<Vector2Int> visited = new() { origin };
            Queue<Vector2Int> pending = new();
            pending.Enqueue(origin);
            Vector2Int[] steps = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            while (pending.Count > 0 && found.Count < count)
            {
                Vector2Int cell = pending.Dequeue();
                if (accepted(cell)) { found.Add(cell); }
                foreach (Vector2Int step in steps)
                {
                    Vector2Int next = cell + step;
                    if (next.x < 0 || next.y < 0 || next.x >= size || next.y >= size) { continue; }
                    if (!passable(next) || !visited.Add(next)) { continue; }
                    pending.Enqueue(next);
                }
            }
            if (found.Count == 0) { throw new InvalidDataException("The map has no walkable cell for a player spawn."); }
            return found;
        }
    }
}
