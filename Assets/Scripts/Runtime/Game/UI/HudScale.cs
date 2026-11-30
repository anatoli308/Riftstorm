using UnityEngine;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Massstab des HUD gegenueber seiner Entwurfsaufloesung. UI-Toolkit-Panels
    /// skalieren ueber ihre PanelSettings (Scale With Screen Size, Expand);
    /// IMGUI-Overlays wie Nametags und Schadenszahlen kennen das nicht und
    /// multiplizieren ihre Pixelmasse mit <see cref="Factor"/>.
    /// </summary>
    public static class HudScale
    {
        /// <summary>Breite, fuer die das HUD entworfen ist. Muss zur Reference Resolution der PanelSettings passen.</summary>
        public const float ReferenceWidth = 1920f;

        /// <summary>Hoehe, fuer die das HUD entworfen ist.</summary>
        public const float ReferenceHeight = 1080f;

        /// <summary>Massstab fuer das aktuelle Fenster.</summary>
        public static float Factor => Compute(Screen.width, Screen.height);

        /// <summary>
        /// Massstab fuer eine Fenstergroesse: die Entwurfsflaeche passt immer
        /// vollstaendig hinein, wie beim Match Mode Expand der PanelSettings.
        /// </summary>
        public static float Compute(float screenWidth, float screenHeight)
        {
            if (screenWidth <= 0f || screenHeight <= 0f)
            {
                return 1f;
            }
            return Mathf.Min(screenWidth / ReferenceWidth, screenHeight / ReferenceHeight);
        }
    }
}
