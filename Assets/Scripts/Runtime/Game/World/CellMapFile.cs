using System;
using System.Collections.Generic;
using System.Text;

namespace Riftstorm.Game.World
{
    /// <summary>
    /// Decoded content of a cell map (<c>.map</c>) file. The layout is taken from the shipped
    /// files (little endian, zero-terminated names); the cell flags are inferred from them:
    /// fences and the void around dungeon rooms carry <see cref="UnwalkableFlag"/> only,
    /// trees and walls carry both flags, and no original spawn stands on a sight-blocking cell.
    /// </summary>
    public sealed class CellMapFile
    {
        /// <summary>Sprite layers stored per cell: two ground overlays and one standing object.</summary>
        public const int LayerCount = 3;

        /// <summary>Cell flag that blocks movement.</summary>
        public const byte UnwalkableFlag = 0x20;

        /// <summary>Cell flag that blocks line of sight.</summary>
        public const byte SightBlockingFlag = 0x40;

        private readonly List<Cell> m_Cells = new();
        private readonly Dictionary<int, string> m_Terrains = new();
        private readonly Dictionary<int, int> m_Zones = new();
        private readonly Dictionary<int, int> m_Areas = new();

        private CellMapFile(int size)
        {
            Size = size;
        }

        /// <summary>Edge length of the square map in cells.</summary>
        public int Size { get; }

        /// <summary>Cells that carry flags or sprites, in file order.</summary>
        public IReadOnlyList<Cell> Cells => m_Cells;

        /// <summary>Ground image per terrain block id.</summary>
        public IReadOnlyDictionary<int, string> Terrains => m_Terrains;

        /// <summary>Zone id per terrain block id.</summary>
        public IReadOnlyDictionary<int, int> Zones => m_Zones;

        /// <summary>Area id per terrain block id.</summary>
        public IReadOnlyDictionary<int, int> Areas => m_Areas;

        /// <summary>One sprite placed on a cell layer.</summary>
        public readonly struct Layer
        {
            /// <summary>Creates a layer entry.</summary>
            public Layer(string texture, float scale)
            {
                Texture = texture;
                Scale = scale;
            }

            /// <summary>Image file name, or <c>null</c> when the layer is empty.</summary>
            public string Texture { get; }

            /// <summary>Uniform scale; 0 keeps the image size, a negative value mirrors it horizontally.</summary>
            public float Scale { get; }
        }

        /// <summary>A cell with its flags and layer sprites.</summary>
        public sealed class Cell
        {
            /// <summary>Creates a cell entry.</summary>
            public Cell(int x, int y, byte flags, Layer[] layers)
            {
                X = x;
                Y = y;
                Flags = flags;
                Layers = layers;
            }

            /// <summary>Column in map cell coordinates.</summary>
            public int X { get; }

            /// <summary>Row in map cell coordinates.</summary>
            public int Y { get; }

            /// <summary>Raw flag byte.</summary>
            public byte Flags { get; }

            /// <summary>Exactly <see cref="LayerCount"/> entries.</summary>
            public IReadOnlyList<Layer> Layers { get; }

            /// <summary>Whether movement is blocked on this cell.</summary>
            public bool IsUnwalkable => (Flags & UnwalkableFlag) != 0;
        }

        /// <summary>Decodes a map file.</summary>
        /// <exception cref="FormatException">The data does not follow the map layout.</exception>
        public static CellMapFile Read(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            Reader reader = new(data);
            int size = reader.ReadInt32();
            if (size <= 0)
            {
                throw new FormatException($"Map size {size} is not positive.");
            }
            CellMapFile map = new(size);
            string[] textures = reader.ReadNames("texture");
            int cellCount = reader.ReadCount("cell");
            for (int index = 0; index < cellCount; index++)
            {
                map.m_Cells.Add(ReadCell(reader, size, textures));
            }

            string[] terrainTextures = reader.ReadNames("terrain texture");
            // The terrain table only follows a non-empty terrain dictionary.
            int terrainCount = terrainTextures.Length > 0 ? reader.ReadCount("terrain") : 0;
            for (int index = 0; index < terrainCount; index++)
            {
                int terrainId = reader.ReadInt32();
                map.m_Terrains[terrainId] = Lookup(terrainTextures, reader.ReadInt32(), $"terrain {terrainId}");
            }

            if (!reader.AtEnd)
            {
                ReadPairs(reader, map.m_Zones, "zone");
            }
            if (!reader.AtEnd)
            {
                ReadPairs(reader, map.m_Areas, "area");
            }
            if (!reader.AtEnd)
            {
                throw new FormatException("Trailing bytes after the area table.");
            }
            return map;
        }

        private static Cell ReadCell(Reader reader, int size, string[] textures)
        {
            int cellId = reader.ReadInt32();
            if (cellId < 0 || cellId >= size * size)
            {
                throw new FormatException($"Cell id {cellId} lies outside a {size}x{size} map.");
            }
            byte flags = reader.ReadByte();
            Layer[] layers = new Layer[LayerCount];
            for (int layer = 0; layer < LayerCount; layer++)
            {
                if (reader.ReadByte() == 0)
                {
                    continue;
                }
                string texture = Lookup(textures, reader.ReadInt32(), $"cell {cellId}");
                layers[layer] = new Layer(texture, reader.ReadSingle());
            }
            return new Cell(cellId % size, cellId / size, flags, layers);
        }

        private static void ReadPairs(Reader reader, Dictionary<int, int> target, string what)
        {
            int count = reader.ReadCount(what);
            for (int index = 0; index < count; index++)
            {
                int key = reader.ReadInt32();
                target[key] = reader.ReadInt32();
            }
        }

        private static string Lookup(string[] names, int index, string owner)
        {
            if (index < 0 || index >= names.Length)
            {
                throw new FormatException($"{owner} uses name index {index} of {names.Length}.");
            }
            return names[index];
        }

        /// <summary>Sequential little-endian reader over the file bytes.</summary>
        private sealed class Reader
        {
            private readonly byte[] m_Data;
            private int m_Position;

            public Reader(byte[] data)
            {
                m_Data = data;
            }

            public bool AtEnd => m_Position >= m_Data.Length;

            public byte ReadByte()
            {
                Require(1);
                return m_Data[m_Position++];
            }

            public int ReadInt32()
            {
                Require(4);
                int value = BitConverter.ToInt32(m_Data, m_Position);
                m_Position += 4;
                return value;
            }

            public float ReadSingle()
            {
                Require(4);
                float value = BitConverter.ToSingle(m_Data, m_Position);
                m_Position += 4;
                return value;
            }

            public int ReadCount(string what)
            {
                int count = ReadInt32();
                if (count < 0 || count > m_Data.Length)
                {
                    throw new FormatException($"Implausible {what} count {count} at byte {m_Position - 4}.");
                }
                return count;
            }

            public string[] ReadNames(string what)
            {
                string[] names = new string[ReadCount(what)];
                for (int index = 0; index < names.Length; index++)
                {
                    int end = Array.IndexOf(m_Data, (byte)0, m_Position);
                    if (end < 0)
                    {
                        throw new FormatException($"Unterminated {what} name at byte {m_Position}.");
                    }
                    names[index] = Encoding.ASCII.GetString(m_Data, m_Position, end - m_Position);
                    m_Position = end + 1;
                }
                return names;
            }

            private void Require(int byteCount)
            {
                if (m_Position + byteCount > m_Data.Length)
                {
                    throw new FormatException($"Unexpected end of file at byte {m_Position}.");
                }
            }
        }
    }
}
