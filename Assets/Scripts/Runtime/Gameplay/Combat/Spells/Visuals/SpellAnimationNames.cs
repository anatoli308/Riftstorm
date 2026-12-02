using System;
using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals
{
    /// <summary>
    /// Regeln fuer die Animations-Namen der Kit-Tabelle (<c>spranim</c>,
    /// <c>spranim_2</c>, <c>directional_spranim</c>): Endung, Leer-Marker,
    /// Varianten ohne eigene Animation und der Richtungs-Platzhalter <c>$d</c>.
    /// </summary>
    public static class SpellAnimationNames
    {
        /// <summary>Platzhalter, der durch die Flugrichtung ersetzt wird (<c>arrow_$d</c>).</summary>
        public const string DirectionPlaceholder = "$d";

        /// <summary>
        /// Vorsatz, mit dem ein Animations-Feld statt einer <c>.sa</c>-Animation ein FLARE-Power-Sheet
        /// nennt (<c>power:fireball</c> = <c>StreamingAssets/powers/fireball.json</c>).
        /// </summary>
        public const string PowerSheetPrefix = "power:";

        private const string k_AnimationExtension = ".sa";
        private const string k_NoSpriteMarker = "0";

        // Varianten der Quelle ohne eigene Animations-Datei; sie fallen auf die Basis zurueck.
        private static readonly string[] s_VariantSuffixes = { "_solid", "solid", "_frfeet", "_frfreet" };

        // Achtel-Sektoren gegen den Uhrzeigersinn ab +X, wie die Dateien arrow_<richtung> heissen.
        private static readonly string[] s_DirectionTokens =
        {
            "east", "north_east", "north", "north_west", "west", "south_west", "south", "south_east",
        };

        /// <summary>
        /// Macht aus einem Tabellenwert den Katalog-Namen: ohne <c>.sa</c>. Leer und
        /// <c>"0"</c> bedeuten "kein Sprite" und ergeben einen leeren Namen.
        /// </summary>
        public static string Normalize(string kitValue)
        {
            if (string.IsNullOrWhiteSpace(kitValue))
            {
                return string.Empty;
            }
            string name = kitValue.Trim();
            if (name == k_NoSpriteMarker)
            {
                return string.Empty;
            }
            return name.EndsWith(k_AnimationExtension, StringComparison.OrdinalIgnoreCase)
                ? name.Substring(0, name.Length - k_AnimationExtension.Length)
                : name;
        }

        /// <summary>
        /// Liefert den Basis-Namen einer Variante (<c>magic_007_solid</c> &#8594;
        /// <c>magic_007</c>) oder <c>null</c>, wenn <paramref name="name"/> keine Variante ist.
        /// </summary>
        public static string StripVariantSuffix(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            for (int i = 0; i < s_VariantSuffixes.Length; i++)
            {
                string suffix = s_VariantSuffixes[i];
                if (name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return name.Substring(0, name.Length - suffix.Length);
                }
            }
            return null;
        }

        /// <summary>True, wenn der Name den Richtungs-Platzhalter enthaelt.</summary>
        public static bool IsDirectional(string name)
        {
            return !string.IsNullOrEmpty(name) && name.IndexOf(DirectionPlaceholder, StringComparison.Ordinal) >= 0;
        }

        /// <summary>True, wenn der Name ein Power-Sheet nennt (<see cref="PowerSheetPrefix"/>).</summary>
        public static bool IsPowerSheet(string name)
        {
            return !string.IsNullOrEmpty(name) && name.StartsWith(PowerSheetPrefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Name des Power-Sheets hinter dem Vorsatz; leer, wenn <paramref name="name"/> kein Power-Sheet nennt.</summary>
        public static string PowerSheetName(string name)
        {
            return IsPowerSheet(name) ? name.Substring(PowerSheetPrefix.Length).Trim() : string.Empty;
        }

        /// <summary>
        /// Richtungs-Bestandteil des Datei-Namens fuer eine Flugrichtung auf dem
        /// Bildschirm (+X = east, +Y = north). Ohne Richtung gilt <c>south</c>.
        /// </summary>
        public static string DirectionToken(Vector2 screenDirection)
        {
            if (screenDirection.sqrMagnitude < 1e-8f)
            {
                return s_DirectionTokens[6];
            }
            float degrees = Mathf.Atan2(screenDirection.y, screenDirection.x) * Mathf.Rad2Deg;
            int sector = Mathf.RoundToInt(degrees / 45f);
            return s_DirectionTokens[((sector % 8) + 8) % 8];
        }

        /// <summary>Ersetzt den Richtungs-Platzhalter in <paramref name="name"/> durch die Flugrichtung.</summary>
        public static string ApplyDirection(string name, Vector2 screenDirection)
        {
            return IsDirectional(name)
                ? name.Replace(DirectionPlaceholder, DirectionToken(screenDirection))
                : name;
        }
    }
}
