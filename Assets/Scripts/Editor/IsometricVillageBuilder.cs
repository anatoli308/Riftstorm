using System.Collections.Generic;
using Riftstorm.Game.World;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Riftstorm.EditorTools
{
    /// <summary>Assembles starter settlement buildings from existing tile artwork and separate foot collisions.</summary>
    internal static class IsometricVillageBuilder
    {
        /// <summary>Paints six occupied buildings, a ruined outpost and configured village props.</summary>
        internal static void Build(IsometricOpenWorldBuilder.Definition definition, Tilemap world, Tilemap solids,
            Tilemap buildings, Tilemap roofs, Dictionary<string, Tile> tiles, ContinuousTerrainTile paving, Tile footprint,
            Dictionary<string, Tile[]> families)
        {
            foreach (IsometricOpenWorldBuilder.BuildingDefinition building in definition.Buildings)
            {
                int left = building.Cell[0];
                int bottom = building.Cell[1];
                int width = building.Size[0];
                int height = building.Size[1];
                bool detailed = !string.IsNullOrEmpty(building.Art) && families.ContainsKey(building.Art);
                for (int row = 0; row < height; row++)
                {
                    for (int column = 0; column < width; column++)
                    {
                        Vector3Int cell = new(left + column, bottom + row, 0);
                        world.SetTile(cell, paving);
                        if (building.Roof)
                        {
                            solids.SetTile(cell, footprint);
                            if (!detailed) { roofs.SetTile(cell, paving); }
                        }
                        if (!detailed && (row == 0 || column == 0 || (!building.Roof && (row == height - 1 || column == width - 1))))
                        {
                            if (!building.Roof && (row == 0 && column == width / 2 || column == 0 && row == height / 2)) { continue; }
                            buildings.SetTile(cell, row == 0 ? tiles["Wall Left"] : tiles["Wall Right"]);
                            if (!building.Roof) { solids.SetTile(cell, footprint); }
                        }
                    }
                }
                if (building.Roof)
                {
                    if (detailed)
                    {
                        Tile[] views = families[building.Art];
                        buildings.SetTile(new Vector3Int(left + width / 2, bottom + height / 2, 0), views[building.View % views.Length]);
                    }
                    else { buildings.SetTile(new Vector3Int(left + width / 2, bottom, 0), tiles["Door"]); }
                    for (int step = bottom - 3; step < bottom; step++)
                    {
                        world.SetTile(new Vector3Int(left + width / 2, step, 0), paving);
                    }
                }
                GameObject marker = new(building.Name);
                marker.transform.SetParent(buildings.transform, false);
                marker.transform.position = world.GetCellCenterWorld(new Vector3Int(left, bottom, 0));
            }
            foreach (IsometricOpenWorldBuilder.PropDefinition prop in definition.Props)
            {
                Vector3Int cell = new(prop.Cell[0], prop.Cell[1], 0);
                buildings.SetTile(cell, tiles[prop.Tile]);
                if (prop.Solid) { solids.SetTile(cell, footprint); }
            }
            for (int row = -4; row <= 5; row++)
            {
                if (row == 0 || row == 1) { continue; }
                Vector3Int cell = new(-24, row, 0);
                buildings.SetTile(cell, tiles["Fence"]);
                solids.SetTile(cell, footprint);
            }
        }
    }
}