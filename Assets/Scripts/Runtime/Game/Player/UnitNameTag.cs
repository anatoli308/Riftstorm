using Riftstorm.Management.FontManagement;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Npc;
using Riftstorm.Game.UI;
using UnityEngine;
using UnityEngine.Serialization;

namespace Riftstorm.Game.Player
{
[DisallowMultipleComponent]
    /// <summary>
    /// Zeichnet den aktuellen <see cref="INameSource.DisplayName"/> als 2D-Label
    /// &#252;ber dem Kopf einer Einheit (Spieler oder NPC) via IMGUI. Bewusst ohne
    /// TextMesh / TextMeshPro, damit keine Asset-Abh&#228;ngigkeit f&#252;r Phase 4 entsteht.
    ///
    /// <para>
    /// Reine Anzeige-Komponente: lauscht auf <see cref="INameSource.DisplayNameChanged"/>
    /// und ben&#246;tigt kein Polling. <c>OnGUI</c> wird vom Unity-Loop nur f&#252;r das
    /// Zeichnen pro Frame aufgerufen &#8212; kein State-Polling.
    /// </para>
    ///
    /// <para>
    /// Nicht <c>sealed</c>: <see cref="PlayerNameTag"/> erbt davon, um die im
    /// Player-Prefab serialisierte Skript-Referenz (GUID) intakt zu halten. NPCs
    /// f&#252;gen <see cref="UnitNameTag"/> direkt an ihrem Prefab an.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(INameSource))]
    [RequireComponent(typeof(UnitStats))]
    [RequireComponent(typeof(NpcCastBarView))]
    [RequireComponent(typeof(Unity.Netcode.NetworkObject))]
    public class UnitNameTag : MonoBehaviour
    {
        [Tooltip("Komponente, die INameSource implementiert (PlayerIdentity, NpcIdentity, ...). " +
                 "Wird beim Awake automatisch via GetComponent<INameSource>() aufgel\u00f6st, falls leer.")]
        [FormerlySerializedAs("m_Identity")]
        [SerializeField] private MonoBehaviour m_IdentitySource;
        [Tooltip("Optional. Wenn gesetzt, wird die Position dieses Transforms direkt als Welt-Anker f\u00fcr " +
                 "das Nametag-Label verwendet (\u00fcblicherweise ein leeres Child 'NameTagAnchor' \u00fcber dem Kopf). " +
                 "Wenn leer, wird die Root-Transform als Basis genutzt.")]
        [SerializeField] private Transform m_Anchor;

        /// <summary>
        /// Height of the overlay above the anchor in world units when no model height is known:
        /// just above the head of the player sprites.
        /// </summary>
        private const float k_DefaultHeadHeight = 0.8f;

        /// <summary>Label width in HUD pixels at the reference resolution.</summary>
        private const float k_LabelWidth = 220f;

        /// <summary>Generous height of label, plate, health bar and cast bar in HUD pixels, for culling.</summary>
        private const float k_OverlayHeight = 120f;
        [SerializeField] private Color m_Color = Color.white;
        [SerializeField] private int m_FontSize = 14;
        [SerializeField] private float m_MaxDistance = 50f;

        private INameSource m_NameSource;
        private string m_CachedName = string.Empty;
        private GUIStyle m_Style;
        private Renderer[] m_CachedRenderers;
        private Unity.Netcode.NetworkObject m_CachedNetworkObject;

        // Lazy-resolved Hover-Plate-Texturen. Konfig kommt aus
        // StreamingAssets/interface/nametag_config.json via NameTagConfigLoader,
        // Textur-Aufloesung via TextureManager (Pure Service). Wir resolven
        // einmalig beim ersten OnGUI-Pass, damit der TextureManager im
        // ServiceLocator garantiert registriert ist (ApplicationEntryPoint.Awake).
        private Texture2D m_HoverPlateTexture;
        private Texture2D m_IdlePlateTexture;
        private bool m_HoverPlateResolved;

