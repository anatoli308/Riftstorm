using Riftstorm.Management.FontManagement;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Progression;
using Riftstorm.Game.Spells;
using Riftstorm.Gameplay.Progression;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace Riftstorm.Game.UI
{
    /// <summary>
    /// Owner-only Screen-Toast f&uuml;r abgelehnte Casts. Wird vom
    /// <see cref="PlayerCombat.OwnerCastFailed"/>-Event gef&uuml;ttert, das der
    /// Server &uuml;ber einen Target-only ClientRpc nur an den Cast-anfordernden
    /// Spieler schickt. Mapped den <see cref="CastResult"/>-Code &uuml;ber
    /// <see cref="CastResultStrings.Get"/> auf den deutschen UI-String (z. B.
    /// "Spell auf Cooldown.", "Ziel ist zu weit weg.", "Ziel ist verb&uuml;ndet.",
    /// "Nicht genug Mana.") und blendet ihn kurz oberhalb der ActionBar ein.
    /// Derselbe Toast zeigt abgelehnte Progressions-Anfragen
    /// (<see cref="PlayerProgression.RequestRefused"/>); ein Level-Up des lokalen Spielers
    /// (<see cref="PlayerProgression.LeveledUp"/>) erscheint als <see cref="LevelUpBanner"/>.
    ///
    /// <para>
    /// Bind-Pattern und Visual-Tree-Aufbau analog zu <see cref="CastBarHUD"/>:
    /// <see cref="Update"/> sucht nur so lange den LocalPlayer, bis NGO ihn
    /// gespawnt hat; danach lebt das HUD eventbasiert. Visual-Tree wird
    /// komplett programmatisch gebaut &#8212; es muss kein UXML-Asset
    /// zugewiesen werden. Es reicht ein GameObject mit <see cref="UIDocument"/>
    /// plus dieser Komponente in der Game-Scene.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class CastFailedToastHUD : MonoBehaviour
    {
        /// <summary>Sichtbarkeitsdauer in Sekunden bevor das Fade-Out startet.</summary>
        private const float VisibleDurationSeconds = 1.6f;

        /// <summary>Fade-Out-Dauer in Sekunden.</summary>
        private const float FadeDurationSeconds = 0.4f;

        private UIDocument m_Document;
        private VisualElement m_Root;
        private Label m_Label;
        private FadingMessage m_Toast;
        private LevelUpBanner m_Banner;

        private PlayerCombat m_BoundCombat;
        private PlayerProgression m_BoundProgression;
        private PlayerItemActions m_BoundItemActions;

        private void Awake()
        {
            m_Document = GetComponent<UIDocument>();
        }

        private void OnEnable()
        {
            BuildVisualTree();
        }

        private void OnDisable()
        {
            DetachFromLocalPlayer();
        }

        private void Update()
        {
            if (m_BoundCombat != null)
            {
                return;
            }
            TryBindLocalPlayer();
        }

        // -------------------------------------------------------------------------
        // Visual-Tree
        // -------------------------------------------------------------------------

        private void BuildVisualTree()
        {
            m_Root = m_Document.rootVisualElement;
            if (m_Root == null)
            {
                return;
            }

            m_Label = new Label
            {
                name = "cast-failed-toast",
                text = string.Empty,
            };
            // Frei platzieren ueber dem ActionBar-Bereich; Mitte unten.
            m_Label.style.position = Position.Absolute;
            m_Label.style.left = 0f;
            m_Label.style.right = 0f;
            m_Label.style.bottom = 220f;
            m_Label.style.unityTextAlign = TextAnchor.MiddleCenter;
            m_Label.style.color = new StyleColor(new Color(1f, 0.32f, 0.28f, 1f));
            m_Label.style.fontSize = 22f;
            m_Label.style.unityFontStyleAndWeight = FontStyle.Bold;
            // Leichter Drop-Shadow ueber TextShadow (verbessert Lesbarkeit auf
            // hellen Hintergruenden wie Sand-Boden).
            m_Label.style.textShadow = new StyleTextShadow(new TextShadow
            {
                offset = new Vector2(1f, 1f),
                blurRadius = 2f,
                color = new Color(0f, 0f, 0f, 0.85f),
            });
            UIFonts.Apply(m_Label, UIFonts.Body);

            // Initial unsichtbar (FadingMessage) &#8212; wird nur eingeblendet, wenn ein Fehler kommt.
            m_Label.pickingMode = PickingMode.Ignore;

            m_Root.Add(m_Label);
            m_Toast = new FadingMessage(m_Label, VisibleDurationSeconds, FadeDurationSeconds);
            m_Banner = new LevelUpBanner(m_Root, HudConfigLoader.Load());
        }

        // -------------------------------------------------------------------------
        // Bind / Unbind
        // -------------------------------------------------------------------------

        private void TryBindLocalPlayer()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsClient || nm.LocalClient == null)
            {
                return;
            }
            NetworkObject po = nm.LocalClient.PlayerObject;
            if (po == null)
            {
                return;
            }
            if (!po.TryGetComponent<PlayerCombat>(out var combat))
            {
                return;
            }
            m_BoundCombat = combat;
            m_BoundCombat.OwnerCastFailed += OnOwnerCastFailed;
            if (po.TryGetComponent(out PlayerProgression progression))
            {
                m_BoundProgression = progression;
                m_BoundProgression.RequestRefused += OnRequestRefused;
                m_BoundProgression.LeveledUp += OnLeveledUp;
            }
            if (po.TryGetComponent(out PlayerItemActions itemActions))
            {
                m_BoundItemActions = itemActions;
                m_BoundItemActions.MessageReceived += OnItemMessage;
            }
        }

        private void DetachFromLocalPlayer()
        {
            if (m_BoundCombat != null)
            {
                m_BoundCombat.OwnerCastFailed -= OnOwnerCastFailed;
                m_BoundCombat = null;
            }
            if (m_BoundProgression != null)
            {
                m_BoundProgression.RequestRefused -= OnRequestRefused;
                m_BoundProgression.LeveledUp -= OnLeveledUp;
                m_BoundProgression = null;
            }
            if (m_BoundItemActions != null)
            {
                m_BoundItemActions.MessageReceived -= OnItemMessage;
                m_BoundItemActions = null;
            }
            m_Toast?.Stop();
            m_Banner?.Stop();
        }

        // -------------------------------------------------------------------------
        // Toast-Logik
        // -------------------------------------------------------------------------

        private void OnOwnerCastFailed(CastResult result)
        {
            if (m_Toast == null || result == CastResult.Success)
            {
                return;
            }

            SpellTemplate failedSpell = m_BoundCombat != null
                ? SpellCatalogLoader.GetTemplateOrNull(m_BoundCombat.LastFailedCastSpellEntry)
                : null;
            // Ein neuer Fehler waehrend des Fade-Outs startet den Toast neu (Spam-Klicker bei Cooldown).
            m_Toast.Show(CastResultStrings.Get(result, failedSpell));
        }

        /// <summary>Abgelehnte Stat-/Lern-/Rang-Anfrage: Grund im selben Toast wie fehlgeschlagene Casts.</summary>
        private void OnRequestRefused(ProgressionResult result)
        {
            m_Toast?.Show(ProgressionResultStrings.Get(result));
        }

        /// <summary>Abgelehnte Item-Anfrage (Aufheben, Benutzen, Anlegen): Text im selben Toast.</summary>
        private void OnItemMessage(string message)
        {
            m_Toast?.Show(message);
        }

        /// <summary>Level-Up des lokalen Spielers: zentrierter Banner mit Level und Rang-Titel.</summary>
        private void OnLeveledUp(int level)
        {
            m_Banner?.Show(level);
        }
    }
}
