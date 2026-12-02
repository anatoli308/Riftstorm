using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Rechnet die Pixel-Angaben der Kit- und Animations-Tabellen in die Lage
    /// eines Sprite-Layers um. Alle Pixel sind Bildschirm-Pixel der Quelle
    /// (X rechts, Y unten), <see cref="PixelsPerUnit"/> davon sind eine Welt-Einheit.
    /// </summary>
    /// <remarks>
    /// Eine Animation wird in einer quadratischen Zeichenflaeche der Kantenlaenge
    /// <see cref="SpellAnimationDefinition.DisplayCanvasPx"/> gezeichnet. Der
    /// Kit-Offset nennt, wo deren rechte untere Ecke relativ zum Anker (Fuesse der
    /// Einheit) liegt: <c>x</c> ist fast immer die halbe Kantenlaenge (horizontal
    /// zentriert), <c>y = 0</c> stellt die Flaeche auf die Fuesse.
    /// </remarks>
    public static class SpellVisualLayout
    {
        /// <summary>Quell-Pixel pro Welt-Einheit.</summary>
        public const float PixelsPerUnit = 64f;

        /// <summary>
        /// Versatz des Zeichenflaechen-Zentrums zum Anker in Pixeln.
        /// </summary>
        /// <param name="offsetXPx">Kit-Feld <c>spranim_x</c>; 0 = nicht gesetzt, horizontal zentriert.</param>
        /// <param name="offsetYPx">Ausgewerteter Wert von <c>spranim_y</c>.</param>
        /// <param name="canvasPx">Kantenlaenge der Zeichenflaeche auf dem Bildschirm.</param>
        public static Vector2 CanvasCenterOffsetPx(float offsetXPx, float offsetYPx, float canvasPx)
        {
            float half = canvasPx * 0.5f;
            float x = offsetXPx > 0f ? offsetXPx - half : 0f;
            return new Vector2(x, offsetYPx - half);
        }

        /// <summary>
        /// Versatz des Zeichenflaechen-Zentrums eines Layers zum Anker in Pixeln,
        /// inklusive Auswertung des Y-Ausdrucks.
        /// </summary>
        /// <param name="offsetXPx">Kit-Feld <c>spranim_x</c>.</param>
        /// <param name="offsetYExpression">Kit-Feld <c>spranim_y</c> (Zahl oder Ausdruck).</param>
        /// <param name="animation">Animation des Layers.</param>
        /// <param name="unitHeightPx">Pixel-Hoehe der Einheit, an der das Kit haengt.</param>
        public static Vector2 LayerOffsetPx(
            float offsetXPx,
            string offsetYExpression,
            SpellAnimationDefinition animation,
            float unitHeightPx)
        {
            float canvasPx = animation != null ? animation.DisplayCanvasPx : 0f;
            float offsetYPx = SpellOffsetExpression.Evaluate(offsetYExpression, unitHeightPx, canvasPx);
            return CanvasCenterOffsetPx(offsetXPx, offsetYPx, canvasPx);
        }

        /// <summary>Versatz eines Partikelsystems zum Anker in Welt-Einheiten (Y oben).</summary>
        /// <param name="offsetXPx">Kit-Feld <c>psystem_x</c>.</param>
        /// <param name="offsetYExpression">Kit-Feld <c>psystem_y</c> (Zahl oder Ausdruck).</param>
        /// <param name="unitHeightPx">Pixel-Hoehe der Einheit, an der das Kit haengt.</param>
        public static Vector2 ParticleOffset(float offsetXPx, string offsetYExpression, float unitHeightPx)
        {
            float offsetYPx = SpellOffsetExpression.Evaluate(offsetYExpression, unitHeightPx, 0f);
            return new Vector2(offsetXPx / PixelsPerUnit, -offsetYPx / PixelsPerUnit);
        }

        /// <summary>Wandelt einen Pixel-Versatz (Y unten) in eine lokale Position (Y oben).</summary>
        public static Vector3 ToLocalPosition(Vector2 offsetPx)
        {
            return new Vector3(offsetPx.x / PixelsPerUnit, -offsetPx.y / PixelsPerUnit, 0f);
        }

        /// <summary>
        /// Sprite-Pivot (0..1, Ursprung unten links) eines Frames, so dass das
        /// Zentrum der Zeichenflaeche auf dem Transform des Layers liegt.
        /// </summary>
        /// <param name="animation">Animation mit den Frame-Offsets.</param>
        /// <param name="frameIndex">0-basierter Frame-Index.</param>
        /// <param name="textureWidth">Breite der Frame-Textur in Pixeln.</param>
        /// <param name="textureHeight">Hoehe der Frame-Textur in Pixeln.</param>
        public static Vector2 FramePivot(
            SpellAnimationDefinition animation,
            int frameIndex,
            int textureWidth,
            int textureHeight)
        {
            Vector2 center = new(0.5f, 0.5f);
            if (animation == null || animation.Frames == null || textureWidth <= 0 || textureHeight <= 0
                || frameIndex < 0 || frameIndex >= animation.Frames.Count || animation.Frames[frameIndex] == null)
            {
                return center;
            }
            float half = animation.DisplayCanvasPx * 0.5f;
            if (half <= 0f)
            {
                return center;
            }
            // Frame-Offsets stehen in Quell-Pixeln, die Texturen sind bereits um scale verkleinert.
            float sourceToDisplay = animation.Scale > 0f ? 1f / animation.Scale : 1f;
            SpellAnimationFrame frame = animation.Frames[frameIndex];
            return new Vector2(
                (half - frame.X * sourceToDisplay) / textureWidth,
                1f - (half - frame.Y * sourceToDisplay) / textureHeight);
        }
    }
}
