using UnityEngine;

namespace Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime
{
    /// <summary>
    /// Client-lokales Visual eines abgeschlossenen Casts: das Projektil
    /// (Travel-Kit) fliegt vom Caster zum Ziel, danach spielt das Impact-Kit am
    /// Ziel. Beide Phasen sind optional und starten genau einmal; ohne Travel
    /// beginnt der Impact sofort.
    /// </summary>
    /// <remarks>
    /// Bewusst keine eigene <c>StateMachine&lt;,&gt;</c> &#8212; die Sequenz
    /// ist linear und kurzlebig. Jede Phase ist ein <see cref="SpellKitPlayback"/>;
    /// das Objekt zerstoert sich selbst, sobald beide beendet sind. Das
    /// Casting-Kit laeuft bei Cast-Start am Caster
    /// (<see cref="SpellVisualSpawner.SpawnCasting"/>), Aura-Kits an der Einheit,
    /// die die Aura traegt (<see cref="SpellVisualSpawner.SpawnAura"/>).
    /// </remarks>
    public sealed class WorldSpellAnimation : MonoBehaviour
    {
        /// <summary>Lineare Phasen-Reihenfolge.</summary>
        public enum Phase
        {
            /// <summary>Noch nichts gespielt.</summary>
            None = 0,
            /// <summary>Projektil bewegt sich vom Caster zum Ziel.</summary>
            Travel = 2,
            /// <summary>Treffer-Animation am Ziel.</summary>
            Impact = 3,
            /// <summary>Sequenz fertig; GameObject wird zerstoert.</summary>
            Done = 4,
        }

        private const float k_TravelArrivalEpsilon = 0.05f;

        private SpellVisualRequest m_Request;
        private SpellKitPlayback m_Travel;
        private SpellKitPlayback m_Impact;

        /// <summary>Einheit, an der der Impact haftet; <c>null</c> = fester Punkt <see cref="m_TravelTo"/>.</summary>
        private Transform m_ImpactAnchor;
        private float m_ImpactHeightPx;
        private Vector3 m_TravelTo;
        private float m_TravelSpeed;
        private Phase m_Phase = Phase.None;

        /// <summary>Aktuelle Phase (fuer Debug/Tests).</summary>
        public Phase CurrentPhase => m_Phase;

        /// <summary>
        /// Startet die Visual-Sequenz. Muss direkt nach dem
        /// <see cref="GameObject.AddComponent{T}()"/> aufgerufen werden.
        /// </summary>
        public void Play(in SpellVisualRequest request)
        {
            m_Request = request;
            m_TravelSpeed = request.Kit.TravelSpeed > 0f ? request.Kit.TravelSpeed : SpellVisualResolver.DefaultTravelSpeed;
            ResolveImpactAnchor();

            if (CanTravel())
            {
                StartTravel();
            }
            else
            {
                StartImpact();
            }
        }

        void Update()
        {
            switch (m_Phase)
            {
                case Phase.Travel:
                    TickTravel();
                    break;
                case Phase.Impact:
                    TickImpact();
                    break;
            }
        }

        // ---- Setup ----------------------------------------------------

        private void ResolveImpactAnchor()
        {
            if (m_Request.HasWorldTarget)
            {
                // Ein Skillshot endet an einem Punkt; als Koerper-Hoehe dient die des Casters.
                m_ImpactAnchor = null;
                m_TravelTo = m_Request.WorldTarget;
                m_ImpactHeightPx = m_Request.SourceHeight * SpellVisualLayout.PixelsPerUnit;
                return;
            }
            bool selfTarget = m_Request.Target == null || m_Request.Target == m_Request.Source;
            m_ImpactAnchor = selfTarget ? m_Request.Source : m_Request.Target;
            m_TravelTo = m_ImpactAnchor.position;
            m_ImpactHeightPx = (selfTarget ? m_Request.SourceHeight : m_Request.TargetHeight) * SpellVisualLayout.PixelsPerUnit;
        }

        private bool CanTravel()
        {
            SpellVisualPhase travel = m_Request.Kit.Travel;
            if (travel == null || !travel.HasVisual)
            {
                return false;
            }
            return m_Request.HasWorldTarget || m_ImpactAnchor != m_Request.Source;
        }

        // ---- Travel ---------------------------------------------------

        private void StartTravel()
        {
            m_Phase = Phase.Travel;
            Vector2 direction = m_TravelTo - m_Request.Source.position;
            SpellKitPlaybackOptions options = new()
            {
                UnitHeightPx = m_Request.SourceHeight * SpellVisualLayout.PixelsPerUnit,
                Loop = SpellAnimationLoop.Whole,
                Sorting = SpellKitSorting.AboveUnits,
                PlaySound = true,
                SpawnParticles = true,
                Direction = direction,
                // Nur gerichtete Skillshots rollen ihr Sprite (Oberkante voraus) in die Flugrichtung.
                SpriteRollDegrees = m_Request.HasWorldTarget && direction.sqrMagnitude > 0.0001f
                    ? Vector2.SignedAngle(Vector2.up, direction)
                    : 0f,
            };
            m_Travel = SpellKitPlayback.Create("Travel", transform);
            m_Travel.transform.position = m_Request.Source.position;
            m_Travel.Play(m_Request.Kit.Travel, m_Request.Animations, m_Request.Particles, options);
        }

        private void TickTravel()
        {
            if (m_ImpactAnchor != null)
            {
                m_TravelTo = m_ImpactAnchor.position;
            }
            Transform projectile = m_Travel.transform;
            Vector3 current = projectile.position;
            Vector3 toTarget = m_TravelTo - current;
            float distance = toTarget.magnitude;
            float step = m_TravelSpeed * Time.deltaTime;

            if (distance <= step + k_TravelArrivalEpsilon)
            {
                projectile.position = m_TravelTo;
                m_Travel.Stop(hideSprites: true);
                StartImpact();
                return;
            }
            projectile.position = current + toTarget / distance * step;
            m_Travel.SetDirection(toTarget);
        }

        // ---- Impact ---------------------------------------------------

        private void StartImpact()
        {
            m_Phase = Phase.Impact;
            SpellVisualPhase impact = m_Request.Kit.Impact;
            if (impact == null || !impact.HasAny)
            {
                return;
            }
            SpellKitPlaybackOptions options = new()
            {
                UnitHeightPx = m_ImpactHeightPx,
                Loop = SpellAnimationLoop.Once,
                Sorting = SpellKitSorting.AboveUnits,
                PlaySound = true,
                SpawnParticles = true,
            };
            m_Impact = SpellKitPlayback.Create("Impact", transform);
            m_Impact.transform.position = ImpactPosition();
            m_Impact.Play(impact, m_Request.Animations, m_Request.Particles, options);
        }

        private void TickImpact()
        {
            bool impactDone = m_Impact == null || m_Impact.IsFinished;
            bool travelDone = m_Travel == null || m_Travel.IsFinished;
            if (impactDone && travelDone)
            {
                m_Phase = Phase.Done;
                Destroy(gameObject);
                return;
            }
            if (!impactDone)
            {
                m_Impact.transform.position = ImpactPosition();
            }
        }

        private Vector3 ImpactPosition()
        {
            return m_ImpactAnchor != null ? m_ImpactAnchor.position : m_TravelTo;
        }
    }
}
