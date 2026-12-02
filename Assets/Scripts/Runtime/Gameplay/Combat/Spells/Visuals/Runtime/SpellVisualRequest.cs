using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Alles, was <see cref="SpellVisualSpawner.Spawn"/> fuer die Cast-Sequenz
    /// eines abgeschlossenen Casts braucht. Der Aufrufer loest Einheiten und ihre
    /// Hoehen auf; die Visual-Schicht sucht selbst keine Einheiten.
    /// </summary>
    public struct SpellVisualRequest
    {
        /// <summary>Per-Spell-Visual-Plan (typisch aus dem <see cref="SpellVisualResolver"/>).</summary>
        public SpellVisualDefinition Kit;

        /// <summary>Animations-Katalog zur Namensaufloesung.</summary>
        public SpellAnimationCatalog Animations;

        /// <summary>Partikel-Katalog; <c>null</c> = nur Sprites + Sound.</summary>
        public ParticleSystemCatalog Particles;

        /// <summary>Caster-Transform (nicht <c>null</c>).</summary>
        public Transform Source;

        /// <summary>Kopfhoehe des Casters in Welt-Einheiten.</summary>
        public float SourceHeight;

        /// <summary>Ziel-Transform; <c>null</c> = der Cast trifft den Caster selbst.</summary>
        public Transform Target;

        /// <summary>Kopfhoehe des Ziels in Welt-Einheiten.</summary>
        public float TargetHeight;

        /// <summary>True fuer einen gerichteten Skillshot: Flug und Impact enden an <see cref="WorldTarget"/> statt an einer Einheit.</summary>
        public bool HasWorldTarget;

        /// <summary>Fester Welt-Zielpunkt eines Skillshots.</summary>
        public Vector3 WorldTarget;
    }
}