        // HP-Bar (Overhead, Player + NPC). HP-Quelle ist die geteilte
        // UnitStats-Komponente (NetworkVariable-repliziert), die auf jedem Peer
        // HpChanged feuert. Texturen kommen wie das Hover-Plate datengetrieben
        // aus nametag_config.json und werden einmalig beim ersten OnGUI-Pass
        // aufgeloest. Kein Polling: m_HpCurrent/m_HpMax werden ausschliesslich
        // ueber das HpChanged-Event aktualisiert.
        private UnitStats m_Stats;
        private int m_HpCurrent;
        private int m_HpMax;
        private Texture2D m_NameplateBgTexture;
        private Texture2D m_NameplateHpTexture;
        private bool m_NameplateResolved;

        /// <summary>Vertical gap in HUD pixels between the cast bar and the name or health bar below it.</summary>
        private const float k_CastBarGap = 4f;

        // Co-lokale NPC-Cast-Bar (nur an NPCs vorhanden, zur Laufzeit per
        // AddComponent ergaenzt). Wird in OnGUI lazy aufgeloest; Spieler-Nametags
        // haben keine und ueberspringen die Cast-Bar dauerhaft.
        private NpcCastBarView m_CastBarView;
        private NameTagPvpMarker m_PvpMarker;

        private float m_HeadHeight = k_DefaultHeadHeight;
        private NpcController m_Npc;
        private float m_OverlayTopGuiY;
        private int m_OverlayFrame = -1;

        /// <summary>
        /// Top edge of the drawn stack (name, health bar, cast bar) in GUI pixels. False when the
        /// tag was not drawn in this or the previous frame, e.g. off screen or hidden.
        /// </summary>
        public bool TryGetOverlayTop(out float guiY)
        {
            guiY = m_OverlayTopGuiY;
            return Time.frameCount - m_OverlayFrame <= 1;
        }

        /// <summary>
        /// Sets how far above the anchor (the feet) the overlay starts, in world units. NPC models
        /// differ a lot in height; a fixed value puts the bars inside tall sprites.
        /// </summary>
        public void SetHeadHeight(float worldUnits)
        {
            m_HeadHeight = Mathf.Max(0f, worldUnits);
        }

        /// <summary>Height of the unit in world units: where its head ends above the anchor (the feet).</summary>
        public float HeadHeight => m_HeadHeight;

        /// <summary>
        /// Head height of <paramref name="unit"/> in world units, or the default for a unit that
        /// carries no name tag.
        /// </summary>
        public static float ResolveHeadHeight(Component unit)
        {
            return unit != null && unit.TryGetComponent(out UnitNameTag nameTag)
                ? nameTag.HeadHeight
                : k_DefaultHeadHeight;
        }

        private void Awake()
        {
            // OnGUI only draws at fixed rects; without this IMGUI runs it a second time per frame for layout.
            useGUILayout = false;
            m_Npc = GetComponent<NpcController>();
            useGUILayout = false;
            ResolveNameSource();
            ResolveStats();
            m_PvpMarker = new NameTagPvpMarker(m_Stats);

            // Wenn kein expliziter Anker zugewiesen ist, leiten wir die Kopf-H\u00f6he aus den
            // Renderer-Bounds ab. Das funktioniert sowohl f\u00fcr 2D-Sprites (FLARE) als auch
            // f\u00fcr 3D-Meshes, ohne dass der Designer einen Anker setzen muss.
            RefreshRenderersIfNeeded();
        }

        private void ResolveNameSource()
        {
            if (m_IdentitySource is INameSource src)
            {
                m_NameSource = src;
                return;
            }
            // Auto-Resolve: irgendeine Komponente am selben GameObject, die INameSource implementiert.
            m_NameSource = GetComponent<INameSource>();
        }

        /// <summary>
        /// L&#246;st die geteilte <see cref="UnitStats"/>-Komponente auf (Player wie NPC
        /// besitzen genau eine). Liefert die HP-Quelle f&#252;r die Overhead-HP-Bar.
        /// Zuerst am selben GameObject, dann im Parent (Skin-Roots h&#228;ngen UnitStats
        /// teils eine Ebene h&#246;her).
        /// </summary>
        private void ResolveStats()
        {
            m_Stats = GetComponent<UnitStats>();
            if (m_Stats == null)
            {
                m_Stats = GetComponentInParent<UnitStats>();
            }
        }

        /// <summary>
        /// Soll aufgerufen werden, wenn sich die Renderer-Hierarchie aendert (z.B.
        /// nach einem Skin-Apply). Der Cache wird bei Bedarf in OnGUI erneuert,
        /// falls er leer wurde.
        /// </summary>
        public void InvalidateRendererCache()
        {
            m_CachedRenderers = null;
        }

