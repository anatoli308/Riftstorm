using System.Collections.Generic;
using System.Threading.Tasks;
using Riftstorm.Core.Characters;
using Riftstorm.Core.Content;
using Riftstorm.Game.CameraRig;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Input;
using Riftstorm.Game.Items;
using Riftstorm.Game.Movement;
using Riftstorm.Game.Parallax;
using Riftstorm.Game.Persistence;
using Riftstorm.Game.Player;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Sprites;
using Riftstorm.Gameplay.Combat;
using Riftstorm.Gameplay.Progression;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Bootstrap
{
    /// <summary>
    /// Baut die FLARE-Visuals als Child-Hierarchie unter dem
    /// <c>PlayerCharacter</c>-NetworkObject auf und verdrahtet sie mit dem
    /// <see cref="PlayerMovement"/>, das selbst direkt am Prefab-Root sitzt.
    /// Geschlecht und Kopf kommen aus <see cref="PlayerIdentity"/>, die Ordner und
    /// Kopf-Atlanten aus <see cref="CharacterAppearance"/>. Auf dem Server startet der
    /// frisch gespawnte Spieler ausserdem seinen Charakter: aus dem fuer seinen Client hinterlegten
    /// Snapshot (<see cref="PendingCharacterSnapshots"/>), sonst als frischer Level-1-Charakter mit
    /// Startausruestung (<see cref="CharacterStartFlow"/>).
    /// Auf einem reinen Dedicated Server werden weder Sprites noch Kamera erzeugt,
    /// auf Remote-Clients zwar Sprites (damit man andere Spieler sieht), aber
    /// keine Kamera. Nur der Owner-Client bekommt die Topdown-Kamera angehängt.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GamePlayerBootstrap : NetworkBehaviour
    {
        private const string VisualsRootName = "Visuals";

        [Header("FLARE Atlas")]
        [Tooltip("Body-Layer unter dem Kopf, von unten nach oben. Kopf und Ordner kommen aus der Charakterwahl.")]
        [SerializeField] private string[] m_LayerAtlases = { "default_legs", "default_feet", "default_chest", "default_hands" };
        [SerializeField] private string m_InitialAnimation = "stance";

        [Header("Welt")]
        [SerializeField] private bool m_AutoCreateCamera = true;

        private PlayerIdentity m_Identity;
        private GameObject m_VisualsRoot;
        private int m_BuildVersion;
        private bool m_ShowsVisuals;

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                Riftstorm.Game.World.WorldMaps maps = FindFirstObjectByType<Riftstorm.Game.World.WorldMaps>();
                if (maps != null && maps.StartMap != null) { transform.position = maps.StartMap.GetSpawnPosition(OwnerClientId); }
            }
        }

        /// <summary>
        /// Laeuft, nachdem alle NetworkBehaviours des Spielers gespawnt sind: erst dann stehen
        /// Name, Geschlecht und Kopf auf jedem Peer fest (auch auf einem Host).
        /// </summary>
        protected override void OnNetworkPostSpawn()
        {
            TryGetComponent(out m_Identity);
            if (IsServer)
            {
                PendingCharacterSnapshots.TryTake(OwnerClientId, out CharacterSnapshot snapshot);
                CharacterStartFlow.ServerStart(gameObject, m_Identity != null ? m_Identity.ServerCharacter : CharacterChoice.Default, snapshot,
                    ServerAccountHost.AccessLevelOf(OwnerClientId));
            }

            // Auf einem Dedicated Server haben wir keinen Renderer — Sprites/Kamera
            // wären reine Verschwendung. Pure-Server-Branch früh verlassen.
            if (NetworkManager.Singleton != null
                && NetworkManager.Singleton.IsServer
                && !NetworkManager.Singleton.IsClient)
            {
                return;
            }

            if (IsOwner)
            {
                LoadOwnerActionBar();
            }

            m_ShowsVisuals = true;
            if (m_Identity != null)
            {
                m_Identity.AppearanceChanged += RebuildVisuals;
            }
            _ = BuildVisualsAsync(m_BuildVersion);
        }

        /// <summary>Server: meldet den Spieler ab, solange alle seine Komponenten ihren Stand noch halten.</summary>
        public override void OnNetworkPreDespawn()
        {
            if (IsServer)
            {
                CharacterStartFlow.ServerNotifyLeaving(gameObject);
            }
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            if (m_ShowsVisuals && m_Identity != null)
            {
                m_Identity.AppearanceChanged -= RebuildVisuals;
            }
            m_ShowsVisuals = false;
            m_BuildVersion++;
        }

        /// <summary>Belegung des eigenen Charakters: gespeichert je Name, sonst die Start-Leiste eines neuen Charakters.</summary>
        private void LoadOwnerActionBar()
        {
            if (!TryGetComponent(out PlayerSpellInput spellInput))
            {
                return;
            }
            int[] startingBar = StartingActionBar.Build(CharacterStart.Current, ProgressionRules.Current.AlwaysKnownSpells,
                PlayerInputController.SpellSlotCount);
            string characterName = m_Identity != null ? m_Identity.DisplayName : string.Empty;
            spellInput.LoadCharacterLoadout(characterName, startingBar);
        }

        /// <summary>Geschlecht oder Kopf kamen nach dem Aufbau an: Koerper neu aufbauen.</summary>
        private void RebuildVisuals()
        {
            m_BuildVersion++;
            if (m_VisualsRoot != null)
            {
                Destroy(m_VisualsRoot);
                m_VisualsRoot = null;
            }
            _ = BuildVisualsAsync(m_BuildVersion);
        }

        private async Task BuildVisualsAsync(int version)
        {
            GenderOption gender = CharacterAppearance.Current.GenderOrFirst(m_Identity != null ? m_Identity.Gender : 0);
            string headAtlas = gender.HeadOrFirst(m_Identity != null ? m_Identity.Head : 0).Atlas;
            FlareAtlasLoader loader = BuildLoader(gender);

            // Equipment-Kataloge sicherstellen (idempotent — cache-first): die Equip-Visuals
            // loesen ihre Atlanten darueber auf.
            await EnsureCatalogAsync<WeaponCatalogLoader, WeaponCatalog>(l => l.LoadAsync());
            await EnsureCatalogAsync<OffhandCatalogLoader, OffhandCatalog>(l => l.LoadAsync());

            // Body-Layer (Beine, Schuhe, Rumpf, Haende) in Inspector-Reihenfolge, der Kopf
            // zuoberst. Sorting-Order entspricht dem Body-Index.
            List<string> bodyAtlasIds = new(m_LayerAtlases.Length + 1);
            for (int i = 0; i < m_LayerAtlases.Length; i++)
            {
                if (!string.IsNullOrEmpty(m_LayerAtlases[i]))
                {
                    bodyAtlasIds.Add(m_LayerAtlases[i]);
                }
            }
            bodyAtlasIds.Add(headAtlas);

            FlareAtlas[] bodyAtlases = new FlareAtlas[bodyAtlasIds.Count];
            for (int i = 0; i < bodyAtlases.Length; i++)
            {
                bodyAtlases[i] = await loader.LoadAsync(bodyAtlasIds[i]);
            }
            if (this == null || !m_ShowsVisuals || version != m_BuildVersion)
            {
                return;
            }

            // Visuals direkt unter dem NetworkObject-Root erzeugen, damit die
            // server-authoritative Transform-Bewegung sie automatisch mitnimmt.
            GameObject visualsRoot = new(VisualsRootName);
            m_VisualsRoot = visualsRoot;
            visualsRoot.transform.SetParent(transform, false);
            visualsRoot.AddComponent<UnityEngine.Rendering.SortingGroup>();
            FlareCharacter character = visualsRoot.AddComponent<FlareCharacter>();

            for (int i = 0; i < bodyAtlases.Length; i++)
            {
                FlareLayerAnimator layer = CreateLayer(visualsRoot.transform, bodyAtlasIds[i], i);
                layer.SetAtlas(bodyAtlases[i]);
                character.RegisterLayer(layer);
            }

            // Equipment-Schichten als feste, namensbasierte Slots ueber den Body-
            // Layern. Atlas ist initial leer und wird gleich von
            // PlayerEquipmentVisuals.Bind aus den PlayerCombat-NetVars befuellt.
            int mainHandOrder = bodyAtlasIds.Count;
            int offHandOrder = bodyAtlasIds.Count + 1;
            int rangedOrder = bodyAtlasIds.Count + 2;
            character.RegisterLayer(CreateLayer(visualsRoot.transform, PlayerEquipmentVisuals.MainHandLayerName, mainHandOrder));
            character.RegisterLayer(CreateLayer(visualsRoot.transform, PlayerEquipmentVisuals.OffHandLayerName, offHandOrder));
            // Ranged-Schicht (Bow/Crossbow/Gun) liegt ueber MainHand+OffHand, ist
            // initial leer und wird von PlayerEquipmentVisuals.ShowRangedForCast
            // waehrend eines Schuss-Casts mit dem Bogen-Atlas befuellt. Muss
            // hier registriert werden, weil FlareCharacter.SetLayerAtlas eine
            // bereits registrierte Schicht mit passendem GameObject-Namen
            // braucht; ohne Registration bleibt der Bogen unsichtbar.
            character.RegisterLayer(CreateLayer(visualsRoot.transform, PlayerEquipmentVisuals.RangedLayerName, rangedOrder));

            character.Play(m_InitialAnimation, true);
            // Kanonische Sued-Blickrichtung (Topdown-Default); zentrale Konvertierung nach FLARE.
            character.SetDirection(UnitDirectionUtil.ToFlareIndex(UnitDirection.South));

            BindVisuals(character, loader, bodyAtlasIds);

            // Kamera nur für den lokalen Spieler. Remote-Clients sollen den Owner nicht hijacken.
            if (m_AutoCreateCamera && IsOwner)
            {
                EnsureCamera(transform);
            }

            // HoverHighlight liegt auf JEDEM Spieler (auch Remotes), weil jeder Client jeden
            // anderen anhovern können muss. Auto-add hier, damit das Prefab nicht händisch
            // gepflegt werden muss. RefreshRenderers() ist Pflicht — der HoverHighlight-Awake
            // hat vor dem Aufbau gefeuert, da gab es die SpriteRenderer noch nicht.
            if (!TryGetComponent<HoverHighlight>(out var hover))
            {
                hover = gameObject.AddComponent<HoverHighlight>();
            }
            hover.RefreshRenderers();

            // AttackRangeIndicator nur für den Owner — Remotes sehen den eigenen Range-Kreis
            // sowieso nicht und müssen ihn auch nicht togglen können.
            if (IsOwner && GetComponent<AttackRangeIndicator>() == null)
            {
                gameObject.AddComponent<AttackRangeIndicator>();
            }
        }

        /// <summary>
        /// Verdrahtet Movement, Combat-Visuals sowie Waffen- und Ruestungs-Layer mit dem neuen
        /// Charakter. Alle Bind-Methoden haengen bei einem erneuten Aufbau sauber um.
        /// </summary>
        private void BindVisuals(FlareCharacter character, FlareAtlasLoader loader, List<string> bodyAtlasIds)
        {
            // PlayerMovement liegt direkt am Root (NetworkBehaviour-Host). Visuals injizieren.
            if (TryGetComponent<PlayerMovement>(out var movement))
            {
                movement.BindVisuals(character);
            }
            else
            {
                Debug.LogError("[GamePlayerBootstrap] Kein PlayerMovement am Root gefunden — bitte am PlayerCharacter-Prefab hinzufügen.", this);
            }

            // Combat-Visuals (lokal pro Client) + autoritativer Combat-State (NetworkBehaviour)
            // sind beide am Root. Beide Komponenten MÜSSEN auf dem PlayerCharacter-Prefab liegen, weil
            // NetworkBehaviours nicht zur Laufzeit nach OnNetworkSpawn hinzugefügt werden können.
            if (TryGetComponent<PlayerCombatVisuals>(out var combatVisuals))
            {
                combatVisuals.BindCharacter(character);
            }
            else
            {
                Debug.LogWarning("[GamePlayerBootstrap] PlayerCombatVisuals nicht am Root — Combat-Animationen werden nicht abgespielt.", this);
            }

            if (!TryGetComponent<PlayerCombat>(out var combat))
            {
                Debug.LogWarning("[GamePlayerBootstrap] PlayerCombat nicht am Root — Attack-Input wird ignoriert.", this);
                return;
            }
            if (combatVisuals != null)
            {
                combat.BindVisuals(combatVisuals);
            }
            if (TryGetComponent<PlayerInputController>(out var input))
            {
                combat.BindInput(input);
            }

            // Equip-Visuals-Bruecke: lauscht auf PlayerCombat.WeaponChanged /
            // OffhandChanged und tauscht die FLARE-Atlanten der MainHand-/
            // OffHand-Schichten; Bind versorgt sie sofort mit dem aktuellen NetVar-Stand.
            if (!TryGetComponent<PlayerEquipmentVisuals>(out var equipVisuals))
            {
                equipVisuals = gameObject.AddComponent<PlayerEquipmentVisuals>();
            }
            equipVisuals.Bind(character, loader, combat);

            // Ruestung auf den Body-Layern: gleicher Loader, also der Ordner des Geschlechts.
            if (TryGetComponent(out PlayerEquipment equipment))
            {
                if (!TryGetComponent<PlayerArmorVisuals>(out var armorVisuals))
                {
                    armorVisuals = gameObject.AddComponent<PlayerArmorVisuals>();
                }
                armorVisuals.Bind(character, loader, equipment, bodyAtlasIds);
            }
        }

        /// <summary>
        /// Holt einen Catalog-Loader aus dem ServiceLocator und stellt sicher,
        /// dass die JSON geladen ist. Liefert <c>null</c>, wenn der Loader fehlt
        /// (z. B. in fruehen Editor-Playmodes ohne ApplicationEntryPoint).
        /// </summary>
        private static async Task<TCatalog> EnsureCatalogAsync<TLoader, TCatalog>(System.Func<TLoader, Task<TCatalog>> load)
            where TLoader : class
            where TCatalog : class
        {
            TLoader loader = ServiceLocator.Get<TLoader>();
            if (loader == null)
            {
                return null;
            }
            return await load(loader);
        }

        /// <summary>Loader fuer den Atlas-Ordner des Geschlechts; ohne Textur-Ordner liegen die PNGs neben den JSONs.</summary>
        private static FlareAtlasLoader BuildLoader(GenderOption gender)
        {
            string jsonFolder = System.IO.Path.Combine(Application.streamingAssetsPath, gender.AtlasFolder);
            if (string.IsNullOrEmpty(gender.TextureFolder))
            {
                return new FlareAtlasLoader(jsonFolder, jsonFolder);
            }
            string textureFolder = System.IO.Path.Combine(RuntimeContent.ArtParentPath, gender.TextureFolder);
            return new FlareAtlasLoader(jsonFolder, textureFolder);
        }

        private static FlareLayerAnimator CreateLayer(Transform parent, string layerName, int order)
        {
            GameObject go = new(layerName);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.identity;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            return go.AddComponent<FlareLayerAnimator>();
        }

        private static void EnsureCamera(Transform target)
        {
            Camera cam = Camera.main;
            GameObject camGo;
            if (cam == null)
            {
                camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            else
            {
                camGo = cam.gameObject;
            }
            if (!camGo.TryGetComponent<TopdownCameraFollow>(out var follow))
            {
                follow = camGo.AddComponent<TopdownCameraFollow>();
            }
            follow.SetTarget(target);
            MapParallax.Attach(cam);
        }
    }
}
