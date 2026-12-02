using System.Collections.Generic;
using Newtonsoft.Json;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>Wiedergabe-Art eines Power-Sheets (FLARE <c>type</c>).</summary>
    public enum PowerSheetPlayMode
    {
        /// <summary>Wiederholt sich, solange die Phase laeuft.</summary>
        Looped = 0,
        /// <summary>Spielt einmal.</summary>
        PlayOnce = 1,
        /// <summary>Spielt einmal vor und wieder zurueck.</summary>
        BackForth = 2,
    }

    /// <summary>Eine Zelle eines Power-Sheets: Rechteck im Bild und Hotspot relativ zu dessen linker oberer Ecke.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class PowerSheetCell
    {
        /// <summary>Linke Kante im Bild in Pixeln.</summary>
        [JsonProperty("x")] public int X;
        /// <summary>Obere Kante im Bild in Pixeln (Ursprung oben links).</summary>
        [JsonProperty("y")] public int Y;
        /// <summary>Breite in Pixeln.</summary>
        [JsonProperty("w")] public int W;
        /// <summary>Hoehe in Pixeln.</summary>
        [JsonProperty("h")] public int H;
        /// <summary>Hotspot-X ab der linken Kante der Zelle; darf ausserhalb liegen.</summary>
        [JsonProperty("ox")] public int Ox;
        /// <summary>Hotspot-Y ab der oberen Kante der Zelle; darf ausserhalb liegen.</summary>
        [JsonProperty("oy")] public int Oy;

        /// <summary>True fuer die 1x1-Zelle, mit der FLARE eine nicht gezeichnete Richtung fuellt.</summary>
        public bool IsPlaceholder => W <= 1 && H <= 1;
    }

    /// <summary>
    /// Ein FLARE-Power-Sheet aus <c>StreamingAssets/powers/&lt;name&gt;.json</c>: ein gepacktes Bild
    /// unter <c>Art/powers</c> mit Zellen je Frame und Richtung. Das Format ist das FLARE-Atlas-JSON
    /// der Einheiten mit genau einer Animation <c>power</c>.
    /// </summary>
    /// <remarks>
    /// Eigener, kleiner Leser statt <c>FlareAtlasDef</c>: jener liegt im Game-Assembly und traegt das
    /// Charakter-/MUGEN-Modell, das die Spell-Visuals nicht brauchen.
    /// </remarks>
    public sealed class PowerSheetDefinition
    {
        /// <summary>Anzahl Richtungen eines FLARE-Sheets.</summary>
        public const int DirectionSlots = 8;

        /// <summary>Ordner der Bilder unter <c>Art</c> und der Definitionen unter <c>StreamingAssets</c>.</summary>
        public const string Folder = "powers";

        private const string k_AnimationKey = "power";

        private readonly PowerSheetCell[][] m_Cells;

        /// <summary>Name des Sheets (Dateiname ohne Endung).</summary>
        public string Name { get; }

        /// <summary>Texture-Key des Bildes (<c>powers/&lt;bild&gt;</c>, ohne Endung). Mehrere Sheets duerfen ein Bild teilen.</summary>
        public string TextureKey { get; }

        /// <summary>Anzahl Frames.</summary>
        public int FramesCount => m_Cells.Length;

        /// <summary>Dauer eines Durchgangs ueber alle Frames in Millisekunden.</summary>
        public int DurationMs { get; }

        /// <summary>Wiedergabe-Art.</summary>
        public PowerSheetPlayMode PlayMode { get; }

        /// <summary>Frames, in denen eine FLARE-Power trifft (<c>active_frame</c>); leer, wenn nicht angegeben.</summary>
        public IReadOnlyList<int> ActiveFrames { get; }

        /// <summary>Anzahl Richtungen mit gezeichneten Zellen (8, 4, 3, 2 oder 1).</summary>
        public int DirectionCount { get; }

        /// <summary>True, wenn alle acht Richtungen gezeichnet sind; sonst gilt immer Richtung 0.</summary>
        public bool IsDirectional => DirectionCount == DirectionSlots;

        /// <summary>Anzeigedauer eines Frames in Sekunden.</summary>
        public float FrameSeconds => System.Math.Max(DurationMs, 1) / (1000f * System.Math.Max(FramesCount, 1));

        private PowerSheetDefinition(string name, string textureKey, AnimationDto animation)
        {
            Name = name;
            TextureKey = textureKey;
            DurationMs = animation.DurationMs;
            PlayMode = ParsePlayMode(animation.Type);
            ActiveFrames = animation.ActiveFrames ?? System.Array.Empty<int>();
            m_Cells = BuildCells(animation);
            DirectionCount = CountDrawnDirections(m_Cells);
        }

        /// <summary>Zelle eines Frames in einer Richtung oder <c>null</c>, wenn sie fehlt.</summary>
        public PowerSheetCell CellAt(int frame, int direction)
        {
            if (frame < 0 || frame >= m_Cells.Length || direction < 0 || direction >= DirectionSlots)
            {
                return null;
            }
            return m_Cells[frame][direction];
        }

        /// <summary>
        /// Liest ein Sheet aus dem Text seiner JSON-Datei. Liefert <c>null</c>, wenn Bild oder
        /// Animation fehlen; kaputtes JSON wirft <see cref="JsonException"/>.
        /// </summary>
        /// <param name="name">Name des Sheets (Dateiname ohne Endung).</param>
        /// <param name="json">Inhalt der Datei.</param>
        public static PowerSheetDefinition FromJson(string name, string json)
        {
            SheetDto dto = JsonConvert.DeserializeObject<SheetDto>(json);
            if (dto == null || string.IsNullOrEmpty(dto.Image) || dto.Animations == null
                || !dto.Animations.TryGetValue(k_AnimationKey, out AnimationDto animation)
                || animation?.Frames == null || animation.Frames.Count == 0)
            {
                return null;
            }
            return new PowerSheetDefinition(name, Folder + "/" + StripExtension(dto.Image), animation);
        }

        private static PowerSheetCell[][] BuildCells(AnimationDto animation)
        {
            int frames = animation.FramesCount > 0
                ? System.Math.Min(animation.FramesCount, animation.Frames.Count)
                : animation.Frames.Count;
            PowerSheetCell[][] cells = new PowerSheetCell[frames][];
            for (int f = 0; f < frames; f++)
            {
                PowerSheetCell[] row = new PowerSheetCell[DirectionSlots];
                List<PowerSheetCell> source = animation.Frames[f];
                for (int d = 0; source != null && d < DirectionSlots && d < source.Count; d++)
                {
                    row[d] = source[d];
                }
                cells[f] = row;
            }
            return cells;
        }

        private static int CountDrawnDirections(PowerSheetCell[][] cells)
        {
            int count = 0;
            for (int d = 0; d < DirectionSlots; d++)
            {
                for (int f = 0; f < cells.Length; f++)
                {
                    PowerSheetCell cell = cells[f][d];
                    if (cell != null && !cell.IsPlaceholder)
                    {
                        count++;
                        break;
                    }
                }
            }
            return count;
        }

        private static PowerSheetPlayMode ParsePlayMode(string type)
        {
            switch (type)
            {
                case "play_once": return PowerSheetPlayMode.PlayOnce;
                case "back_forth": return PowerSheetPlayMode.BackForth;
                default: return PowerSheetPlayMode.Looped;
            }
        }

        private static string StripExtension(string fileName)
        {
            int dot = fileName.LastIndexOf('.');
            return dot > 0 ? fileName.Substring(0, dot) : fileName;
        }

        [JsonObject(MemberSerialization.OptIn)]
        private sealed class SheetDto
        {
            [JsonProperty("image")] public string Image;
            [JsonProperty("animations")] public Dictionary<string, AnimationDto> Animations;
        }

        [JsonObject(MemberSerialization.OptIn)]
        private sealed class AnimationDto
        {
            [JsonProperty("frames_count")] public int FramesCount;
            [JsonProperty("duration_ms")] public int DurationMs;
            [JsonProperty("type")] public string Type;
            [JsonProperty("active_frame")] public int[] ActiveFrames;
            [JsonProperty("frames")] public List<List<PowerSheetCell>> Frames;
        }
    }
}