        private void RefreshRenderersIfNeeded()
        {
            if (m_Anchor != null)
            {
                return;
            }
            if (IsCacheStale(m_CachedRenderers))
            {
                m_CachedRenderers = GetComponentsInChildren<Renderer>(includeInactive: false);
            }
        }

        /// <summary>
        /// Cache gilt als veraltet, wenn er leer ist oder mindestens ein Eintrag
        /// zerstoert wurde (z. B. durch einen Skin-Swap, der die Renderer-Hierarchie
        /// austauscht). Unity's '==' meldet zerstoerte Objekte als null.
        /// </summary>
        internal static bool IsCacheStale(Renderer[] cache)
        {
            if (cache == null || cache.Length == 0)
            {
                return true;
            }
            for (int i = 0; i < cache.Length; i++)
            {
                if (cache[i] == null)
                {
                    return true;
                }
            }
            return false;
        }

        private void OnEnable()
        {
            if (m_NameSource == null)
            {
                ResolveNameSource();
            }
            if (m_NameSource != null)
            {
                m_NameSource.DisplayNameChanged += OnNameChanged;
                m_CachedName = m_NameSource.DisplayName;
            }
            if (m_Stats == null)
            {
                ResolveStats();
            }
            if (m_Stats != null)
            {
                m_Stats.HpChanged += OnHpChanged;
                // Initialwerte ziehen, falls das Spawn-HpChanged bereits gefeuert
                // hat, bevor wir abonniert haben.
                m_HpCurrent = m_Stats.CurrentHp;
                m_HpMax = m_Stats.MaxHp;
            }
        }

        private void OnDisable()
        {
            if (m_NameSource != null)
            {
                m_NameSource.DisplayNameChanged -= OnNameChanged;
            }
            if (m_Stats != null)
            {
                m_Stats.HpChanged -= OnHpChanged;
            }
        }

        private void OnNameChanged(string newName) => m_CachedName = newName;

        /// <summary>
        /// Cacht die aktuellen HP-Werte f&#252;r die Overhead-HP-Bar. Wird auf jedem
        /// Peer vom <see cref="UnitStats.HpChanged"/>-Event getrieben &#8212; kein Polling.
        /// </summary>
        private void OnHpChanged(int current, int max)
        {
            m_HpCurrent = current;
            m_HpMax = max;
        }

