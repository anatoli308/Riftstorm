using System.IO;
using System.Threading.Tasks;
using Riftstorm.Core.Content;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Sprites;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Npc
{
[DefaultExecutionOrder(-50)]
    /// <summary>
    /// Spawnt einen datengetriebenen FLARE-NPC anhand einer
    /// <see cref="NpcTemplate.Entry"/>-ID aus
    /// <c>StreamingAssets/npc/_templates.json</c>. Sucht das passende
    /// <see cref="NpcModel"/> ueber <see cref="NpcTemplate.ModelId"/>,
    /// laedt dessen FLARE-Atlas, baut den Visuals-Tree auf und schreibt
    /// die Stats in den <see cref="UnitStats"/> am gleichen GameObject.
    /// </summary>
    /// <remarks>
    /// <b>Erwartetes Layout der Atlasse (default):</b>
    /// <list type="bullet">
    /// <item><c>StreamingAssets/{AtlasJsonSubFolder}/{model.Name}.json</c> — FLARE-Manifest, flach im npc-Ordner neben <c>_templates.json</c>.</item>
    /// <item><c>Assets/{AtlasTextureSubFolder}/&lt;image&gt;</c> — vom FLARE-JSON via <c>"image"</c> referenzierte PNG/atlas-Textur.</item>
    /// </list>
    /// <para>
    /// <b>Component-Stack (Prefab "Flare_NPC"):</b> NetworkObject + NetworkTransform +
    /// Collider + <see cref="UnitStats"/> + <see cref="NpcIdentity"/> +
    /// <see cref="NpcController"/> + <see cref="UnitCombatVisuals"/> +
    /// <see cref="FlareNpcSpawner"/> (diese Komponente).
    /// </para>
    /// <para>
    /// <b>Talker-NPCs</b> (siehe <see cref="NpcTemplate.IsPureTalker"/>): der
    /// <see cref="NpcController"/> wird deaktiviert, damit ein Vendor/QuestGiver
    /// nicht in die Combat-AI faellt. Visuals laufen weiter (Stance-Animation).
    /// </para>
    /// <para>
    /// Lebt parallel zum bestehenden <see cref="MugenNpcSpawner"/> — dieser
    /// bleibt unveraendert fuer MUGEN-Single-Atlas-Charaktere.
    /// </para>
    /// </remarks>
    [RequireComponent(typeof(NpcController))]
    public sealed class FlareNpcSpawner : MonoBehaviour
    {
        // ---- Konfiguration ---------------------------------------------

        [Header("Daten")]
        [Tooltip("npc_template.entry — Schluessel in StreamingAssets/npc/_templates.json.")]
        [SerializeField] private int m_TemplateEntry;

        [Header("Atlas-Pfade")]
        [Tooltip("Unterordner unter Application.streamingAssetsPath, in dem die FLARE-JSONs flach liegen (neben _templates.json). Pfad zur Datei: <StreamingAssets>/<Sub>/<model.Name>.json.")]
        [SerializeField] private string m_AtlasJsonSubFolder = "npc";

        [Tooltip("Unterordner mit den zugehoerigen PNG-Texturen: im Editor unter Assets/, im Build unter StreamingAssets/. Pfad zur Textur: <Sub>/<image-Feld aus JSON>.")]
        [SerializeField] private string m_AtlasTextureSubFolder = "Art/npc";

        [Header("Wiedergabe")]
        [Tooltip("Animationsname, der beim Spawn gestartet wird. FLARE-Konvention: 'stance' fuer Idle.")]
        [SerializeField] private string m_InitialAnimation = "stance";

        [Tooltip("FLARE-Richtung beim Spawn (0=W..7=NW; 2=S ist Topdown-Default).")]
        [Range(0, 7)]
        [SerializeField] private int m_InitialFlareDirection = 2;

        [Header("Rendering")]
        [Tooltip("Sorting-Order des erzeugten SpriteRenderer.")]
        [SerializeField] private int m_SortingOrder;

        [Tooltip("Lokale Euler-Rotation des Visual-Childs. (90,0,0) flacht das Sprite fuer eine Topdown-Welt auf den Boden.")]
        [SerializeField] private Vector3 m_VisualEulerAngles = Vector3.zero;

        [Header("Hitbox / Selection")]
        [Tooltip("Hit-Radius (Meter), wenn das geladene Model keine Hoehe liefert oder die Konvertierung 0 ergibt.")]
        [SerializeField] private float m_MinHitRadius = 0.4f;

        [Tooltip("Divisor zur Umrechnung von npc_models.height (FLARE-Pixel/Tile-Einheiten) in Meter. Source hat keine 1:1-Beziehung, aber Height=50 (werewolf) ⇒ ~0.4 m, Height=90 (cursed_grave) ⇒ ~0.7 m bei 128.")]
        [SerializeField] private float m_FlareHeightToMeters = 128f;

        [Header("Combat-Defaults (Meter / m/s)")]
        [Tooltip("Source NpcAI: NPC_MOVE_SPEED=100 px/s. Bei FLARE PPU=64 = 1.56 m/s. Wird in UnitStats.WalkSpeed geschrieben.")]
        [SerializeField, Min(0f)] private float m_WalkSpeed = 1.5f;

        [Tooltip("Source EVADE_SPEED_MULTIPLIER=2.0. Wird hier als RunSpeed propagiert (Evade nutzt Walk * EvadeMul).")]
        [SerializeField, Min(0f)] private float m_RunSpeed = 3.0f;

        [Tooltip("Source DEFAULT_MELEE_RANGE=3. Wird als UnitStats.AttackRange propagiert.")]
        [SerializeField, Min(0f)] private float m_AttackRange = 3f;

        // ---- Runtime ---------------------------------------------------

        private FlareCharacter m_Character;
        private NpcTemplate m_Template;
        private NpcModel m_Model;
        private bool m_BuildStarted;

        /// <summary>Geladener Character (oder <c>null</c>, solange BuildAsync laeuft).</summary>
        public FlareCharacter Character => m_Character;

        /// <summary>Aufgeloestes Template (oder <c>null</c>, wenn Entry unbekannt).</summary>
        public NpcTemplate Template => m_Template;

        /// <summary>Aufgeloestes Model (oder <c>null</c>, wenn ModelId unbekannt).</summary>
        public NpcModel Model => m_Model;

        // ---- Lifecycle -------------------------------------------------

        private void Awake()
        {
            // Template + Model synchron lesen — UnitStats muss VOR OnNetworkSpawn
            // gesetzt sein, sonst verwirft ApplyBaseStats die Daten.
            m_Template = NpcCatalogLoader.GetTemplateOrNull(m_TemplateEntry);
            if (m_Template == null)
            {
                Debug.LogError(
                    $"[FlareNpcSpawner] Unbekannte npc_template.entry={m_TemplateEntry} — Spawner ohne Daten.",
                    this);
                return;
            }

            m_Model = NpcCatalogLoader.GetModelOrNull(m_Template.ModelId);
            if (m_Model == null)
            {
                Debug.LogError(
                    $"[FlareNpcSpawner] Template entry={m_TemplateEntry} ('{m_Template.Name}') verweist auf " +
                    $"unbekannte model_id={m_Template.ModelId} — Visual wird nicht geladen.",
                    this);
            }

            ApplyStatsToUnitStats(m_Template, m_Model);
            if (m_Model != null && m_Model.Height > 0f && TryGetComponent(out Riftstorm.Game.Player.UnitNameTag nameTag))
            {
                // The model height is where the original draws the name: pixels above the feet.
                nameTag.SetHeadHeight(m_Model.Height / Riftstorm.Game.World.CellMapSpace.PixelsPerUnit);
            }

            if (TryGetComponent<NpcController>(out var controller))
            {
                // Talker-NPC (Vendor/Quest/Gossip ohne Combat-Daten) faellt nicht in
                // die Combat-AI. Visuals laufen weiter.
                if (m_Template.IsPureTalker)
                {
                    controller.enabled = false;
                }
                else
                {
                    // Bound here, not after the atlas load: a server without art must still run the AI.
                    controller.BindTemplate(m_Template);
                    controller.BindModelName(m_Model != null ? m_Model.Name : null);
                }
            }
        }

        private void Start()
        {
            TryBuildVisuals();
        }

        /// <summary>
        /// Called when the NPC's network object spawns. Covers placed NPCs that the server shows to
        /// this client only after the scene has started.
        /// </summary>
        public void NotifyNetworkSpawned()
        {
            TryBuildVisuals();
        }

        private void TryBuildVisuals()
        {
            if (m_BuildStarted || m_Template == null || m_Model == null || !ShouldBuildVisuals())
            {
                return;
            }
            m_BuildStarted = true;
            _ = BuildAsync();
        }

        /// <summary>
        /// The server and offline scenes build at once. A client builds only NPCs it has been shown,
        /// so the atlases of the rest of the map are never decoded.
        /// </summary>
        private bool ShouldBuildVisuals()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network == null || !network.IsListening || network.IsServer)
            {
                return true;
            }
            return !TryGetComponent(out NetworkObject networkObject) || networkObject.IsSpawned;
        }

        // ---- Steps -----------------------------------------------------

        private void ApplyStatsToUnitStats(NpcTemplate tpl, NpcModel model)
        {
            if (!TryGetComponent<UnitStats>(out var unitStats))
            {
                Debug.LogWarning(
                    $"[FlareNpcSpawner] Kein UnitStats am GameObject '{name}' — " +
                    "Stats aus npc_template werden NICHT angewandt. Prefab unvollstaendig?",
                    this);
                return;
            }

            // FLARE-Height liegt in Pixel/Tile-Einheiten (z. B. werewolf=50, cursed_grave=90).
            // Source nutzt sie nur fuers Sprite-Layout, hat selbst keinen Meter-Hitradius;
            // wir mappen mit einem Divisor in Meter, damit Player nicht von einem 12 m grossen
            // Wolf gehittet werden.
            float hitRadius = m_MinHitRadius;
            if (model != null && m_FlareHeightToMeters > 0f && model.Height > 0f)
            {
                hitRadius = Mathf.Max(m_MinHitRadius, model.Height / m_FlareHeightToMeters);
            }

            // npc_template-Sentinels koennen negativ sein (-1 = "DB-Default"); auf
            // safe defaults coercen, sonst verwirft UnitStats die Felder still.
            // Health = -1 ist Source-Sentinel "berechne aus Level/Rank" — siehe
            // Server/src/World/Npc.cpp::initFromTemplate (Zeile 82-89) +
            // calculateHealth (Zeile 130-147): baseHealth = 50 + level*10,
            // x3 fuer Elite, x10 fuer Boss.
            int level = ResolveLevel(tpl);
            int health = tpl.Health > 0 ? tpl.Health : CalculateSourceHealth(level, tpl.IsElite, tpl.IsBoss);
            // Mana=-1 wird wie health behandelt: wenn Sentinel UND intellect>0, berechne;
            // sonst belasse 0 (Source: Npc.cpp Zeile 91-105, calculateMana = 50 + level*5).
            int mana;
            if (tpl.Mana > 0)
            {
                mana = tpl.Mana;
            }
            else if (tpl.Mana < 0 && tpl.Intellect > 0)
            {
                mana = 50 + level * 5;
            }
            else
            {
                mana = 0;
            }
            int strength = Mathf.Max(0, tpl.Strength);
            int agility = Mathf.Max(0, tpl.Agility);
            int armor = Mathf.Max(0, tpl.Armor);

            // UnitStats uebernimmt Speed-/Range-Parameter nur, wenn > 0. Source haelt
            // NPC_MOVE_SPEED=100 px/s als global const; Riftstorm-Erweiterung erlaubt
            // per-Template-Override via tpl.MoveSpeed. Sentinel <=0 ⇒ Inspector-Default
            // (m_WalkSpeed). Range-Felder (m_AttackRange) sind weiter Inspector-getrieben,
            // weil DEFAULT_MELEE_RANGE im NpcController per Template ueberschrieben wird.
            float walkSpeed = tpl.MoveSpeed > 0f ? tpl.MoveSpeed : m_WalkSpeed;
            // npc_template.faction (FLARE: 3 = FACTION_HOSTILE, 0 = NEUTRAL, 1 = ALLY)
            // muss in UnitStats landen, sonst sieht SpellCaster jeden Cast vom Spieler
            // (FactionId aus Inspector) als same-faction → TargetFriendly. Sentinel <0 wird
            // im UnitStats ignoriert; tpl.Faction kann theoretisch <0 sein (DB-Sentinel),
            // dann auf NpcController-Default (=Template-Wert ungeprüft) zurückfallen
            // wäre falsch — coercen auf 0 (neutral) statt "Inspector behalten".
            int faction = tpl.Faction >= 0 ? tpl.Faction : 0;
            unitStats.ApplyBaseStats(
                maxHp: health,
                maxMana: mana,
                strength: strength,
                armor: armor,
                hitRadius: hitRadius,
                selectionRadius: 0f,
                walkSpeed: walkSpeed,
                runSpeed: m_RunSpeed,
                attackRange: m_AttackRange,
                projectileRange: 0f,
                displayName: tpl.Name,
                factionId: faction,
                agility: agility);

            // Level aus dem Template in UnitStats spiegeln: ApplyBaseStats nimmt kein
            // Level entgegen (UnitStats.m_Level bliebe sonst auf Prefab-Default 1), das
            // Target-Frame liest aber stats.Level. Auf jedem Peer gesetzt, analog zum
            // displayName-Pfad. Health/Mana skalieren bereits ueber denselben level-Wert.
            unitStats.SetLevel(level);

            // Waffenschaden aus dem Template in UnitStats spiegeln: NPC-Auto-
            // Attacks laufen ueber die WeaponDamage-Spell-Pipeline (Spell 81/82),
            // die WeaponDamage/RangedWeaponDamage liest. Ohne dieses Setzen
            // bleiben beide 0 und NPCs wuerden mit Auto-Attacks keinen Schaden
            // machen. weapon_value faellt wie im NpcController auf 10 zurueck,
            // wenn das Template keinen Wert liefert.
            unitStats.SetWeaponDamage(
                tpl.WeaponValue > 0 ? tpl.WeaponValue : 10,
                Mathf.Max(0, tpl.RangedWeaponValue));

            // Caster-Attribute und Waffen-Skills: ohne sie skalieren NPC-Spells
            // nicht mit intellect/willpower, courage zaehlt nicht fuer Parry und
            // melee_skill/ranged_skill ergeben keinen Trefferbonus.
            unitStats.SetAttributes(tpl.Intellect, tpl.Willpower, tpl.Courage);
            unitStats.SetWeaponSkills(tpl.MeleeSkill, tpl.RangedSkill);
            unitStats.SetDefenses(tpl.ResistanceFrost, tpl.ResistanceFire, tpl.ResistanceShadow, tpl.ResistanceHoly,
                tpl.ShieldSkill);
            unitStats.SetMechanicImmuneMask(tpl.MechanicImmuneMask);
        }

        private async Task BuildAsync()
        {
            if (string.IsNullOrEmpty(m_AtlasJsonSubFolder) || string.IsNullOrEmpty(m_AtlasTextureSubFolder) || string.IsNullOrEmpty(m_Model.Name))
            {
                Debug.LogError(
                    $"[FlareNpcSpawner] AtlasJsonSubFolder ('{m_AtlasJsonSubFolder}'), AtlasTextureSubFolder ('{m_AtlasTextureSubFolder}') oder model.name ('{m_Model?.Name}') leer.",
                    this);
                return;
            }

            string jsonFolder = Path.Combine(Application.streamingAssetsPath, m_AtlasJsonSubFolder);
            string textureFolder = Path.Combine(RuntimeContent.ArtParentPath, m_AtlasTextureSubFolder);
            // Hundreds of placed NPCs share a few models; without the cache each would decode its own copy.
            FlareAtlasCache cache = GetComponentInParent<FlareAtlasCache>();
            FlareAtlas atlas = cache != null
                ? await cache.LoadAsync(jsonFolder, textureFolder, m_Model.Name)
                : await new FlareAtlasLoader(jsonFolder, textureFolder).LoadAsync(m_Model.Name);
            if (atlas == null)
            {
                Debug.LogWarning(
                    $"[FlareNpcSpawner] Atlas '{m_Model.Name}' konnte aus '{jsonFolder}' (JSON) / '{textureFolder}' (PNG) nicht geladen werden " +
                    $"(Template entry={m_TemplateEntry}).",
                    this);
                return;
            }

            // Visuals-Child + Sprite + Layer (analog MugenNpcSpawner).
            GameObject visualsRoot = new("Visuals");
            visualsRoot.transform.SetParent(transform, false);
            visualsRoot.transform.localRotation = Quaternion.Euler(m_VisualEulerAngles);

            SpriteRenderer renderer = visualsRoot.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = m_SortingOrder;
            FlareLayerAnimator layer = visualsRoot.AddComponent<FlareLayerAnimator>();

            FlareCharacter character = gameObject.AddComponent<FlareCharacter>();
            character.RegisterLayer(layer);
            layer.SetAtlas(atlas);

            character.Play(m_InitialAnimation, true);
            character.SetDirection(m_InitialFlareDirection);
            m_Character = character;

            // Hover-Feedback (roter Sprite-Tint + Attack-Cursor) muss auf NPCs
            // identisch zu Spielern funktionieren. PlayerTargetingInput sucht beim
            // Hover per GetComponentInChildren<HoverHighlight>() — ohne die Komponente
            // bliebe der NPC ungefaerbt UND der Cursor im Default-Zustand, weil beide
            // Effekte am gefundenen HoverHighlight haengen. Auto-add hier (nicht am
            // Prefab), weil die FLARE-SpriteRenderer erst in BuildAsync entstehen;
            // RefreshRenderers() baut den Renderer-Cache nach dem Sprite-Aufbau neu auf.
            if (!TryGetComponent<HoverHighlight>(out var hover))
            {
                hover = gameObject.AddComponent<HoverHighlight>();
            }
            hover.RefreshRenderers();

            // FLARE-Character wird async erzeugt. Controller/CombatVisuals haben den
            // beim Awake noch nicht gesehen — explizit wire-uppen, sonst bleiben sie
            // stumm.
            NpcController controller = GetComponent<NpcController>();
            if (controller != null && controller.enabled)
            {
                controller.BindCharacter(character);
            }
            else
            {
                // Pure-Talker oder Prefab ohne Controller -> CombatVisuals direkt
                // anbinden, falls vorhanden, damit Schwingungen/Visuals laufen.
                if (TryGetComponent<UnitCombatVisuals>(out var visuals))
                {
                    visuals.BindCharacter(character);
                }
            }
        }

        // ---- Source-Stat-Sentinel-Helpers ------------------------------

        /// <summary>
        /// Level between <c>min_level</c> and <c>max_level</c>; sentinel <c>&lt;=0</c> means level 1.
        /// The original rolls it at random. Here it follows from the spawn position, because the
        /// server and every client compute it on their own before the network spawn and must agree.
        /// </summary>
        private int ResolveLevel(NpcTemplate tpl)
        {
            int min = Mathf.Max(1, tpl.MinLevel);
            int max = tpl.MaxLevel > min ? tpl.MaxLevel : min;
            if (max == min) { return min; }
            Vector3 position = transform.position;
            uint hash = unchecked((uint)(Mathf.RoundToInt(position.x * 16f) * 73856093)
                ^ (uint)(Mathf.RoundToInt(position.y * 16f) * 19349663)
                ^ (uint)(tpl.Entry * 83492791));
            return min + (int)(hash % (uint)(max - min + 1));
        }

        /// <summary>
        /// Port von <c>Server/src/World/Npc.cpp::calculateHealth</c> (Zeile 130-147):
        /// <c>baseHealth = 50 + level*10</c>, ×3 fuer Elite, ×10 fuer Boss.
        /// </summary>
        private static int CalculateSourceHealth(int level, bool isElite, bool isBoss)
        {
            int baseHealth = 50 + level * 10;
            if (isElite) baseHealth *= 3;
            if (isBoss) baseHealth *= 10;
            return baseHealth;
        }
    }
}
