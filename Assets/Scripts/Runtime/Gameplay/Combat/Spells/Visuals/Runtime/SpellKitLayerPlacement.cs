using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Lage und Zeichen-Reihenfolge eines Sprite-Layers innerhalb seines Kits
    /// (<see cref="SpellKitSorting"/>), fuer beide Layer-Arten gleich.
    /// </summary>
    internal static class SpellKitLayerPlacement
    {
        private const int k_AboveUnitsSortingOrder = 100;
        private const int k_UnitSortingOrder = 0;
        private const int k_BelowUnitsSortingOrder = -50;
        private const int k_GroundSortingOrder = 50;

        /// <summary>Abstand im Tiefen-Schluessel der Kamera zwischen Anker und den Layern davor.</summary>
        private const float k_SortBiasStep = 0.002f;

        /// <summary>Setzt lokale Position, Drehung und Sortierung eines Layers.</summary>
        /// <param name="layerRenderer">Renderer des Layers.</param>
        /// <param name="sorting">Zeichenebene des Kits.</param>
        /// <param name="offsetPx">Versatz zum Anker in Pixeln (Y unten).</param>
        /// <param name="orderOffset">Reihenfolge innerhalb des Kits (+1 vor, -1 hinter dem primaeren Layer).</param>
        /// <param name="rollDegrees">Drehung um die Blickachse.</param>
        public static void Place(
            SpriteRenderer layerRenderer,
            SpellKitSorting sorting,
            Vector2 offsetPx,
            int orderOffset,
            float rollDegrees)
        {
            Vector3 local = SpellVisualLayout.ToLocalPosition(offsetPx);
            switch (sorting)
            {
                case SpellKitSorting.WithUnit:
                    layerRenderer.sortingOrder = k_UnitSortingOrder;
                    local.z = DepthInFrontOfAnchor(local.y, orderOffset);
                    break;
                case SpellKitSorting.BelowUnits:
                    layerRenderer.sortingOrder = k_BelowUnitsSortingOrder + orderOffset;
                    break;
                case SpellKitSorting.Ground:
                    layerRenderer.sortingOrder = k_GroundSortingOrder + orderOffset;
                    break;
                default:
                    layerRenderer.sortingOrder = k_AboveUnitsSortingOrder + orderOffset;
                    break;
            }
            Transform layerTransform = layerRenderer.transform;
            layerTransform.localPosition = local;
            layerTransform.localRotation = Quaternion.Euler(0f, 0f, rollDegrees);
        }

        /// <summary>
        /// Lokales Z, mit dem ein Layer in der Tiefen-Sortierung der Kamera knapp vor dem
        /// Anker (den Fuessen der Einheit) liegt, egal wie hoch er gezeichnet wird. Die
        /// Kamera sortiert nach <c>axis.y * y + axis.z * z</c>; Z aendert das Bild nicht.
        /// </summary>
        private static float DepthInFrontOfAnchor(float localY, int orderOffset)
        {
            Camera sortCamera = Camera.main;
            if (sortCamera == null || sortCamera.transparencySortMode != TransparencySortMode.CustomAxis)
            {
                return 0f;
            }
            Vector3 axis = sortCamera.transparencySortAxis;
            if (Mathf.Abs(axis.z) < 1e-4f)
            {
                return 0f;
            }
            float bias = k_SortBiasStep * (2 + orderOffset);
            return -(axis.y * localY + bias) / axis.z;
        }
    }
}