        /// <summary>
        /// Liefert die Welt-Position des Renderer-Bounds-Eckpunkts, der unter der
        /// gegebenen Kamera am weitesten OBEN am Bildschirm landet. Funktioniert
        /// fuer aufrechte 3D-Meshes ebenso wie fuer FLARE-Sprite-Layer, die um 90 Grad
        /// auf die XZ-Ebene gekippt sind (dort liegt der visuelle Kopf nicht bei
        /// bounds.max.y, sondern bei bounds.max.z). Es werden alle 8 AABB-Ecken
        /// jedes aktiven Renderers ausgewertet und der mit dem groessten screen.y
        /// gewinnt. Liefert <c>false</c>, wenn kein gueltiger Eckpunkt vor der
        /// Kamera liegt.
        /// </summary>
        internal static bool TryComputeWorldTop(Renderer[] renderers, Camera cam, out Vector3 worldTop)
        {
            worldTop = default;
            if (renderers == null || cam == null)
            {
                return false;
            }
            bool hasAny = false;
            float bestScreenY = float.NegativeInfinity;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
                {
                    continue;
                }
                Bounds b = r.bounds;
                Vector3 c = b.center;
                Vector3 e = b.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 corner = new(c.x + sx * e.x, c.y + sy * e.y, c.z + sz * e.z);
                            Vector3 screen = cam.WorldToScreenPoint(corner);
                            if (screen.z <= 0f)
                            {
                                continue;
                            }
                            if (!hasAny || screen.y > bestScreenY)
                            {
                                bestScreenY = screen.y;
                                worldTop = corner;
                                hasAny = true;
                            }
                        }
                    }
                }
            }
            return hasAny;
        }

        private void OnGUI()
        {
            EventType eventType = Event.current.type;
            if (eventType != EventType.Repaint && eventType != EventType.MouseDown)
            {
                return;
            }
            // IMGUI liegt ueber den UI-Toolkit-Panels und wuerde das Spielmenue ueberdecken.
            if (string.IsNullOrEmpty(m_CachedName) || Riftstorm.Game.Input.GameInput.MenuOpen)
            {
                return;
            }
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            // A stable anchor avoids label movement as FLARE sprite bounds animate.
            Vector3 basePos = m_Anchor != null ? m_Anchor.position : transform.position;
            Vector3 worldPos = basePos + (cam.transform.up * m_HeadHeight);
            Vector3 screen = cam.WorldToScreenPoint(worldPos);
            if (screen.z <= 0f)
            {
                return; // Hinter der Kamera.
            }
            if (m_MaxDistance > 0f && screen.z > m_MaxDistance)
            {
                return;
            }
            if (IsOffScreen(screen))
            {
                return;
            }

            if (m_Style == null)
            {
                // GUIStyle bewusst OHNE GUI.skin.label-Inheritance bauen. Sonst erbt
                // m_Style die hover/active/focused/onNormal/... State-Slots aus dem
                // aktiven EditorSkin \u2014 und GUI.Label rendert bei Mouse-Over dann den
                // hover-State (anderer textColor, fettere Schrift). Genau das war der
                // sichtbare "weiss + etwas fetter bei Hover"-Effekt.
                m_Style = new GUIStyle
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = m_FontSize,
                    fontStyle = FontStyle.Bold,
                };
                Font font = UIFonts.Small;
                if (font != null)
                {
                    m_Style.font = font;
                }
            }
            // Alle acht State-Slots auf identische Werte zwingen, damit GUI.Label
            // garantiert NIE auf hover/active/focused/onXxx umschaltet \u2014 weder
            // Farbe, noch Background, noch Scaled-Backgrounds. Das ist die einzige
            // zuverlaessige Methode, IMGUI-State-Switching am Label abzuschalten.
            m_Style.normal.textColor = m_PvpMarker.NameColor(m_Color);
            m_Style.normal.background = null;
#if UNITY_EDITOR
            // scaledBackgrounds existiert nur im Editor.
            m_Style.normal.scaledBackgrounds = System.Array.Empty<Texture2D>();
