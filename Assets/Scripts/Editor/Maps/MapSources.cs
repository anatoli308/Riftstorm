using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Riftstorm.Game.World;

namespace Riftstorm.EditorTools
{
    /// <summary>
    /// Source tables of the map prefabs, all in <c>Assets/StreamingAssets/maps</c>: the cell map
    /// files, the map list, sprite hotspots, NPC spawns and the placed world objects.
    /// </summary>
    internal static class MapSources
    {
        /// <summary>Project folder with every source file.</summary>
        internal const string Folder = "Assets/StreamingAssets/maps";

        /// <summary>World object type of a passage to another map.</summary>
        internal const int MapChangerType = 4;

        /// <summary>Reads the map list.</summary>
        internal static List<MapEntry> LoadMaps() => Load<List<MapEntry>>("maps.json");

        /// <summary>Reads and decodes one cell map file.</summary>
        internal static CellMapFile ReadMap(string name) => CellMapFile.Read(File.ReadAllBytes($"{Folder}/{name}.map"));

        /// <summary>Reads the sprite pivots in pixels from the top left corner, keyed by image file name.</summary>
        internal static Dictionary<string, int[]> LoadHotspots()
        {
            return new Dictionary<string, int[]>(Load<Dictionary<string, int[]>>("sprite_hotspots.json"),
                System.StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Reads the NPC spawns of all maps.</summary>
        internal static List<NpcSpawn> LoadNpcSpawns() => Load<List<NpcSpawn>>("npc_spawns.json");

        /// <summary>Reads the world object templates, keyed by entry.</summary>
        internal static Dictionary<int, ObjectTemplate> LoadObjectTemplates()
        {
            Dictionary<int, ObjectTemplate> templates = new();
            foreach (ObjectTemplate template in Load<List<ObjectTemplate>>("object_templates.json")) { templates[template.Entry] = template; }
            return templates;
        }

        /// <summary>Reads the placed world objects of all maps.</summary>
        internal static List<ObjectSpawn> LoadObjectSpawns() => Load<List<ObjectSpawn>>("object_spawns.json");

        /// <summary>Reads the world object models, keyed by model id.</summary>
        internal static Dictionary<int, ObjectModel> LoadObjectModels()
        {
            Dictionary<int, ObjectModel> models = new();
            foreach (ObjectModel model in Load<List<ObjectModel>>("object_models.json")) { models[model.Id] = model; }
            return models;
        }

        private static T Load<T>(string fileName)
        {
            return JsonConvert.DeserializeObject<T>(File.ReadAllText(Folder + "/" + fileName))
                ?? throw new InvalidDataException(fileName + " is empty.");
        }

        /// <summary>Row of <c>maps.json</c>.</summary>
        internal sealed class MapEntry
        {
            [JsonProperty("id")] public int Id { get; set; }
            [JsonProperty("name")] public string Name { get; set; }

            /// <summary>Map position where players enter; <c>null</c> for maps nothing leads to yet.</summary>
            [JsonProperty("start")] public float[] Start { get; set; }
        }

        /// <summary>Row of <c>npc_spawns.json</c>.</summary>
        internal sealed class NpcSpawn
        {
            [JsonProperty("guid")] public int Guid { get; set; }
            [JsonProperty("entry")] public int Entry { get; set; }
            [JsonProperty("map")] public int Map { get; set; }
            [JsonProperty("position_x")] public float X { get; set; }
            [JsonProperty("position_y")] public float Y { get; set; }
            [JsonProperty("orientation")] public float? Orientation { get; set; }

            /// <summary>Seconds until the dead NPC reappears; zero or less never.</summary>
            [JsonProperty("respawn_time")] public float RespawnTime { get; set; }

            /// <summary>Idle movement: 0 stands still, 1 wanders within <see cref="WanderDistance"/>.</summary>
            [JsonProperty("movement_type")] public int MovementType { get; set; }

            /// <summary>Wander distance around the spawn position in map cells.</summary>
            [JsonProperty("wander_distance")] public float WanderDistance { get; set; }

            /// <summary>Non-zero: the NPC calls idle allies when it enters combat and answers their calls.</summary>
            [JsonProperty("call_for_help")] public int CallForHelp { get; set; }
        }

        /// <summary>Row of <c>object_templates.json</c>. For a map changer the data fields hold the target.</summary>
        internal sealed class ObjectTemplate
        {
            [JsonProperty("entry")] public int Entry { get; set; }
            [JsonProperty("name")] public string Name { get; set; }
            [JsonProperty("type")] public int Type { get; set; }
            [JsonProperty("flags")] public int Flags { get; set; }
            [JsonProperty("model")] public int Model { get; set; }
            [JsonProperty("required_item")] public int RequiredItem { get; set; }
            [JsonProperty("data1")] public int TargetMap { get; set; }
            [JsonProperty("data3")] public float TargetX { get; set; }
            [JsonProperty("data4")] public float TargetY { get; set; }
        }

        /// <summary>Row of <c>object_spawns.json</c>.</summary>
        internal sealed class ObjectSpawn
        {
            [JsonProperty("guid")] public int Guid { get; set; }
            [JsonProperty("entry")] public int Entry { get; set; }
            [JsonProperty("map")] public int Map { get; set; }
            [JsonProperty("position_x")] public float X { get; set; }
            [JsonProperty("position_y")] public float Y { get; set; }
        }

        /// <summary>Row of <c>object_models.json</c>: either one map image or a frame animation.</summary>
        internal sealed class ObjectModel
        {
            [JsonProperty("id")] public int Id { get; set; }

            /// <summary>Map image drawn by its hotspot, or <c>null</c>.</summary>
            [JsonProperty("name_closed")] public string Image { get; set; }

            /// <summary>Frame animation (<c>name.sa</c>) drawn centred with a pixel offset, or <c>null</c>.</summary>
            [JsonProperty("anim_name_closed")] public string Animation { get; set; }
            [JsonProperty("anim_closed_offset_x")] public int OffsetX { get; set; }
            [JsonProperty("anim_closed_offset_y")] public int OffsetY { get; set; }
        }
    }
}
