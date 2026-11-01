using UnityEngine;
using UnityEngine.Tilemaps;

namespace Riftstorm.Game.World
{
    /// <summary>Paintable terrain tile that keeps its texture phase aligned with neighbouring XY cells.</summary>
    public sealed class ContinuousTerrainTile : Tile
    {
        /// <summary>Number of repeating atlas phases on either grid axis.</summary>
        public const int Cycle = 8;
        [SerializeField] private Sprite[] m_Phases = System.Array.Empty<Sprite>();

        /// <summary>Assigns the generated atlas phases; used by the editor terrain importer.</summary>
        public void Configure(Sprite[] phases)
        {
            m_Phases = phases;
            sprite = phases[0];
            colliderType = ColliderType.None;
        }

        /// <summary>Selects an allocation-free atlas phase from the tile's grid coordinates.</summary>
        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
        {
            base.GetTileData(position, tilemap, ref tileData);
            if (m_Phases.Length != Cycle * Cycle) { return; }
            int horizontal = (position.x % Cycle + Cycle) % Cycle;
            int vertical = (position.y % Cycle + Cycle) % Cycle;
            tileData.sprite = m_Phases[vertical * Cycle + horizontal];
            tileData.colliderType = ColliderType.None;
        }
    }
}