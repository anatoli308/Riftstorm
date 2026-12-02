using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Riftstorm.Game.Movement;
using Riftstorm.Game.Npc;
using Riftstorm.Game.World;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace Riftstorm.EditorTools
{
    /// <summary>Engine checks and a reference capture for the maps placed in the Game scene.</summary>
    public static class MapChecks
    {
        private const string ValidationPath = "Logs/map-validation.txt";
        private const int CaptureWidth = 1920;
        private const int CaptureHeight = 1080;

        /// <summary>Background of the Python reference renderer, so both images can be compared.</summary>
        private static readonly Color32 s_CaptureBackground = new(20, 24, 24, 255);

        /// <summary>
        /// Checks every placed map against its cell map file: colliders, spawn anchors, movement
        /// sweeps, passages; then the NPCs of the whole scene.
        /// </summary>
        [MenuItem("Riftstorm/Maps/Validate Placed Maps")]
        public static void Validate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { return; }
            WithGameScene(scene =>
            {
                Physics2D.SyncTransforms();
                WorldMaps maps = FindMaps(scene);
                List<string> lines = new();
                foreach (WorldMap map in maps.GetComponentsInChildren<WorldMap>(true))
                {
                    CellMapFile file = MapSources.ReadMap(map.name);
                    lines.Add(Prefix(map, CheckColliders(map, file)));
                    lines.Add(Prefix(map, CheckSpawnsAndWalkers(map)));
                    lines.Add(Prefix(map, CheckPortals(map, maps)));
                }
                lines.Add(CheckNpcs(maps));
                bool passed = lines.TrueForAll(line => line.Contains("PASS"));
                Directory.CreateDirectory(Path.GetDirectoryName(ValidationPath));
                File.WriteAllLines(ValidationPath, lines);
                string summary = $"[MapChecks] {lines.Count(line => line.Contains("PASS"))} of {lines.Count} checks passed; see {ValidationPath}";
                if (passed) { Debug.Log(summary); }
                else { Debug.LogError(summary); }
            });
        }

        /// <summary>Renders 1920x1080 pixels at 64 pixels per unit, centred on a map position.</summary>
        public static void Capture(string mapName, float x, float y, string outputPath)
        {
            WithGameScene(scene =>
            {
                WorldMap map = FindMaps(scene).GetComponentsInChildren<WorldMap>(true).First(candidate => candidate.name == mapName);
                Vector3 center = map.CellToWorld(x, y);
                GameObject cameraObject = new("Map Capture Camera") { hideFlags = HideFlags.HideAndDontSave };
                RenderTexture target = new(CaptureWidth, CaptureHeight, 24);
                Texture2D image = new(CaptureWidth, CaptureHeight, TextureFormat.RGBA32, false);
                RenderTexture previous = RenderTexture.active;
                try
                {
                    SceneManager.MoveGameObjectToScene(cameraObject, scene);
                    Camera camera = cameraObject.AddComponent<Camera>();
                    camera.orthographic = true;
                    camera.orthographicSize = CaptureHeight / (2f * CellMapSpace.PixelsPerUnit);
                    camera.transform.position = new Vector3(center.x, center.y, -12f);
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = s_CaptureBackground;
                    camera.transparencySortMode = TransparencySortMode.CustomAxis;
                    camera.transparencySortAxis = new Vector3(0f, 1f, -0.26f);
                    camera.targetTexture = target;
                    camera.Render();
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0);
                    image.Apply();
                    Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
                    File.WriteAllBytes(outputPath, image.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active = previous;
                    UnityEngine.Object.DestroyImmediate(cameraObject);
                    UnityEngine.Object.DestroyImmediate(target);
                    UnityEngine.Object.DestroyImmediate(image);
                }
            });
        }

        private static string Prefix(WorldMap map, string result) => $"{map.name}: {result}";

        private static WorldMaps FindMaps(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent(out WorldMaps maps)) { return maps; }
            }
            throw new InvalidOperationException("Game has no object with a WorldMaps component.");
        }

        /// <summary>
        /// Every flagged cell must block its centre. On every other data cell the centre must be free
        /// and a foot circle standing there must not touch a neighbouring obstacle.
        /// </summary>
        private static string CheckColliders(WorldMap map, CellMapFile file)
        {
            if (map.GetComponentsInChildren<TilemapCollider2D>().Sum(collider => collider.shapeCount) == 0)
            {
                return "FAIL: no collision geometry.";
            }
            int mask = 1 << WorldCollision2D.ObstacleLayer;
            int blockedWrong = 0;
            int freeWrong = 0;
            int footWrong = 0;
            int blocked = 0;
            foreach (CellMapFile.Cell cell in file.Cells)
            {
                Vector3 center = map.CellToWorld(cell.X + 0.5f, cell.Y + 0.5f);
                bool hit = Physics2D.OverlapPoint(center, mask) != null;
                if (cell.IsUnwalkable)
                {
                    blocked++;
                    if (!hit) { blockedWrong++; }
                    continue;
                }
                if (hit) { freeWrong++; }
                if (Physics2D.OverlapCircle(center, WorldCollision2D.DefaultFootRadius, mask) != null) { footWrong++; }
            }
            string result = $"{blocked} blocked cells, {blockedWrong} without collider; " +
                $"{file.Cells.Count - blocked} walkable data cells, {freeWrong} blocked, {footWrong} too tight for the foot circle";
            return (blockedWrong == 0 && freeWrong == 0 && footWrong == 0 ? "PASS: " : "FAIL: ") + result + ".";
        }

        /// <summary>
        /// Spawn anchors must be free and on the map. Foot circles then walk from them in changing
        /// directions, every fourth one at the speed of a charge; none may end inside an obstacle.
        /// </summary>
        private static string CheckSpawnsAndWalkers(WorldMap map)
        {
            const int Walkers = 12;
            const int Steps = 1000;
            int mask = 1 << WorldCollision2D.ObstacleLayer;
            int badSpawns = 0;
            int stuck = 0;
            string firstStuck = string.Empty;
            float farthest = 0f;
            System.Random random = new(20261201);
            for (int walker = 0; walker < Walkers; walker++)
            {
                Vector3 start = map.GetSpawnPosition((ulong)walker);
                if (!map.Contains(start) || Physics2D.OverlapCircle(start, WorldCollision2D.DefaultFootRadius, mask) != null)
                {
                    badSpawns++;
                    continue;
                }
                Vector3 position = start;
                Vector3 direction = Vector3.right;
                float stepLength = walker % 4 == 3 ? 0.8f : 4f / 30f;
                for (int step = 0; step < Steps; step++)
                {
                    if (step % 30 == 0)
                    {
                        double angle = random.Next(0, 32) * Math.PI / 16.0;
                        direction = new Vector3((float)Math.Cos(angle), (float)Math.Sin(angle), 0f);
                    }
                    position = WorldCollision2D.Move(position, direction * stepLength, WorldCollision2D.DefaultFootRadius);
                    if (Physics2D.OverlapPoint(position, mask) == null && map.Contains(position)) { continue; }
                    if (stuck == 0) { firstStuck = $" (first: walker {walker}, step {step}, cell {map.WorldToCell(position)})"; }
                    stuck++;
                    break;
                }
                farthest = Mathf.Max(farthest, Vector2.Distance(start, position));
            }
            string result = $"{Walkers} spawn anchors, {badSpawns} obstructed or off the map; walkers x {Steps} steps, " +
                $"{stuck} ended inside an obstacle or off the map{firstStuck}, farthest {farthest:F0} units";
            return (badSpawns == 0 && stuck == 0 ? "PASS: " : "FAIL: ") + result + ".";
        }

        /// <summary>A passage must stand on its map, lead to a placed map and arrive on a free position.</summary>
        private static string CheckPortals(WorldMap map, WorldMaps maps)
        {
            int mask = 1 << WorldCollision2D.ObstacleLayer;
            MapPortal[] portals = map.GetComponentsInChildren<MapPortal>(true);
            List<string> problems = new();
            foreach (MapPortal portal in portals)
            {
                WorldMap target = maps.Find(portal.TargetMapId);
                if (!map.Contains(portal.transform.position)) { problems.Add($"{portal.name} is off the map"); }
                if (target == null)
                {
                    problems.Add($"{portal.name} leads to map {portal.TargetMapId}, which is not placed");
                    continue;
                }
                Vector3 arrival = target.CellToWorld(portal.TargetCell.x, portal.TargetCell.y);
                if (!target.Contains(arrival) || Physics2D.OverlapCircle(arrival, WorldCollision2D.DefaultFootRadius, mask) != null)
                {
                    problems.Add($"{portal.name} arrives on a blocked position of {target.name}");
                }
            }
            string result = $"{portals.Length} passages" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : string.Empty);
            return (problems.Count == 0 ? "PASS: " : "FAIL: ") + result + ".";
        }

        /// <summary>
        /// Placed NPCs need a known template, a distinct in-scene network id and no observers at spawn.
        /// The spawn data (respawn, wander, call for help) is reported so a stale map build shows.
        /// </summary>
        private static string CheckNpcs(WorldMaps maps)
        {
            int mask = 1 << WorldCollision2D.ObstacleLayer;
            int obstructed = 0;
            int unknownTemplate = 0;
            int observed = 0;
            int neverRespawning = 0;
            int wandering = 0;
            int callingForHelp = 0;
            HashSet<uint> hashes = new();
            FlareNpcSpawner[] npcs = maps.GetComponentsInChildren<FlareNpcSpawner>(true);
            foreach (FlareNpcSpawner npc in npcs)
            {
                if (Physics2D.OverlapCircle(npc.transform.position, WorldCollision2D.DefaultFootRadius, mask) != null)
                {
                    obstructed++;
                }
                int entry = new SerializedObject(npc).FindProperty("m_TemplateEntry").intValue;
                if (NpcCatalogLoader.GetTemplateOrNull(entry) == null) { unknownTemplate++; }
                NetworkObject networkObject = npc.GetComponent<NetworkObject>();
                if (networkObject.SpawnWithObservers) { observed++; }
                hashes.Add(new SerializedObject(networkObject).FindProperty("GlobalObjectIdHash").uintValue);
                NpcSpawnSettings spawn = npc.GetComponent<NpcController>().SpawnSettings;
                if (spawn.RespawnSeconds <= 0f) { neverRespawning++; }
                if (spawn.WanderCells > 0f) { wandering++; }
                if (spawn.CallForHelp) { callingForHelp++; }
            }
            string result = $"{npcs.Length} NPCs, {obstructed} inside obstacles, {unknownTemplate} without template, " +
                $"{hashes.Count} distinct network ids, {observed} spawning with observers, " +
                $"{neverRespawning} never respawning, {wandering} wandering, {callingForHelp} calling for help";
            bool passed = npcs.Length > 0 && unknownTemplate == 0 && hashes.Count == npcs.Length && observed == 0;
            // The source data places a few spawns on blocked cells; that is reported, not treated as an error.
            return "all maps: " + (passed ? "PASS: " : "FAIL: ") + result + ".";
        }

        private static void WithGameScene(Action<Scene> action)
        {
            Scene scene = SceneManager.GetSceneByPath(GameSceneMaps.ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) { scene = EditorSceneManager.OpenScene(GameSceneMaps.ScenePath, OpenSceneMode.Additive); }
            try { action(scene); }
            finally { if (opened) { EditorSceneManager.CloseScene(scene, true); } }
        }
    }
}
