using UnityEngine;
using UnityEngine.Tilemaps;

namespace Riftstorm.Game.World
{
    /// <summary>Terrain overlay that fades its texture towards exposed isometric cell edges.</summary>
    public sealed class SoftTerrainTile : Tile
    {
        [SerializeField] private Sprite[] m_Phases = System.Array.Empty<Sprite>();
        private const int Masks = 16;

        /// <summary>Assigns phase-by-edge-mask sprites produced by the editor importer.</summary>
        public void Configure(Sprite[] phases)
        {
            m_Phases = phases;
            sprite = phases[15];
            colliderType = ColliderType.None;
        }

        /// <summary>Chooses a continuous phase and four-neighbour edge fade without allocations.</summary>
        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
        {
            base.GetTileData(position, tilemap, ref tileData);
            int horizontal = (position.x % ContinuousTerrainTile.Cycle + ContinuousTerrainTile.Cycle) % ContinuousTerrainTile.Cycle;
            int vertical = (position.y % ContinuousTerrainTile.Cycle + ContinuousTerrainTile.Cycle) % ContinuousTerrainTile.Cycle;
            int mask = 0;
            if (tilemap.GetTile(position + Vector3Int.left) == this) { mask |= 1; }
            if (tilemap.GetTile(position + Vector3Int.right) == this) { mask |= 2; }
            if (tilemap.GetTile(position + Vector3Int.down) == this) { mask |= 4; }
            if (tilemap.GetTile(position + Vector3Int.up) == this) { mask |= 8; }
            int index = (vertical * ContinuousTerrainTile.Cycle + horizontal) * Masks + mask;
            if (index < m_Phases.Length) { tileData.sprite = m_Phases[index]; }
            tileData.colliderType = ColliderType.None;
        }

        /// <summary>Refreshes adjacent masks after a user paints or removes a terrain cell.</summary>
        public override void RefreshTile(Vector3Int position, ITilemap tilemap)
        {
            for (int horizontal = -1; horizontal <= 1; horizontal++)
            {
                for (int vertical = -1; vertical <= 1; vertical++)
                {
                    tilemap.RefreshTile(position + new Vector3Int(horizontal, vertical, 0));
                }
            }
        }
    }
}