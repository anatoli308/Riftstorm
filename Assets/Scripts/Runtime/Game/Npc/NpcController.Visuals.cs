using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Player;
using Riftstorm.Game.Spells;
using Riftstorm.Game.Spells.Projectiles;
using Riftstorm.Game.Sprites;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Combat.Spells.Visuals;
using Riftstorm.Gameplay.Combat.Spells.Visuals.Runtime;
using Riftstorm.Management.SoundManagement;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
    public sealed partial class NpcController
    {
        // -------------------------------------------------------------------
        // Remote-Tick
        // -------------------------------------------------------------------

        // Ab dieser Distanz (Welt-Units) springt ein Remote-NPC zur Server-Position.
        private const float k_RemoteSnapDistance = 3f;
        // Karenz, bevor eine Cast-Anzeige ohne Ende-Nachricht lokal ablaeuft.
        private const float k_LocalCastTimeoutGraceSec = 0.5f;

        private void TickRemoteClient(float dt)
        {
            Vector3 target = m_ServerPosition.Value;
            Vector3 current = transform.position;
            // Respawn und Teleport sind Spruenge, kein Weg: nicht quer ueber die Karte gleiten.
            if (((Vector2)(target - current)).sqrMagnitude > k_RemoteSnapDistance * k_RemoteSnapDistance)
            {
                transform.position = target;
                m_SmoothVelocity = Vector3.zero;
                return;
            }
            transform.position = Vector3.SmoothDamp(
                current,
                target,
                ref m_SmoothVelocity,
                m_RemoteSmoothTime);
        }

        /// <summary>
        /// Lokale Anzeige auf jedem Peer: laesst den Leichnam nach seiner Zeit verschwinden und
        /// beendet eine Cast-Anzeige, deren Ende-Nachricht ausblieb (NPC wurde mitten im Cast
        /// ausgeblendet).
        /// </summary>
        private void TickLocalPresentation()
        {
            m_Corpse?.Tick(Time.time);
            if (m_LocalCastActive
                && Time.unscaledTime >= m_LocalCastStartUnscaled + m_LocalCastDurationSeconds + k_LocalCastTimeoutGraceSec)
            {
                EndLocalCast();
            }
        }

        // -------------------------------------------------------------------
        // Visuals (alle Peers)
        // -------------------------------------------------------------------

        private void UpdateVisuals()
        {
            if (m_Character == null)
            {
                return;
            }

            if (m_Visuals != null && m_Visuals.IsBusy)
            {
                return;
            }
            if (m_ServerDead)
            {
                return;
            }

            // Direction + Moving werden vom Server replizert. Jeder Peer rendert
            // damit dieselbe Octanten-Wahl — kein Octanten-Flackern durch lokales
            // SmoothDamp-Jitter mehr.
            int dir = m_ServerDirection.Value & 7;
            string anim = m_ServerMoving.Value ? m_AnimRun : m_AnimStance;
            m_Character.SetDirection(dir);
            m_Character.Play(anim);
        }

        /// <summary>
        /// Server-only. Pusht die FLARE-Direction in die NetworkVariable, aber nur,
        /// wenn der Winkel die aktuelle Octanten-Mitte um mehr als 22.5° +
        /// <see cref="m_DirectionHysteresisDeg"/> verlaesst. So flippt die Richtung
        /// nicht bei jedem Wackler an der Octanten-Grenze.
        /// </summary>
        private void UpdateServerDirection(Vector3 facingVec)
        {
            facingVec.z = 0f;
            // <2cm Vektor ⇒ Rauschen, Richtung behalten.
            if (facingVec.sqrMagnitude < 0.0004f)
            {
                return;
            }

            int rawDir = ComputeFlareDirection(facingVec);
            byte currentDir = m_ServerDirection.Value;
            if (rawDir == currentDir)
            {
                return;
            }

            // Hysterese: Octanten-Wechsel nur, wenn der Winkel mindestens
            // (22.5° + Hysterese) ueber die Mitte des aktuellen Octanten hinaus
            // gewandert ist. Octanten-Mitte = ((dir - 4) * 45°), Inverse von
            // ComputeFlareDirection.
            float angleDeg = Mathf.Atan2(-facingVec.y, facingVec.x) * Mathf.Rad2Deg;
            float currentCenterDeg = (currentDir - 4) * 45f;
            float deviation = Mathf.Abs(Mathf.DeltaAngle(angleDeg, currentCenterDeg));
            if (deviation < 22.5f + m_DirectionHysteresisDeg)
            {
                return;
            }

            m_ServerDirection.Value = (byte)rawDir;
        }

        /// <summary>
        /// Bildet einen XY-Bewegungsvektor auf FLARE's 8-Octant-Direction-Index ab
        /// (0=W, 1=SW, 2=S, 3=SE, 4=E, 5=NE, 6=N, 7=NW). Y wird invertiert, weil
        /// FLARE's Y-Achse nach unten waechst (Sued = -Y in Unity).
        /// Achtung: dieser Enum-Wert ist Riftstorm-spezifisch und unterscheidet
        /// sich vom source-server-Enum (S=0..SE=7). Atlas-Layout ist hier
        /// massgebend, NICHT die source-Reihenfolge.
        /// </summary>
        private static int ComputeFlareDirection(Vector3 diff)
        {
            float angleDeg = Mathf.Atan2(-diff.y, diff.x) * Mathf.Rad2Deg;
            int octant = Mathf.RoundToInt(angleDeg / 45f);
            return (octant + 4) & 7;
        }

        // -------------------------------------------------------------------
        // ClientRpcs
        // -------------------------------------------------------------------

        [ClientRpc]
        private void PlaySwingClientRpc(FixedString32Bytes animationName)
        {
            if (m_Visuals == null)
            {
                return;
            }
            if (animationName.Length > 0)
            {
                m_Visuals.PlaySwing(animationName.ToString());
            }
            else
            {
                m_Visuals.PlaySwing();
            }
            TryPlayNpcSound("attack");
        }

        [ClientRpc]
        private void PlayCastClientRpc(int spellEntry)
        {
            if (m_Visuals != null)
            {
                // Schuss und Wurf zeigen die Waffen-Animation, alles andere die Cast-Pose.
                SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);
                if (spell != null && SpellMechanicRules.IsAutoAttack(spell))
                {
                    m_Visuals.PlayShootOrSwing();
                    TryPlayNpcSound("attack");
                }
                else
                {
                    m_Visuals.PlayCast();
                }
            }
            // Caster-Particles, Casting-Kit-Sprites + Caster-Sound bei Cast-START auf
            // allen Peers (analog Combat.PlayerCombat.BeginCastClientRpc).
            TryTriggerCasterParticles(spellEntry);
            TryTriggerCasterSprites(spellEntry);
            TryTriggerCasterSound(spellEntry);
        }

        /// <summary>
        /// Client-seitiges Rendern des Spell-Visuals (Travel/Impact/Ground)
        /// fuer einen NPC-Cast. Spiegelt
        /// <c>Combat.PlayerCombat.PlaySpellCastClientRpc</c>: resolved Visual-Kit
        /// + Anim-Katalog, leitet die Travel-Speed aus der Spell-Geschwindigkeit
        /// ab und spawnt &#252;ber <see cref="SpellVisualSpawner"/> entweder ein
        /// gerichtetes Skillshot-Visual (<paramref name="hasGroundPoint"/>) oder
        /// ein ziel-gebundenes Visual. Die Caster-Cast-Pose/-Particles laufen
        /// bereits in <see cref="PlayCastClientRpc"/> bei Cast-START.
        /// </summary>
        [ClientRpc]
        private void PlaySpellVisualClientRpc(int spellEntry, ulong sourceNetId, ulong targetNetId, Vector3 groundPoint, bool hasGroundPoint, int groundDurationMs)
        {
            m_VisualKitMappingLoader ??= ServiceLocator.Get<SpellVisualKitMappingCatalogLoader>();
            m_VisualKitDefinitionLoader ??= ServiceLocator.Get<SpellVisualKitDefinitionCatalogLoader>();
            m_AnimationCatalogLoader ??= ServiceLocator.Get<SpellAnimationCatalogLoader>();
            m_ParticleCatalogLoader ??= ServiceLocator.Get<ParticleSystemCatalogLoader>();

            SpellVisualKitMappingCatalog mappings = m_VisualKitMappingLoader?.GetCached();
            SpellVisualKitDefinitionCatalog defs = m_VisualKitDefinitionLoader?.GetCached();
            SpellAnimationCatalog anims = m_AnimationCatalogLoader?.GetCached();
            if (mappings == null || defs == null || anims == null)
            {
                return;
            }

            Transform sourceTransform = ResolveNetworkTransform(sourceNetId);
            if (sourceTransform == null)
            {
                return;
            }

            SpellVisualDefinition kit = SpellVisualResolver.Resolve(spellEntry, mappings, defs);
            if (kit == null)
            {
                return;
            }

            // Travel-Speed aus der Spell-Geschwindigkeit ableiten (Source-Pixel/
            // Frame -> m/s), damit Client-Travel und Server-Projektil zeitlich
            // konsistent laufen. Fallback auf die Resolver-Konstante.
            SpellTemplate castSpell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);
            if (castSpell != null && castSpell.Speed > 0f)
            {
                float travelMps = SpellUtils.ProjectileSpeedToMps(castSpell.Speed);
                if (travelMps > 0f) { kit.TravelSpeed = travelMps; }
            }

            ParticleSystemCatalog particles = m_ParticleCatalogLoader?.GetCached();

            // Ziel-Id 0 (oder der NPC selbst) heisst Self-Cast: der Impact spielt am NPC.
            bool selfCast = targetNetId == 0UL || targetNetId == sourceNetId;
            Transform targetTransform = selfCast ? null : ResolveNetworkTransform(targetNetId);

            bool skillshot = castSpell != null && castSpell.IsSkillshot && hasGroundPoint;
            // Ein Ziel, das dieser Client nicht kennt, bekommt kein Visual statt eines am NPC.
            if (skillshot || selfCast || targetTransform != null)
            {
                SpellVisualRequest request = new()
                {
                    Kit = kit,
                    Animations = anims,
                    Particles = particles,
                    Source = sourceTransform,
                    SourceHeight = UnitNameTag.ResolveHeadHeight(sourceTransform),
                    Target = targetTransform,
                    TargetHeight = UnitNameTag.ResolveHeadHeight(targetTransform),
                    HasWorldTarget = skillshot,
                    WorldTarget = groundPoint,
                };
                SpellVisualSpawner.Spawn(request);
            }

            // Ohne Cast-Destination liegt das Boden-Kit zu Fuessen des NPC (Flaechen-Spells um den Caster).
            if ((castSpell == null || !castSpell.IsSkillshot) && kit.Ground.HasAny)
            {
                float lifetime = hasGroundPoint && groundDurationMs > 0 ? groundDurationMs * 0.001f : 0f;
                Vector3 groundPosition = hasGroundPoint ? groundPoint : sourceTransform.position;
                SpellVisualSpawner.SpawnGround(kit.Ground, anims, groundPosition, lifetime, particles);
            }
        }

        /// <summary>
        /// Loest auf diesem Client das Caster-Partikelsystem des Spells aus.
        /// Resolved <c>spellEntry</c> &#8594; <see cref="SpellVisualKitMapping.CastingKit"/>
        /// &#8594; <see cref="SpellVisualKitDefinition.Psystem"/> &#8594;
        /// <see cref="ParticleSystemCatalog"/> und spawnt das System ueber
        /// <see cref="CasterParticleSpawner"/> am NPC. Stilles No-Op, falls
        /// Mapping/Kit/PSystem-Name fehlt. Spiegelt
        /// <c>Combat.PlayerCombat.TryTriggerCasterParticles</c>.
        /// </summary>
        private void TryTriggerCasterParticles(int spellEntry)
        {
            m_VisualKitMappingLoader ??= ServiceLocator.Get<SpellVisualKitMappingCatalogLoader>();
            m_VisualKitDefinitionLoader ??= ServiceLocator.Get<SpellVisualKitDefinitionCatalogLoader>();
            m_ParticleCatalogLoader ??= ServiceLocator.Get<ParticleSystemCatalogLoader>();

            SpellVisualKitMappingCatalog mappings = m_VisualKitMappingLoader?.GetCached();
            SpellVisualKitDefinitionCatalog defs = m_VisualKitDefinitionLoader?.GetCached();
            ParticleSystemCatalog particles = m_ParticleCatalogLoader?.GetCached();
            if (particles == null
                || !SpellVisualResolver.TryGetCastingKit(spellEntry, mappings, defs, out SpellVisualKitDefinition kit)
                || !particles.TryGet(kit.Psystem, out ParticleSystemDefinition def)
                || def == null)
            {
                return;
            }
            if (m_ActiveCasterParticles != null)
            {
                CasterParticleSpawner.Stop(m_ActiveCasterParticles);
                m_ActiveCasterParticles = null;
            }
            float heightPx = UnitNameTag.ResolveHeadHeight(this) * SpellVisualLayout.PixelsPerUnit;
            Vector2 offset = SpellVisualLayout.ParticleOffset(kit.PsystemX, kit.PsystemY, heightPx);
            m_ActiveCasterParticles = CasterParticleSpawner.Spawn(def, transform, offset);
        }

        /// <summary>
        /// Spielt auf diesem Client die Sprite-Layer des Casting-Kits einmalig am NPC.
        /// Spiegelt <c>Combat.PlayerCombat.TryTriggerCasterSprites</c>.
        /// </summary>
        private void TryTriggerCasterSprites(int spellEntry)
        {
            m_VisualKitMappingLoader ??= ServiceLocator.Get<SpellVisualKitMappingCatalogLoader>();
            m_VisualKitDefinitionLoader ??= ServiceLocator.Get<SpellVisualKitDefinitionCatalogLoader>();
            m_AnimationCatalogLoader ??= ServiceLocator.Get<SpellAnimationCatalogLoader>();

            SpellVisualKitMappingCatalog mappings = m_VisualKitMappingLoader?.GetCached();
            SpellVisualKitDefinitionCatalog defs = m_VisualKitDefinitionLoader?.GetCached();
            if (!SpellVisualResolver.TryGetCastingKit(spellEntry, mappings, defs, out SpellVisualKitDefinition kit))
            {
                return;
            }
            SpellVisualSpawner.SpawnCasting(
                SpellVisualResolver.ResolvePhase(kit.Id, defs),
                transform,
                UnitNameTag.ResolveHeadHeight(this),
                m_AnimationCatalogLoader?.GetCached(),
                FacingDirection);
        }

        /// <summary>
        /// Loest auf diesem Client den Caster-Sound des Spells aus. Resolved
        /// <c>spellEntry</c> &#8594; <see cref="SpellVisualKitMapping.CastingKit"/>
        /// &#8594; <see cref="SpellVisualKitDefinition.Sound"/> &#8594;
        /// <see cref="SoundManager.PlayAtPoint"/> und spielt einen 3D-One-Shot am NPC.
        /// Stilles No-Op falls Mapping/Kit/Sound-Name fehlt. Spiegelt
        /// <c>Combat.PlayerCombat.TryTriggerCasterSound</c>.
        /// </summary>
        private void TryTriggerCasterSound(int spellEntry)
        {
            m_VisualKitMappingLoader ??= ServiceLocator.Get<SpellVisualKitMappingCatalogLoader>();
            m_VisualKitDefinitionLoader ??= ServiceLocator.Get<SpellVisualKitDefinitionCatalogLoader>();
            m_SoundManager ??= ServiceLocator.Get<SoundManager>();

            SpellVisualKitMappingCatalog mappings = m_VisualKitMappingLoader?.GetCached();
            SpellVisualKitDefinitionCatalog defs = m_VisualKitDefinitionLoader?.GetCached();
            if (m_SoundManager == null
                || !SpellVisualResolver.TryGetCastingKit(spellEntry, mappings, defs, out SpellVisualKitDefinition kit)
                || string.IsNullOrEmpty(kit.Sound))
            {
                return;
            }
            m_SoundManager.PlayAtPoint(kit.Sound, transform.position);
        }

        /// <summary>
        /// Loest eine gespawnte <see cref="NetworkObject"/>-Id zu ihrem Transform
        /// auf, oder <c>null</c> wenn es auf diesem Client nicht (mehr) existiert.
        /// </summary>
        private Transform ResolveNetworkTransform(ulong netId)
        {
            if (netId == 0UL || NetworkManager == null || NetworkManager.SpawnManager == null)
            {
                return null;
            }
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(netId, out NetworkObject no) || no == null)
            {
                return null;
            }
            return no.transform;
        }

        /// <summary>
        /// Startet die Overhead-Cast-Bar auf allen Clients (inkl. Host) f&#252;r
        /// einen Cast-Time-Spell. Der Fortschritt wird client-seitig lokal aus
        /// der &#252;bergebenen Dauer interpoliert &#8212; es flie&#223;t kein
        /// laufender Netzwerk-Traffic.
        /// </summary>
        /// <param name="spellId">Katalog-ID des gecasteten Spells.</param>
        /// <param name="durationSeconds">Gesamte Cast-Zeit in Sekunden.</param>
        [ClientRpc]
        private void ShowCastBarClientRpc(int spellId, float durationSeconds)
        {
            m_LocalCastActive = true;
            m_LocalCastSpellId = spellId;
            m_LocalCastStartUnscaled = Time.unscaledTime;
            m_LocalCastDurationSeconds = Mathf.Max(0.01f, durationSeconds);
            EnsureCastBarView().Begin(spellId, durationSeconds);
            LocalCastStarted?.Invoke(spellId, m_LocalCastDurationSeconds);
        }

        /// <summary>
        /// Blendet die Overhead-Cast-Bar auf allen Clients aus (Abschluss,
        /// Abbruch oder Interrupt).
        /// </summary>
        [ClientRpc]
        private void HideCastBarClientRpc()
        {
            EndLocalCast();
        }

        /// <summary>Beendet die lokale Cast-Anzeige dieses Peers; ohne laufende Anzeige ein No-Op.</summary>
        private void EndLocalCast()
        {
            // Endlose Caster-PSystems (lifetime = -1) beim Cast-Ende stoppen,
            // damit sie nicht bis zum 8s-Cap weiterglitzern.
            if (m_ActiveCasterParticles != null)
            {
                CasterParticleSpawner.Stop(m_ActiveCasterParticles);
                m_ActiveCasterParticles = null;
            }
            if (!m_LocalCastActive)
            {
                return;
            }
            m_LocalCastActive = false;
            m_LocalCastSpellId = 0;
            if (m_CastBarView != null)
            {
                m_CastBarView.End();
            }
            LocalCastEnded?.Invoke();
        }

        /// <summary>
        /// Liefert die client-seitige <see cref="NpcCastBarView"/> und erg&#228;nzt
        /// sie bei Bedarf zur Laufzeit (kein Prefab-Eintrag n&#246;tig).
        /// </summary>
        private NpcCastBarView EnsureCastBarView()
        {
            if (m_CastBarView == null)
            {
                m_CastBarView = gameObject.GetComponent<NpcCastBarView>();
                if (m_CastBarView == null)
                {
                    m_CastBarView = gameObject.AddComponent<NpcCastBarView>();
                }
            }
            return m_CastBarView;
        }

        [ClientRpc]
        private void PlayDieClientRpc()
        {
            if (m_Visuals != null)
            {
                m_Visuals.PlayDie();
            }
            // Laufende Caster-Particles beim Tod sauber stoppen.
            if (m_ActiveCasterParticles != null)
            {
                CasterParticleSpawner.Stop(m_ActiveCasterParticles);
                m_ActiveCasterParticles = null;
            }
            TryPlayNpcSound("die");
        }

        [ClientRpc]
        private void PlayAggroClientRpc()
        {
            TryPlayNpcSound("aggro");
        }

        [ClientRpc]
        private void SyncLocalThreatClientRpc(int threatValue, ClientRpcParams _ = default)
        {
            if (m_LocalObservedThreat == threatValue)
            {
                return;
            }

            m_LocalObservedThreat = threatValue;
            try
            {
                LocalObservedThreatChanged?.Invoke(threatValue);
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex, this);
            }
        }

        [ClientRpc]
        private void PlayRespawnClientRpc()
        {
            if (m_Visuals != null)
            {
                m_Visuals.ResetForRespawn();
            }
        }

        // -------------------------------------------------------------------
        // Hit-Reaktion
        // -------------------------------------------------------------------

        private void HandleClientDamageReceived(int amount, HitResult result)
        {
            if (m_Visuals == null)
            {
                return;
            }
            if (result == HitResult.Miss || result == HitResult.Dodge)
            {
                return;
            }
            m_Visuals.PlayHit();
            TryPlayNpcSound("damage");
        }

        /// <summary>
        /// Spielt – falls vorhanden – einen zufaelligen Combat-Sound fuer das
        /// gebundene Model (<see cref="m_ModelName"/>) und das uebergebene
        /// <paramref name="evt"/> (attack/damage/die/aggro) raeumlich an der
        /// NPC-Position ab. Stiller No-op, wenn kein Model gebunden ist, der
        /// <see cref="SoundManager"/> fehlt, kein Eintrag existiert oder der
        /// Clip nicht geladen werden kann. Client-seitige Presentation – wird
        /// ausschliesslich aus ClientRpcs / Client-Hooks gerufen.
        /// </summary>
        /// <param name="evt">Event-Schluessel aus <c>_sounds.json</c>.</param>
        private void TryPlayNpcSound(string evt)
        {
            if (string.IsNullOrEmpty(m_ModelName))
            {
                return;
            }
            if (!NpcSoundCatalogLoader.TryGetRandomSound(m_ModelName, evt, out string soundFile))
            {
                return;
            }

            m_SoundManager ??= ServiceLocator.Get<SoundManager>();
            if (m_SoundManager == null)
            {
                return;
            }

            m_SoundManager.PlayAtPoint(soundFile, transform.position);
        }
    }
}
