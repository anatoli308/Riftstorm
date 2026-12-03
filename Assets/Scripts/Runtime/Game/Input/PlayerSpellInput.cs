using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Items;
using Riftstorm.Game.Spells;
using UnityEngine;

namespace Riftstorm.Game.Input
{
    /// <summary>Woher ein Slot ausgeloest wurde; entscheidet, wohin gerichtete Spells zielen.</summary>
    public enum SlotPressSource
    {
        /// <summary>Tastatur-Belegung: Boden-Spells zeigen erst das Reticle.</summary>
        Key = 0,
        /// <summary>Maustasten-Belegung: Boden-Spells gehen direkt auf den Punkt unter dem Cursor.</summary>
        MouseBinding = 1,
        /// <summary>Linksklick auf den Slot im HUD: der Cursor liegt auf der Bar, nicht auf einem Ziel.</summary>
        HudClick = 2,
    }

    /// <summary>
    /// Owner-Bridge zwischen den Slot-Eingaben beider Action-Bars
    /// (<see cref="PlayerInputController.SpellSlotPressed"/>, Klick auf einen Slot im HUD, der Slot
    /// auf der Taste des Bewegungs-Befehls ueber <see cref="TryCastCommandSlot"/>) und den Anfragen
    /// an den Server: <see cref="PlayerCombat.TryRequestCastSpell"/> fuer Faehigkeiten,
    /// <see cref="PlayerItemActions.RequestUseSlot"/> fuer Items. Haelt das Loadout des lokalen
    /// Spielers (<see cref="ActionBarLoadout"/>); Cooldowns, Ziele und Ressourcen entscheidet der Server.
    /// <para>
    /// Das Inspector-Array ist die untere Bar, bis der Bootstrap das Loadout des Charakters laedt
    /// (<see cref="LoadCharacterLoadout"/>). Die Belegung liegt lokal in den PlayerPrefs, je
    /// Charaktername (<see cref="ActionBarLoadoutStorage"/>), nicht auf dem Server.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerSpellInput : MonoBehaviour
    {
        /// <summary>Slot der unteren Bar rechts neben der Zahlenreihe; seine Default-Belegung ist die rechte Maustaste.</summary>
        public const int MouseSlotIndex = PlayerInputController.SpellSlotCount;

        /// <summary>Slot der unteren Bar am linken Ende; seine Default-Belegung ist die mittlere Maustaste.</summary>
        public const int LeftSlotIndex = GameActions.ActionBarLeftSlotIndex;

        /// <summary>Anzahl der Slots der unteren Bar: Zahlenreihe, Maus-Slot und der Slot am linken Ende.</summary>
        public const int SlotCount = GameActions.ActionBarSlotCount;

        [Tooltip("PlayerInputController, dessen SpellSlotPressed-Event abonniert wird. " +
                 "Wird in Awake per GetComponentInParent gesucht, falls nicht gesetzt.")]
        [SerializeField] private PlayerInputController m_Input;

        [Tooltip("PlayerCombat dieses Spielers. Zielfunktion ist TryRequestCastSpell — " +
                 "die filtert intern bereits per IsOwner / IsSpawned.")]
        [SerializeField] private PlayerCombat m_Combat;

        [Tooltip("Owner-lokaler Ground-Target-Picker fuer Spells mit SpellAttributes.TargetsGround. " +
                 "Wird in Awake per GetComponentInParent gesucht, falls leer.")]
        [SerializeField] private GroundTargetPicker m_GroundPicker;

        [Tooltip("Start-Belegung der unteren Bar: Slot-Index → Spell-Entry aus spells/_templates.json. " +
                 "Slot 0 ist der erste Slot der Zahlenreihe, Slot 10 der Maus-Slot, Slot 11 der Slot am linken Ende. Eintrag <= 0 = leerer Slot.")]
        [SerializeField] private int[] m_SlotSpellEntries = new int[SlotCount];

        private readonly ActionBarLoadout m_Loadout = new();
        private readonly List<ActionSlotRef> m_ChangedSlots = new(ActionBarLoadout.TotalSlotCount);
        private PlayerInventory m_Inventory;
        private PlayerItemActions m_ItemActions;
        private UnitStats m_Stats;
        private Func<int, InventoryItem> m_InventorySlotAt;
        private Func<ActionSlotContent, bool> m_IsContentUsable;
        private Func<int, bool> m_KnownSpellFilter;

        // Null, bis der Charakter bekannt ist: vorher wird nichts gespeichert.
        private string m_LoadoutPrefsKey;

        /// <summary>Feuert mit dem Slot, sobald sich dessen Belegung aendert.</summary>
        public event Action<ActionSlotRef> SlotChanged;

        /// <summary>Feuert mit dem Slot, sobald ein belegter Slot per Taste oder Klick ausgeloest wird.</summary>
        public event Action<ActionSlotRef> SlotTriggered;

        /// <summary>
        /// True, wenn ein belegter Slot dieselbe Tastenbelegung hat wie der Bewegungs-Befehl
        /// (<see cref="GameActions.MoveCommand"/>); per Default ist das der Maus-Slot auf der rechten Maustaste.
        /// </summary>
        public bool HasCommandSlotSpell => TryFindCommandSlot(out _);

        /// <summary>Belegung eines Slots; leer fuer einen Slot, den es nicht gibt.</summary>
        public ActionSlotContent GetSlot(ActionSlotRef slot) => m_Loadout.Get(slot);

        /// <summary>
        /// Legt fest, welche Spells der Spieler gelernt hat (Progression) und leert alle Slots mit
        /// nicht gelernten Spells. Ohne Filter ist jeder Spell belegbar.
        /// </summary>
        /// <param name="isKnown">Liefert, ob ein Spell-Entry gelernt ist, oder <c>null</c> fuer keinen Filter.</param>
        public void SetKnownSpellFilter(Func<int, bool> isKnown)
        {
            m_KnownSpellFilter = isKnown;
            ClearUnknownSpells();
        }

        /// <summary>Leert alle Slots, deren Spell der Spieler nicht (mehr) gelernt hat; Items bleiben.</summary>
        public void ClearUnknownSpells()
        {
            if (m_KnownSpellFilter == null)
            {
                return;
            }
            m_ChangedSlots.Clear();
            if (m_Loadout.ClearUnknownAbilities(m_KnownSpellFilter, m_ChangedSlots) > 0)
            {
                SaveLoadout();
                NotifyChangedSlots();
            }
        }

        private void Awake()
        {
            if (m_Input == null)
            {
                m_Input = GetComponentInParent<PlayerInputController>();
            }
            if (m_Combat == null)
            {
                m_Combat = GetComponentInParent<PlayerCombat>();
            }
            if (m_GroundPicker == null)
            {
                m_GroundPicker = GetComponentInParent<GroundTargetPicker>();
            }
            m_Inventory = GetComponentInParent<PlayerInventory>();
            m_ItemActions = GetComponentInParent<PlayerItemActions>();
            m_Stats = GetComponentInParent<UnitStats>();
            m_InventorySlotAt = InventorySlotAt;
            m_IsContentUsable = IsContentUsable;
            m_Loadout.SetAbilities(ActionBarId.Bottom, m_SlotSpellEntries);
        }

        private void OnEnable()
        {
            if (m_Input != null)
            {
                m_Input.SpellSlotPressed += OnSpellSlotPressed;
            }
        }

        private void OnDisable()
        {
            if (m_Input != null)
            {
                m_Input.SpellSlotPressed -= OnSpellSlotPressed;
            }
        }

        private void OnSpellSlotPressed(ActionSlotRef slot, bool firedByMouse)
        {
            TriggerSlot(slot, firedByMouse ? SlotPressSource.MouseBinding : SlotPressSource.Key);
        }

        /// <summary>
        /// Loest einen Slot aus: castet seine Faehigkeit oder benutzt den ersten Inventar-Stapel
        /// seines Items. Ein leerer Slot tut nichts.
        /// </summary>
        /// <param name="slot">Slot einer der beiden Bars.</param>
        /// <param name="source">Taste, Maustaste oder Klick auf den Slot.</param>
        /// <returns><c>false</c> fuer einen leeren Slot.</returns>
        public bool TriggerSlot(ActionSlotRef slot, SlotPressSource source)
        {
            ActionSlotContent content = m_Loadout.Get(slot);
            if (content.IsEmpty)
            {
                return false;
            }
            SlotTriggered?.Invoke(slot);
            if (content.IsItem)
            {
                UseItem(content.Id);
            }
            else
            {
                CastSpell(content.Id, source);
            }
            return true;
        }

        /// <summary>
        /// Loest den belegten Slot aus, der sich die Tastenbelegung mit dem Bewegungs-Befehl teilt.
        /// Boden-Spells gehen dabei direkt auf den Punkt unter dem Cursor, weil dieselbe Taste
        /// die Reticle-Auswahl abbricht.
        /// </summary>
        /// <returns><c>false</c>, wenn es keinen solchen Slot gibt.</returns>
        public bool TryCastCommandSlot()
        {
            return TryFindCommandSlot(out ActionSlotRef slot) && TriggerSlot(slot, SlotPressSource.MouseBinding);
        }

        private bool TryFindCommandSlot(out ActionSlotRef commandSlot)
        {
            KeyBindingStore bindings = GameInput.Bindings;
            for (int bar = 0; bar < ActionBarLoadout.BarCount; bar++)
            {
                int count = ActionBarLoadout.SlotCount((ActionBarId)bar);
                for (int index = 0; index < count; index++)
                {
                    ActionSlotRef slot = new((ActionBarId)bar, index);
                    if (!m_Loadout.Get(slot).IsEmpty
                        && bindings.SharesBinding(GameActions.ActionBarSlot(slot), GameActions.MoveCommand))
                    {
                        commandSlot = slot;
                        return true;
                    }
                }
            }
            commandSlot = default;
            return false;
        }

        /// <summary>Benutzt den ersten Stapel des Items; ohne Stapel meldet der Client es selbst.</summary>
        private void UseItem(int templateId)
        {
            if (m_Inventory == null || m_ItemActions == null)
            {
                return;
            }
            int inventorySlot = InventoryItemCounts.FirstSlotOf(m_InventorySlotAt, m_Inventory.Count, templateId);
            if (inventorySlot == InventoryItemCounts.NoSlot)
            {
                m_ItemActions.ShowOwnerMessage(PlayerItemActions.NotUsableMessage);
                return;
            }
            m_ItemActions.RequestUseSlot(inventorySlot);
        }

        private InventoryItem InventorySlotAt(int index) => m_Inventory.GetSlot(index);

        private void CastSpell(int spellEntry, SlotPressSource source)
        {
            if (m_Combat == null)
            {
                return;
            }
            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);

            // Skillshots feuern sofort in Cursor-Richtung; ohne Aim-Punkt (Klick auf die Bar, kein
            // Picker) feuert der Server in Blickrichtung des Casters.
            bool aimsAtCursor = spell != null
                && (spell.IsSkillshot || (source == SlotPressSource.MouseBinding && spell.IsGroundTargeted));
            if (aimsAtCursor)
            {
                if (source != SlotPressSource.HudClick && m_GroundPicker != null
                    && m_GroundPicker.TryGetAimPoint(out Vector3 aimPoint))
                {
                    m_Combat.TryRequestCastSpellAtGround(spellEntry, aimPoint);
                }
                else
                {
                    m_Combat.TryRequestCastSpell(spellEntry);
                }
                return;
            }

            // Boden-Spells: erst Reticle zeigen, beim Bestaetigen die Welt-Position senden.
            if (spell != null && spell.IsGroundTargeted)
            {
                BeginGroundPick(spellEntry, spell);
                return;
            }
            m_Combat.TryRequestCastSpell(spellEntry);
        }

