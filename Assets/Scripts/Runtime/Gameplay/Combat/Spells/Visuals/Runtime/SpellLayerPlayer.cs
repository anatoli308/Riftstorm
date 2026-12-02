using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Ein Sprite-Layer eines Kits, wie ihn <see cref="SpellKitPlayback"/> steuert:
    /// <see cref="SpellAnimationPlayer"/> fuer <c>.sa</c>-Animationen, <see cref="PowerSheetPlayer"/>
    /// fuer FLARE-Power-Sheets.
    /// </summary>
    public abstract class SpellLayerPlayer : MonoBehaviour
    {
        /// <summary>True, wenn nichts (mehr) abgespielt wird.</summary>
        public abstract bool IsFinished { get; }

        /// <summary>True, solange der Layer ein Sprite zeigt (auch den stehengebliebenen letzten Frame).</summary>
        public abstract bool IsShowing { get; }

        /// <summary>Renderer dieses Layers.</summary>
        public abstract SpriteRenderer Renderer { get; }

        /// <summary>Stoppt die Wiedergabe und macht den Renderer leer.</summary>
        public abstract void Stop();

        /// <summary>Beendet das Wiederholen: der laufende Durchgang spielt zu Ende.</summary>
        public abstract void StopLooping();

        /// <summary>
        /// Nimmt das Wiederholen einer noch laufenden Wiedergabe wieder auf. Liefert
        /// <c>false</c>, wenn sie bereits beendet ist und neu gestartet werden muss.
        /// </summary>
        public abstract bool ResumeLooping(SpellAnimationLoop loop);

        /// <summary>Meldet eine neue Richtung auf dem Bildschirm; nur Layer mit Richtungen im Bild reagieren.</summary>
        public virtual void SetDirection(Vector2 screenDirection)
        {
        }
    }
}
