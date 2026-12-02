using UnityEngine;

namespace Riftstorm.Game.Spells.Projectiles
{
    /// <summary>Range rule of a straight-flying skillshot projectile.</summary>
    public static class ProjectileRangeRules
    {
        /// <summary>
        /// Limits the step of one frame to the distance left until the maximum range, so a long
        /// frame cannot hit anything beyond it.
        /// </summary>
        /// <param name="step">Wanted step in world units.</param>
        /// <param name="traveledCells">Distance flown so far in map cells.</param>
        /// <param name="maxRangeCells">Maximum range in map cells.</param>
        /// <param name="cellsPerWorldUnit">Map cells per world unit along the flight direction.</param>
        /// <returns>Step in world units up to the range at most; zero once the range is reached.</returns>
        public static float ClampStepToRange(float step, float traveledCells, float maxRangeCells, float cellsPerWorldUnit)
        {
            float remainingCells = maxRangeCells - traveledCells;
            if (remainingCells <= 0f || cellsPerWorldUnit <= 0f)
            {
                return 0f;
            }
            return Mathf.Min(step, remainingCells / cellsPerWorldUnit);
        }
    }
}