        private void BeginGroundPick(int spellEntry, SpellTemplate spell)
        {
            if (m_GroundPicker == null)
            {
                Debug.LogWarning($"[PlayerSpellInput] Ground-Spell {spellEntry} gedrueckt, aber kein GroundTargetPicker verdrahtet — Cast wird verworfen.");
                return;
            }
            m_GroundPicker.BeginPick(
                spellEntry,
                SpellUtils.RangeCells(spell, m_Stats),
                SpellTargetResolver.DestinationAreaRadiusCells(spell, m_Stats),
                onConfirmed: worldDestination =>
                {
                    if (m_Combat != null)
                    {
                        m_Combat.TryRequestCastSpellAtGround(spellEntry, worldDestination);
                    }
                },
                onCancelled: null);
        }

        /// <summary>
        /// Belegt einen Slot (leerer Inhalt leert ihn), speichert das Loadout und meldet die
        /// Aenderung ueber <see cref="SlotChanged"/>. Nicht gelernte Spells
        /// (<see cref="SetKnownSpellFilter"/>) und Items ohne Benutzen-Effekt werden abgelehnt.
        /// </summary>
        /// <returns><c>true</c>, wenn sich die Belegung geaendert hat.</returns>
        public bool SetSlot(ActionSlotRef slot, ActionSlotContent content)
        {
            if (!content.IsEmpty && !IsContentUsable(content))
            {
                return false;
            }
            if (!m_Loadout.Set(slot, content))
            {
                return false;
            }
            SaveLoadout();
            SlotChanged?.Invoke(slot);
            return true;
        }