#endif
            m_Style.hover = m_Style.normal;
            m_Style.active = m_Style.normal;
            m_Style.focused = m_Style.normal;
            m_Style.onNormal = m_Style.normal;
            m_Style.onHover = m_Style.normal;
            m_Style.onActive = m_Style.normal;
            m_Style.onFocused = m_Style.normal;

            // IMGUI skaliert nicht mit dem Fenster; Masse folgen dem HUD-Massstab.
            float scale = HudScale.Factor;
            m_Style.fontSize = Mathf.Max(1, Mathf.RoundToInt(m_FontSize * scale));
            float width = k_LabelWidth * scale;
            float height = 22f * scale;
            // GUI-Koordinaten: Y ist von oben gez\u00e4hlt, daher invertieren.
            float guiY = Screen.height - screen.y - height;
            Rect rect = new(screen.x - width * 0.5f, guiY, width, height);

            // Hover-Test: Event.current.mousePosition liegt in OnGUI bereits in
            // GUI-Koordinaten (oben-links, identisches Space wie rect). Kein Y-Flip,
            // keine Input-System-Abh\u00e4ngigkeit, kein DPI/Game-View-Scale-Risiko.
            // Eigener Nametag wird nie als "hovered" gewertet \u2014 Selbst-Hover macht
            // weder visuell noch gameplay-seitig Sinn (Klick ist bereits No-Op).
            // Self-Detection \u00fcber IsOwner statt IsLocalPlayer, weil Letzteres nur
            // greift, wenn die NetworkObject via NetworkManager PlayerObject markiert
            // wurde (ConnectionApprovalResponse), w\u00e4hrend IsOwner f\u00fcr jeden
            // Client-besessenen NetworkObject zuverl\u00e4ssig true ist.
            bool isLocalPlayer = false;
            Unity.Netcode.NetworkObject selfNo = GetCachedNetworkObject();
            if (selfNo != null && selfNo.IsSpawned && selfNo.IsOwner)
            {
                isLocalPlayer = true;
            }
            // Hover erzeugt KEINE visuelle Aenderung am Nametag \u2014 Hover-Feedback
            // laeuft ueber den Sprite (HoverHighlight). Outline gibt es ausschliesslich
            // fuer das aktive Target-Lock UND niemals fuer das eigene Nametag (du
            // kannst dich selbst nicht als Target locken, ein Self-Outline waere
            // nur visueller L\u00e4rm).
            bool drawOutline = !isLocalPlayer && IsCurrentlyTargeted();

            // Hover-Plate (datengetrieben via nametag_config.json). Wird VOR dem
            // Text gezeichnet, damit der Text obendrauf sitzt. Nur fuer fremde
            // Nametags \u2014 das eigene bleibt nackt. Idle- und Hover-Texturen sind
            // unabhaengig konfigurierbar; leere Keys = keine Plate fuer den jeweiligen Zustand.
            if (!isLocalPlayer)
            {
                NameTagConfig cfg = NameTagConfigLoader.Load();
                if (cfg.hoverPlateEnabled)
                {
                    if (!m_HoverPlateResolved)
                    {
                        m_HoverPlateTexture = NameTagConfigLoader.LoadTextureOrNull(cfg.hoverPlateTexture);
                        m_IdlePlateTexture = NameTagConfigLoader.LoadTextureOrNull(cfg.idlePlateTexture);
                        m_HoverPlateResolved = true;
                    }
                    bool mouseOver = rect.Contains(Event.current.mousePosition);
                    Texture2D plate = mouseOver ? m_HoverPlateTexture : m_IdlePlateTexture;
                    if (plate != null)
                    {
                        float paddingX = cfg.platePaddingX * scale;
                        float paddingY = cfg.platePaddingY * scale;
                        Rect plateRect = new(
                            rect.x - paddingX,
                            rect.y - paddingY,
                            rect.width + paddingX * 2f,
                            rect.height + paddingY * 2f);
                        GUI.DrawTexture(plateRect, plate, ScaleMode.StretchToFill, alphaBlend: true);
                    }
                }
            }

            if (isLocalPlayer)
            {
                // Eigenes Nametag: ausschliesslich reiner Text, keine Extra-Passes
                // (kein Drop-Shadow, keine Outline). So gibt es null wahrnehmbare
                // Zustandsaenderung am eigenen Nametag \u2014 egal was die Maus tut.
            }
            else if (drawOutline)
            {
                // Schwarze Outline um den weissen Haupttext (nur fuer Target-Lock).
                Color prev = m_Style.normal.textColor;
                m_Style.normal.textColor = Color.black;
                DrawOutline(rect, m_CachedName, m_Style);
                m_Style.normal.textColor = prev;
            }
            else
            {
                // Klassischer 1px-Drop-Shadow als Lesbarkeits-Hilfe ohne Target-Lock.
                Color prev = m_Style.normal.textColor;
                m_Style.normal.textColor = Color.black;
                GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), m_CachedName, m_Style);
                m_Style.normal.textColor = prev;
            }
            GUI.Label(rect, m_CachedName, m_Style);
            m_PvpMarker.Draw(rect, m_CachedName, m_Style, scale);

            // The name sits directly above the head and never moves; the health bar stacks above
            // the name and the cast bar above that, so no bar ever covers the sprite.
            float stackTop = DrawHealthBar(rect, isLocalPlayer, scale);
            m_OverlayTopGuiY = DrawCastBar(rect, stackTop, scale);
            m_OverlayFrame = Time.frameCount;

            // Klick auf das Label selektiert die Einheit (source-aequivalent zum
            // Overhead-Klick im SoF-Client). Manueller MouseDown-Hit-Test \u2014 kein
            // GUI.Button, das einen Hover-Repaint-Pass mit Bold-Strokes erzeugen
            // wuerde. Klick auf eigenes Nametag = No-Op.
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && !isLocalPlayer && rect.Contains(e.mousePosition) && !Input.WorldPointerClaim.IsOverHud)
            {
                HandleNameTagClicked();
                e.Use();
            }
        }

        /// <summary>
        /// True when the label, its plate and the bars below it lie outside the screen. Most units of
        /// a large map are off screen, and drawing their text costs as much as drawing visible text.
        /// </summary>
        private static bool IsOffScreen(Vector3 screen)
        {
            float scale = HudScale.Factor;
            float horizontal = k_LabelWidth * scale;
            float vertical = k_OverlayHeight * scale;
            return screen.x < -horizontal || screen.x > Screen.width + horizontal
                || screen.y < -vertical || screen.y > Screen.height + vertical;
        }

        /// <summary>
        /// Zeichnet das Label mehrfach versetzt in der aktuellen (schwarzen)
        /// <c>textColor</c> des Styles. &#177;2px statt &#177;1px, weil <c>FontStyle.Bold</c>-
        /// Strokes selbst etwa 1-2 Pixel breit sind und einen 1px-Outline-Offset
        /// komplett unter dem Hauptzeichen verschwinden lassen w&#252;rden. Bewusst kein
        /// TextMeshPro &#8212; Outline-Effekt im IMGUI-Pfad.
        /// </summary>
        private static void DrawOutline(Rect rect, string text, GUIStyle style)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                for (int dy = -2; dy <= 2; dy++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }
                    GUI.Label(new Rect(rect.x + dx, rect.y + dy, rect.width, rect.height), text, style);
                }
            }
        }

        /// <summary>
        /// Draws the overhead health bar above the name, from the textures <c>nameplate_bg</c> and
        /// <c>nameplate_hp</c> of <c>nametag_config.json</c>. Returns the top edge of what was drawn
        /// (the top of the name when there is no bar), where the cast bar continues the stack.
        /// </summary>
        /// <param name="nameRect">Rect of the name label.</param>
        /// <param name="isLocalPlayer">True for the local player's own tag.</param>
        /// <param name="scale">HUD scale for the pixel sizes of the config.</param>
        private float DrawHealthBar(Rect nameRect, bool isLocalPlayer, float scale)
        {
            NameTagConfig cfg = NameTagConfigLoader.Load();
            if (!ShowsHealthBar(cfg, isLocalPlayer))
            {
                return nameRect.y;
            }

            if (!m_NameplateResolved)
            {
                m_NameplateBgTexture = NameTagConfigLoader.LoadTextureOrNull(cfg.nameplateBackgroundTexture);
                m_NameplateHpTexture = NameTagConfigLoader.LoadTextureOrNull(cfg.nameplateHpTexture);
                m_NameplateResolved = true;
            }

            float width = cfg.healthBarWidth * scale;
            float height = cfg.healthBarHeight * scale;
            float barX = nameRect.x + (nameRect.width - width) * 0.5f;
            float barY = nameRect.y - cfg.healthBarOffsetY * scale - height;
            Rect bgRect = new(barX, barY, width, height);

            if (m_NameplateBgTexture != null)
            {
                GUI.DrawTexture(bgRect, m_NameplateBgTexture, ScaleMode.StretchToFill, alphaBlend: true);
            }

            float fraction = Mathf.Clamp01((float)m_HpCurrent / m_HpMax);
            if (m_NameplateHpTexture != null && fraction > 0f)
            {
                Rect fillRect = new(barX, barY, width * fraction, height);
                GUI.DrawTexture(fillRect, m_NameplateHpTexture, ScaleMode.StretchToFill, alphaBlend: true);
            }
            return barY;
        }

        /// <summary>
        /// Other players always show their health. An NPC shows it only while it is the local
        /// player's target or fights the local player; hundreds of full bars say nothing.
        /// </summary>
        private bool ShowsHealthBar(NameTagConfig cfg, bool isLocalPlayer)
        {
            if (!cfg.healthBarEnabled || m_HpMax <= 0) { return false; }
            if (isLocalPlayer) { return cfg.healthBarShowSelf; }
            if (m_Npc == null) { return true; }
            return m_HpCurrent > 0 && (IsCurrentlyTargeted() || IsFightingLocalPlayer());
        }

        /// <summary>True while this NPC attacks the local player or holds threat from them during a fight.</summary>
        private bool IsFightingLocalPlayer()
        {
            TargetSelection local = TargetSelection.Local;
            if (local == null) { return false; }
            ulong npcTarget = m_Npc.CurrentTargetNetworkId;
            if (npcTarget == TargetSelection.NoTarget) { return false; }
            return npcTarget == local.NetworkObjectId || m_Npc.LocalObservedThreat > 0;
        }

        /// <summary>
        /// Draws the NPC cast bar on top of the stack. The cast data (progress, spell name, textures,
        /// style) comes from the co-located <see cref="NpcCastBarView"/>; player tags have none.
        /// </summary>
        /// <param name="nameRect">Rect of the name label; the bar is centred on it.</param>
        /// <param name="stackTop">Top edge of the name or health bar below this bar.</param>
        /// <param name="scale">HUD scale for the pixel sizes of the config.</param>
        /// <returns>Top edge of the stack: the cast bar when one is drawn, otherwise <paramref name="stackTop"/>.</returns>
        private float DrawCastBar(Rect nameRect, float stackTop, float scale)
        {
            if (m_CastBarView == null)
            {
                m_CastBarView = GetComponent<NpcCastBarView>();
                if (m_CastBarView == null)
                {
                    return stackTop; // Keine NPC-Cast-Bar an dieser Einheit (z. B. Spieler).
                }
            }

            if (!m_CastBarView.TryGetActiveCast(
                    out float progress,
                    out string spellName,
                    out Texture2D bg,
                    out Texture2D fill,
                    out GUIStyle nameStyle))
            {
                return stackTop;
            }

            NameTagConfig cfg = NameTagConfigLoader.Load();
            float width = cfg.healthBarWidth * scale;
            float height = cfg.healthBarHeight * scale;
            float barX = nameRect.x + (nameRect.width - width) * 0.5f;
            float barTop = stackTop - k_CastBarGap * scale - height;

            Rect bgRect = new(barX, barTop, width, height);
            if (bg != null)
            {
                GUI.DrawTexture(bgRect, bg, ScaleMode.StretchToFill, alphaBlend: true);
            }
            if (fill != null && progress > 0f)
            {
                Rect fillRect = new(barX, barTop, width * progress, height);
                GUI.DrawTexture(fillRect, fill, ScaleMode.StretchToFill, alphaBlend: true);
            }
            if (nameStyle != null && !string.IsNullOrEmpty(spellName))
            {
                GUI.Label(bgRect, spellName, nameStyle);
            }
            return barTop;
        }

        /// <summary>
        /// True, wenn die lokale <see cref="TargetSelection"/>
        /// genau diese Einheit anvisiert. Dauerhafter Outline f&#252;r das Target-Lock.
        /// </summary>
        private bool IsCurrentlyTargeted()
        {
            TargetSelection localTs = Riftstorm.Game.Combat.TargetSelection.Local;
            if (localTs == null || !localTs.HasTarget)
            {
                return false;
            }
            Unity.Netcode.NetworkObject myNo = GetCachedNetworkObject();
            if (myNo == null || !myNo.IsSpawned)
            {
                return false;
            }
            return localTs.CurrentTargetId == myNo.NetworkObjectId;
        }

        private Unity.Netcode.NetworkObject GetCachedNetworkObject()
        {
            if (m_CachedNetworkObject != null)
            {
                return m_CachedNetworkObject;
            }
            m_CachedNetworkObject = GetComponent<Unity.Netcode.NetworkObject>();
            if (m_CachedNetworkObject == null)
            {
                m_CachedNetworkObject = GetComponentInParent<Unity.Netcode.NetworkObject>();
            }
            return m_CachedNetworkObject;
        }

        /// <summary>
        /// Sendet einen Lock-Wunsch fuer DIESE Einheit an den Server. Lookup des
        /// lokalen <see cref="TargetSelection"/> erfolgt
        /// statisch (Owner registriert sich beim NetworkSpawn), kein FindObject.
        /// </summary>
        private void HandleNameTagClicked()
        {
            Unity.Netcode.NetworkObject myNo = GetCachedNetworkObject();
            if (myNo == null || !myNo.IsSpawned)
            {
                return;
            }
            TargetSelection localTs = Riftstorm.Game.Combat.TargetSelection.Local;
            if (localTs == null)
            {
                return;
            }
            // Eigenes Nametag klicken = No-Op (kein Selbst-Lock).
            if (localTs.NetworkObjectId == myNo.NetworkObjectId)
            {
                return;
            }
            // Bereits selektiertes Target erneut anklicken = No-Op (kein redundanter RPC).
            if (localTs.HasTarget && localTs.CurrentTargetId == myNo.NetworkObjectId)
            {
                return;
            }
            localTs.RequestSelectTargetServerRpc(myNo.NetworkObjectId);
        }
    }
}
