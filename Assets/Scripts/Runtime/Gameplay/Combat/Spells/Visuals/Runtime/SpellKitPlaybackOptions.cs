using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>Zeichenebene eines Kits relativ zu den Einheiten der Welt.</summary>
    public enum SpellKitSorting
    {
        /// <summary>Ueber allen Einheiten (Casting-, Travel- und Impact-Kits).</summary>
        AboveUnits = 0,
        /// <summary>Nach Tiefe zusammen mit den Einheiten sortiert, knapp vor dem Anker (<c>aura_kit_ontop</c>).</summary>
        WithUnit = 1,
        /// <summary>Unter allen Einheiten und ueber dem Boden (<c>aura_kit_below</c>).</summary>
        BelowUnits = 2,
        /// <summary>Boden-Kit an einem festen Weltpunkt (<c>go_kit</c>).</summary>
        Ground = 3,
    }

    /// <summary>Parameter einer <see cref="SpellKitPlayback"/>-Wiedergabe.</summary>
    public struct SpellKitPlaybackOptions
    {
        /// <summary>Pixel-Hoehe der Einheit, an der das Kit haengt (Bezeichner <c>height</c> der Offsets).</summary>
        public float UnitHeightPx;

        /// <summary>Wiederholungs-Art der Sprite-Layer; alles ausser <see cref="SpellAnimationLoop.Once"/> laeuft bis <see cref="SpellKitPlayback.Stop"/>.</summary>
        public SpellAnimationLoop Loop;

        /// <summary>Bei wiederholter Wiedergabe: Sekunden, nach denen sie von selbst endet. 0 = bis <see cref="SpellKitPlayback.Stop"/>.</summary>
        public float LoopSeconds;

        /// <summary>Zeichenebene der Sprite-Layer.</summary>
        public SpellKitSorting Sorting;

        /// <summary>Kit-Sound beim Start abspielen.</summary>
        public bool PlaySound;

        /// <summary>Partikelsystem des Kits starten.</summary>
        public bool SpawnParticles;

        /// <summary>Das GameObject zerstoeren, sobald alle Teile fertig sind.</summary>
        public bool DestroyWhenFinished;

        /// <summary>Flugrichtung auf dem Bildschirm fuer Richtungs-Sprites (<c>$d</c>).</summary>
        public Vector2 Direction;

        /// <summary>Drehung der nicht richtungs-benannten Sprite-Layer um die Blickachse in Grad.</summary>
        public float SpriteRollDegrees;
    }
}