        /// <summary>Tauscht die Belegung zweier Slots, auch ueber die Bars hinweg, und speichert.</summary>
        /// <returns><c>true</c>, wenn sich etwas geaendert hat.</returns>
        public bool SwapSlots(ActionSlotRef first, ActionSlotRef second)
        {
            if (!m_Loadout.Swap(first, second))
            {
                return false;
            }
            SaveLoadout();
            SlotChanged?.Invoke(first);
            SlotChanged?.Invoke(second);
            return true;
        }

        /// <summary>
        /// Laedt die lokal gespeicherte Belegung des Charakters; hat er keine, gilt
        /// <paramref name="defaultEntries"/> fuer die untere Bar. Der Bootstrap ruft das nur fuer den
        /// Owner auf. Faehigkeiten und Items, die es im Katalog nicht mehr gibt, und nicht gelernte
        /// Spells werden zu leeren Slots.
        /// </summary>
        /// <param name="characterName">Name des Charakters; Teil des PlayerPrefs-Schluessels.</param>
        /// <param name="defaultEntries">Untere Bar eines Charakters ohne gespeichertes Loadout.</param>
        public void LoadCharacterLoadout(string characterName, int[] defaultEntries)
        {
            m_LoadoutPrefsKey = StartingActionBar.LoadoutKey(characterName);
            string saved = PlayerPrefs.GetString(m_LoadoutPrefsKey, string.Empty);
            if (!ActionBarLoadoutStorage.TryRead(saved, m_Loadout))
            {
                m_Loadout.SetAbilities(ActionBarId.Bottom, defaultEntries);
            }
            m_Loadout.RemoveWhereNot(m_IsContentUsable);
            NotifyAllSlots();
        }

