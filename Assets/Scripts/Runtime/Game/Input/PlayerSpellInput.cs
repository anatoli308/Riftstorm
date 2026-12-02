using System;
using System.Collections.Generic;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Spells;
using UnityEngine;

namespace Riftstorm.Game.Input
{
    /// <summary>
    /// Owner-Bridge zwischen den Slot-Eingaben (Hotkeys ueber
    /// <see cref="PlayerInputController.SpellSlotPressed"/>, Rechtsklick ueber
    /// <see cref="TryCastMouseSlot"/>) und <see cref="PlayerCombat.TryRequestCastSpell"/>.
    /// Haelt das aktuelle Loadout (Slot-Index → Spell-Entry aus
    /// <c>spells/_templates.json</c>) und uebersetzt eine Slot-Eingabe in einen
    /// Cast-Request. Die Bridge ist bewusst duenn — sie kennt keine Cooldowns, kein
    /// Ziel-Resolving und keine Resource-Pruefung; das alles entscheidet der Server in
    /// <see cref="PlayerCombat.BeginCast"/> / <see cref="SpellExecutor"/>.
    /// <para>
    /// Das Inspector-Array ist das Start-Loadout, bis der Bootstrap das Loadout des
    /// Charakters laedt (<see cref="LoadCharacterLoadout"/>). Der Owner belegt Slots ueber die
    /// Action-Bar um (<see cref="SetSlot"/>); die Belegung liegt lokal in den
    /// PlayerPrefs, je Charaktername, nicht auf dem Server.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerSpellInput : MonoBehaviour
    {
        /// <summary>Slot, der per Rechtsklick ausgeloest wird; liegt hinter den Hotkey-Slots.</summary>
        public const int MouseSlotIndex = PlayerInputController.SpellSlotCount;

        /// <summary>Anzahl aller Slots: Hotkeys 1..0 plus Rechtsklick-Slot.</summary>
        public const int SlotCount = PlayerInputController.SpellSlotCount + 1;

        // Null, bis der Charakter bekannt ist: vorher wird nichts gespeichert.
        private string m_LoadoutPrefsKey;

        [Tooltip("PlayerInputController, dessen SpellSlotPressed-Event abonniert wird. " +
                 "Wird in Awake per GetComponentInParent gesucht, falls nicht gesetzt.")]
        [SerializeField] private PlayerInputController m_Input;

        [Tooltip("PlayerCombat dieses Spielers. Zielfunktion ist TryRequestCastSpell — " +
                 "die filtert intern bereits per IsOwner / IsSpawned.")]
        [SerializeField] private PlayerCombat m_Combat;

        [Tooltip("Owner-lokaler Ground-Target-Picker. Wird genutzt, sobald ein Spell " +
                 "mit SpellAttributes.TargetsGround gedrueckt wird. Fehlt der Picker, " +
                 "fallen Ground-Spells leise aus (mit Warn-Log) — der Spielfluss bleibt " +
                 "stabil. Wird in Awake per GetComponentInParent gesucht, falls leer.")]
        [SerializeField] private GroundTargetPicker m_GroundPicker;

        [Tooltip("Start-Loadout Slot-Index → Spell-Entry (Eintrag aus " +
                 "spells/_templates.json, z. B. 133 fuer Fireball). Slot 0 entspricht " +
                 "Taste '1', Slot 9 Taste '0', Slot 10 dem Rechtsklick. Eintrag <= 0 = leerer Slot.")]
        [SerializeField] private int[] m_SlotSpellEntries = new int[SlotCount];

        /// <summary>Read-only Sicht auf das aktuelle Loadout (Slot-Index → Spell-Entry).</summary>
        public IReadOnlyList<int> SlotEntries => m_SlotSpellEntries;

        /// <summary>Wird mit dem Slot-Index gefeuert, sobald sich dessen Belegung aendert.</summary>
        public event Action<int> SlotChanged;

        /// <summary>True, wenn der Rechtsklick-Slot einen Spell traegt.</summary>
        public bool HasMouseSlotSpell => m_SlotSpellEntries[MouseSlotIndex] > 0;

        private Func<int, bool> m_KnownSpellFilter;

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

        /// <summary>Leert alle Slots, deren Spell der Spieler nicht (mehr) gelernt hat.</summary>
        public void ClearUnknownSpells()
        {
            if (m_KnownSpellFilter == null)
            {
                return;
            }
            bool cleared = false;
            for (int slot = 0; slot < m_SlotSpellEntries.Length; slot++)
            {
                if (m_SlotSpellEntries[slot] > 0 && !m_KnownSpellFilter(m_SlotSpellEntries[slot]))
                {
                    m_SlotSpellEntries[slot] = 0;
                    cleared = true;
                    SlotChanged?.Invoke(slot);
                }
            }
            if (cleared)
            {
                SaveLoadout();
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

            // Loadout-Array auf die kanonische Slot-Anzahl normalisieren — verhindert
            // IndexOutOfRange-Probleme, falls das Array im Inspector aus Versehen
            // kuerzer/laenger angelegt wurde. Inhalte werden uebernommen, fehlende
            // Eintraege bleiben 0 (= leerer Slot).
            m_SlotSpellEntries = Normalize(m_SlotSpellEntries);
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

        private void OnSpellSlotPressed(int slotIndex)
        {
            CastSlot(slotIndex, castGroundAtCursor: false);
        }

        /// <summary>
        /// Castet den Spell im Rechtsklick-Slot. Boden-Spells gehen dabei direkt auf
        /// den Punkt unter dem Cursor, weil ein Rechtsklick die Reticle-Auswahl abbricht.
        /// </summary>
        /// <returns><c>false</c>, wenn der Slot leer ist.</returns>
        public bool TryCastMouseSlot()
        {
            return CastSlot(MouseSlotIndex, castGroundAtCursor: true);
        }

        private bool CastSlot(int slotIndex, bool castGroundAtCursor)
        {
            if (m_Combat == null || m_SlotSpellEntries == null)
            {
                return false;
            }
            if (slotIndex < 0 || slotIndex >= m_SlotSpellEntries.Length)
            {
                return false;
            }
            int spellEntry = m_SlotSpellEntries[slotIndex];
            if (spellEntry <= 0)
            {
                // Leerer Slot — kein Beep, kein Warn-Log; das ist der Default-Zustand
                // fuer ein noch unbelegtes Hotkey-Slot und passiert haeufig.
                return false;
            }

            SpellTemplate spell = SpellCatalogLoader.GetTemplateOrNull(spellEntry);

            // Skillshots feuern sofort gerichtet in Cursor-Richtung: aktuellen
            // Boden-Zielpunkt unter der Maus greifen und als Destination senden.
            // Faellt kein Aim-Punkt an (kein Picker/Kamera), feuert der Server in
            // Blickrichtung des Casters (Forward-Fallback).
            bool aimsAtCursor = spell != null
                && (spell.IsSkillshot || (castGroundAtCursor && spell.IsGroundTargeted));
            if (aimsAtCursor)
            {
                if (m_GroundPicker != null && m_GroundPicker.TryGetAimPoint(out Vector3 aimPoint))
                {
                    m_Combat.TryRequestCastSpellAtGround(spellEntry, aimPoint);
                }
                else
                {
                    m_Combat.TryRequestCastSpell(spellEntry);
                }
                return true;
            }

            // Ground-Target-Spells gehen ueber den Picker: erst Reticle anzeigen, dann
            // bei LMB-Confirm die Welt-Position an PlayerCombat.TryRequestCastSpellAtGround
            // schicken. Spells ohne TargetsGround-Flag laufen weiterhin direkt.
            if (spell != null && spell.IsGroundTargeted)
            {
                if (m_GroundPicker == null)
                {
                    Debug.LogWarning($"[PlayerSpellInput] Ground-Spell {spellEntry} gedrueckt, aber kein GroundTargetPicker verdrahtet — Cast wird verworfen.");
                    return true;
                }
                int capturedEntry = spellEntry;
                m_GroundPicker.BeginPick(
                    spellEntry,
                    SpellUtils.RangeToCells(spell.Range),
                    SpellTargetResolver.DestinationAreaRadiusCells(spell),
                    onConfirmed: worldDestination =>
                    {
                        if (m_Combat != null)
                        {
                            m_Combat.TryRequestCastSpellAtGround(capturedEntry, worldDestination);
                        }
                    },
                    onCancelled: null);
                return true;
            }

            m_Combat.TryRequestCastSpell(spellEntry);
            return true;
        }

        /// <summary>
        /// Belegt einen Slot mit einem Spell (<paramref name="spellEntry"/> &lt;= 0 leert ihn),
        /// speichert das Loadout und meldet die Aenderung ueber <see cref="SlotChanged"/>.
        /// Nicht gelernte Spells (<see cref="SetKnownSpellFilter"/>) werden abgelehnt.
        /// </summary>
        public void SetSlot(int slotIndex, int spellEntry)
        {
            if (slotIndex < 0 || slotIndex >= m_SlotSpellEntries.Length)
            {
                return;
            }
            int entry = Mathf.Max(0, spellEntry);
            if (entry > 0 && m_KnownSpellFilter != null && !m_KnownSpellFilter(entry))
            {
                return;
            }
            if (m_SlotSpellEntries[slotIndex] == entry)
            {
                return;
            }
            m_SlotSpellEntries[slotIndex] = entry;
            SaveLoadout();
            SlotChanged?.Invoke(slotIndex);
        }

        /// <summary>
        /// Laedt die lokal gespeicherte Belegung des Charakters; hat er keine, gilt
        /// <paramref name="defaultEntries"/>. Der Bootstrap ruft das nur fuer den Owner auf.
        /// Eintraege, die es im Spell-Katalog nicht mehr gibt oder die der Charakter nicht
        /// gelernt hat, werden zu leeren Slots.
        /// </summary>
        /// <param name="characterName">Name des Charakters; Teil des PlayerPrefs-Schluessels.</param>
        /// <param name="defaultEntries">Belegung eines Charakters ohne gespeichertes Loadout.</param>
        public void LoadCharacterLoadout(string characterName, int[] defaultEntries)
        {
            m_LoadoutPrefsKey = StartingActionBar.LoadoutKey(characterName);
            string saved = PlayerPrefs.GetString(m_LoadoutPrefsKey, string.Empty);
            if (string.IsNullOrEmpty(saved))
            {
                SetLoadout(defaultEntries);
                return;
            }

            string[] parts = saved.Split(',');
            int[] loaded = new int[SlotCount];
            for (int i = 0; i < loaded.Length && i < parts.Length; i++)
            {
                if (int.TryParse(parts[i], out int entry) && entry > 0 && SpellCatalogLoader.TryGetTemplate(entry, out _))
                {
                    loaded[i] = entry;
                }
            }
            SetLoadout(loaded);
        }

        private void SaveLoadout()
        {
            if (m_LoadoutPrefsKey == null)
            {
                return;
            }
            PlayerPrefs.SetString(m_LoadoutPrefsKey, string.Join(",", m_SlotSpellEntries));
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Setzt das gesamte Loadout zur Laufzeit, ohne es zu speichern. Idempotent:
        /// ungueltige Laengen werden auf <see cref="SlotCount"/> getrimmt/aufgefuellt.
        /// </summary>
        public void SetLoadout(int[] spellEntriesBySlot)
        {
            m_SlotSpellEntries = Normalize(spellEntriesBySlot);
            for (int i = 0; i < m_SlotSpellEntries.Length; i++)
            {
                SlotChanged?.Invoke(i);
            }
            ClearUnknownSpells();
        }

        private static int[] Normalize(int[] spellEntriesBySlot)
        {
            if (spellEntriesBySlot != null && spellEntriesBySlot.Length == SlotCount)
            {
                return spellEntriesBySlot;
            }
            int[] target = new int[SlotCount];
            if (spellEntriesBySlot != null)
            {
                Array.Copy(spellEntriesBySlot, target, Mathf.Min(spellEntriesBySlot.Length, target.Length));
            }
            return target;
        }
    }
}
