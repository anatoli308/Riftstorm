using System.Collections.Generic;
using System.IO;
using System.Linq;
using Riftstorm.Game.Npc;
using Riftstorm.Game.Sprites;
using Riftstorm.Game.World;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace Riftstorm.EditorTools
{
    /// <summary>
    /// Places the NPC spawns and the passages of a map as children of its grid. Each NPC is an
    /// instance of the NPC prefab that reads stats, spells and model from its <c>npc_template</c>
    /// entry at runtime.
    /// </summary>
    internal static class MapContentPlacer
    {
        /// <summary>Parent object of the placed NPCs.</summary>
        internal const string NpcRootName = "NPCs";

        /// <summary>Parent object of the passages to other maps.</summary>
        internal const string PortalRootName = "Portals";

        private const string NpcPrefabPath = "Assets/Prefabs/Flare_NPC.prefab";

        /// <summary>World object flag: drawn on the floor below units instead of sorted against them.</summary>
        private const int RenderOnFloorFlag = 4;
        private const int FloorOrder = -700;

        /// <summary>Creates one NPC prefab instance per spawn of the map; returns placed and skipped counts.</summary>
        internal static (int Placed, int Skipped) PlaceNpcs(Grid grid, CellMapFile map, int mapId, List<MapSources.NpcSpawn> spawns)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NpcPrefabPath);
            if (prefab == null || prefab.GetComponent<FlareNpcSpawner>() == null)
            {
                throw new FileNotFoundException("NPC prefab with a FlareNpcSpawner is missing: " + NpcPrefabPath);
            }
            Transform root = null;
            int placed = 0;
            int skipped = 0;
            foreach (MapSources.NpcSpawn spawn in spawns)
            {
                if (spawn.Map != mapId) { continue; }
                NpcTemplate template = NpcCatalogLoader.GetTemplateOrNull(spawn.Entry);
                if (template == null)
                {
                    Debug.LogWarning($"[MapContentPlacer] NPC spawn {spawn.Guid} uses unknown npc_template {spawn.Entry}.");
                    skipped++;
                    continue;
                }
                root ??= CreateRoot(grid, NpcRootName);
                PlaceNpc(prefab, root, grid, map.Size, spawn, template);
                placed++;
            }
            return (placed, skipped);
        }

        private static void PlaceNpc(GameObject prefab, Transform parent, Grid grid, int mapSize, MapSources.NpcSpawn spawn,
            NpcTemplate template)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = $"{template.Name} {spawn.Guid}";
            instance.transform.position = grid.transform.TransformPoint(CellMapSpace.ToGridLocal(mapSize, spawn.X, spawn.Y));
            // The prefab's tuning rings are a per-NPC debugging aid; hundreds of them cover the map.
            if (instance.TryGetComponent(out NpcDebugVisualizer debugRings))
            {
                debugRings.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(debugRings);
            }
            // NpcVisibility shows each NPC only to nearby players.
            NetworkObject networkObject = instance.GetComponent<NetworkObject>();
            networkObject.SpawnWithObservers = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(networkObject);

            SerializedObject spawner = new(instance.GetComponent<FlareNpcSpawner>());
            spawner.FindProperty("m_TemplateEntry").intValue = spawn.Entry;
            if (spawn.Orientation.HasValue)
            {
                int direction = FlareDirection.FromVector(CellMapSpace.ToGridDirection(spawn.Orientation.Value));
                spawner.FindProperty("m_InitialFlareDirection").intValue = direction;
            }
            spawner.ApplyModifiedPropertiesWithoutUndo();
            WriteSpawnSettings(instance.GetComponent<NpcController>(), spawn);
        }

        /// <summary>Writes respawn time, wander distance and call for help of the spawn row onto the placed NPC.</summary>
        private static void WriteSpawnSettings(NpcController controller, MapSources.NpcSpawn spawn)
        {
            SerializedObject serialized = new(controller);
            SerializedProperty settings = serialized.FindProperty("m_Spawn");
            bool wanders = spawn.MovementType == (int)NpcDefaultMovement.Random;
            settings.FindPropertyRelative("m_RespawnSeconds").floatValue = spawn.RespawnTime;
            settings.FindPropertyRelative("m_WanderCells").floatValue = wanders ? Mathf.Max(0f, spawn.WanderDistance) : 0f;
            settings.FindPropertyRelative("m_CallForHelp").boolValue = spawn.CallForHelp != 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Map images of the passages on a map, so their sprites can be prepared first.</summary>
        internal static IEnumerable<string> PortalImages(int mapId, List<MapSources.ObjectSpawn> spawns,
            Dictionary<int, MapSources.ObjectTemplate> templates, Dictionary<int, MapSources.ObjectModel> models)
        {
            foreach (MapSources.ObjectSpawn spawn in spawns)
            {
                if (spawn.Map == mapId && templates.TryGetValue(spawn.Entry, out MapSources.ObjectTemplate template)
                    && template.Type == MapSources.MapChangerType
                    && models.TryGetValue(template.Model, out MapSources.ObjectModel model) && !string.IsNullOrEmpty(model.Image))
                {
                    yield return model.Image;
                }
            }
        }

        /// <summary>
        /// Creates one passage per map changer object of the map and returns their count. Objects
        /// that lead to a map outside <paramref name="knownMaps"/> are left out.
        /// </summary>
        internal static int PlacePortals(Grid grid, CellMapFile map, int mapId, List<MapSources.ObjectSpawn> spawns,
            Dictionary<int, MapSources.ObjectTemplate> templates, Dictionary<int, MapSources.ObjectModel> models,
            HashSet<int> knownMaps, MapSpriteLibrary library, Material material)
        {
            HashSet<Vector2Int> blocked = new();
            foreach (CellMapFile.Cell cell in map.Cells)
            {
                if (cell.IsUnwalkable) { blocked.Add(new Vector2Int(cell.X, cell.Y)); }
            }
            Transform root = null;
            int placed = 0;
            foreach (MapSources.ObjectSpawn spawn in spawns)
            {
                if (spawn.Map != mapId || !templates.TryGetValue(spawn.Entry, out MapSources.ObjectTemplate template)
                    || template.Type != MapSources.MapChangerType)
                {
                    continue;
                }
                if (!knownMaps.Contains(template.TargetMap))
                {
                    Debug.LogWarning($"[MapContentPlacer] Passage {spawn.Guid} '{template.Name}' leads to unknown map {template.TargetMap}.");
                    continue;
                }
                root ??= CreateRoot(grid, PortalRootName);
                GameObject portal = new($"{template.Name} {spawn.Guid}");
                portal.transform.SetParent(root, false);
                portal.transform.position = grid.transform.TransformPoint(CellMapSpace.ToGridLocal(map.Size, spawn.X, spawn.Y));
                SerializedObject serialized = new(portal.AddComponent<MapPortal>());
                serialized.FindProperty("m_TargetMapId").intValue = template.TargetMap;
                // Targets are whole cells; players arrive on the cell centre.
                serialized.FindProperty("m_TargetCell").vector2Value = new Vector2(template.TargetX + 0.5f, template.TargetY + 0.5f);
                serialized.FindProperty("m_RequiredItem").intValue = template.RequiredItem;
                // Nobody can stand on a passage inside a wall; touching it from a neighbouring cell counts.
                bool inWall = blocked.Contains(new Vector2Int(Mathf.FloorToInt(spawn.X), Mathf.FloorToInt(spawn.Y)));
                serialized.FindProperty("m_Reach").intValue = inWall ? 1 : 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                if (models.TryGetValue(template.Model, out MapSources.ObjectModel model))
                {
                    AddPortalSprite(portal, template, model, library, material);
                }
                placed++;
            }
            return placed;
        }

        private static void AddPortalSprite(GameObject portal, MapSources.ObjectTemplate template,
            MapSources.ObjectModel model, MapSpriteLibrary library, Material material)
        {
            Sprite sprite;
            Vector3 offset = Vector3.zero;
            if (!string.IsNullOrEmpty(model.Image))
            {
                sprite = library.GetTile(model.Image)?.sprite;
            }
            else
            {
                sprite = LoadFirstAnimationFrame(model, out offset);
            }
            if (sprite == null) { return; }
            GameObject visual = new("Sprite");
            visual.transform.SetParent(portal.transform, false);
            visual.transform.localPosition = offset;
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;
            renderer.sortingOrder = (template.Flags & RenderOnFloorFlag) != 0 ? FloorOrder : 0;
        }

        /// <summary>
        /// First frame of a model's frame animation as a still sprite. The animation description
        /// (<c>.sa</c>) names the frame images and where each sits in a 64 pixel box; the model adds
        /// its own offset. With the offset (32, 48) the box lies exactly on the object's cell.
        /// </summary>
        private static Sprite LoadFirstAnimationFrame(MapSources.ObjectModel model, out Vector3 offset)
        {
            offset = Vector3.zero;
            string description = MapSources.Folder + "/" + model.Animation;
            if (string.IsNullOrEmpty(model.Animation) || !File.Exists(description)) { return null; }
            string fileName = null;
            Vector2 frameOffset = Vector2.zero;
            foreach (string line in File.ReadAllLines(description))
            {
                if (line.StartsWith("filename=", System.StringComparison.Ordinal)) { fileName = line.Substring("filename=".Length).Trim(); }
                string[] parts = line.Split(',');
                if (parts.Length == 3 && parts[0].Trim() == "1")
                {
                    frameOffset = new Vector2(int.Parse(parts[1]), int.Parse(parts[2]));
                }
            }
            string imagePath = fileName == null ? null : Directory
                .EnumerateFiles("Assets/Art", fileName + "_1.png", SearchOption.AllDirectories)
                .Select(path => path.Replace('\\', '/'))
                .FirstOrDefault();
            if (imagePath == null) { return null; }

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(imagePath);
            if (importer.textureType != TextureImporterType.Sprite
                || !Mathf.Approximately(importer.spritePixelsPerUnit, CellMapSpace.PixelsPerUnit))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = CellMapSpace.PixelsPerUnit;
                importer.SaveAndReimport();
            }
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(imagePath);
            if (sprite == null) { return null; }
            // Centre of the image in pixels from the cell centre, y pointing down.
            Vector2 centre = new Vector2(model.OffsetX, model.OffsetY) - new Vector2(64f, 64f) + frameOffset
                + new Vector2(sprite.rect.width, sprite.rect.height) * 0.5f;
            Vector2 pivot = (sprite.pivot - new Vector2(sprite.rect.width, sprite.rect.height) * 0.5f) / CellMapSpace.PixelsPerUnit;
            offset = new Vector3(centre.x / CellMapSpace.PixelsPerUnit + pivot.x, -centre.y / CellMapSpace.PixelsPerUnit + pivot.y, 0f);
            return sprite;
        }

        private static Transform CreateRoot(Grid grid, string name)
        {
            Transform root = new GameObject(name).transform;
            root.SetParent(grid.transform, false);
            return root;
        }
    }
}