        /// <summary>Katalog-Eintrag vorhanden; Faehigkeit gelernt und wirkbar (nicht passiv) bzw. Item mit Benutzen-Effekt.</summary>
        private bool IsContentUsable(ActionSlotContent content)
        {
            if (content.IsItem)
            {
                ItemTemplate item = ItemCatalogLoader.GetTemplateOrNull(content.Id);
                return item != null && item.HasUseEffect;
            }
            return SpellCatalogLoader.TryGetTemplate(content.Id, out SpellTemplate spell)
                && PassiveAbilities.CanBeCast(spell)
                && (m_KnownSpellFilter == null || m_KnownSpellFilter(content.Id));
        }

        private void SaveLoadout()
        {
            if (m_LoadoutPrefsKey == null)
            {
                return;
            }
            PlayerPrefs.SetString(m_LoadoutPrefsKey, ActionBarLoadoutStorage.Write(m_Loadout));
            PlayerPrefs.Save();
        }

        private void NotifyChangedSlots()
        {
            for (int index = 0; index < m_ChangedSlots.Count; index++)
            {
                SlotChanged?.Invoke(m_ChangedSlots[index]);
            }
            m_ChangedSlots.Clear();
        }

        private void NotifyAllSlots()
        {
            if (SlotChanged == null)
            {
                return;
            }
            for (int bar = 0; bar < ActionBarLoadout.BarCount; bar++)
            {
                int count = ActionBarLoadout.SlotCount((ActionBarId)bar);
                for (int index = 0; index < count; index++)
                {
                    SlotChanged(new ActionSlotRef((ActionBarId)bar, index));
                }
            }
        }
    }
}
