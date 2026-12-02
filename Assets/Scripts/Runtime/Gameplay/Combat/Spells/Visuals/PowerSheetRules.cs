using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Wiedergabe-Regeln der Power-Sheets ohne Unity-Objekte: Richtung und Frame-Folge.
    /// </summary>
    public static class PowerSheetRules
    {
        /// <summary>FLARE-Richtung fuer "keine Richtung" (Sued, wie eine stehende Einheit).</summary>
        public const int DefaultDirection = 6;

        private const int k_EastSector = 4;

        /// <summary>
        /// FLARE-Richtungsindex einer Bildschirm-Richtung (+X = Ost, +Y = Nord) in der Reihenfolge
        /// der Einheiten-Atlanten: 0 West, 1 Nordwest, 2 Nord, 3 Nordost, 4 Ost, 5 Suedost, 6 Sued,
        /// 7 Suedwest. Ohne Richtung gilt <see cref="DefaultDirection"/>.
        /// </summary>
        public static int DirectionIndex(Vector2 screenDirection)
        {
            if (screenDirection.sqrMagnitude < 1e-6f)
            {
                return DefaultDirection;
            }
            float degrees = Mathf.Atan2(screenDirection.y, screenDirection.x) * Mathf.Rad2Deg;
            // Achtel gegen den Uhrzeigersinn ab Ost; FLARE zaehlt im Uhrzeigersinn ab West.
            int sector = Mathf.RoundToInt(degrees / 45f);
            return (k_EastSector - sector) & 7;
        }

        /// <summary>
        /// Richtung, in der <paramref name="sheet"/> gezeigt wird: die Bildschirm-Richtung bei acht
        /// gezeichneten Richtungen, sonst immer 0.
        /// </summary>
        public static int DirectionFor(PowerSheetDefinition sheet, Vector2 screenDirection)
        {
            return sheet != null && sheet.IsDirectional ? DirectionIndex(screenDirection) : 0;
        }

        /// <summary>Anzahl Schritte eines Durchgangs: vor und zurueck zaehlt jeden Frame ausser dem letzten doppelt.</summary>
        public static int PassSteps(PowerSheetPlayMode mode, int framesCount)
        {
            if (framesCount <= 0)
            {
                return 0;
            }
            return mode == PowerSheetPlayMode.BackForth ? framesCount * 2 - 1 : framesCount;
        }

        /// <summary>Frame, der im Schritt <paramref name="step"/> eines Durchgangs gezeigt wird.</summary>
        public static int FrameAt(PowerSheetPlayMode mode, int framesCount, int step)
        {
            int last = framesCount - 1;
            if (last <= 0)
            {
                return 0;
            }
            int clamped = Mathf.Clamp(step, 0, PassSteps(mode, framesCount) - 1);
            return clamped <= last ? clamped : 2 * last - clamped;
        }

        /// <summary>
        /// True, wenn ein Sheet nach einem Durchgang von vorn beginnt: nur <see cref="PowerSheetPlayMode.Looped"/>
        /// in einer Phase, die selbst wiederholt (Flug, Aura, Boden mit Dauer).
        /// </summary>
        public static bool Repeats(PowerSheetPlayMode mode, bool phaseLoops)
        {
            return phaseLoops && mode == PowerSheetPlayMode.Looped;
        }
    }
}
