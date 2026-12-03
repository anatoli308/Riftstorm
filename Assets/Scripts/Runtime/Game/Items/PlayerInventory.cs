using System;
using Riftstorm.Game.Player;
using Riftstorm.Gameplay.Access;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Server-autoritatives Spieler-Inventar. Eine durchgehende Slot-Liste, fix indexiert: der
    /// Rucksack, danach die Slots jeder angelegten Tasche (<see cref="PlayerBags"/>,
    /// <see cref="BagLayout"/>). Leere Slots werden mit <see cref="InventoryItem.Empty"/> markiert.
    /// Die replizierte Liste ist fuer das Maximum bemessen; Slots ab <see cref="Count"/> bleiben leer.
    ///
    /// <para>
    /// Aenderungen passieren ausschliesslich server-seitig: Owner-Clients rufen
    /// <see cref="RequestGiveServerRpc"/> / <see cref="RequestRemoveSlotServerRpc"/>
    /// und sehen das Ergebnis erst, sobald die <see cref="NetworkList{InventoryItem}"/>
    /// via Netcode-Diff zurueckkommt. Banks/Trade kommen spaeter, daher hier
    /// noch keine Source-Parity zu <c>Bank</c>/<c>TradeWindow</c>.
    /// </para>
    /// <para>
    /// Komponenten-Lifecycle: muss als <c>NetworkBehaviour</c> auf dem
    /// PlayerCharacter-Prefab liegen (Drag&amp;Drop im Inspector), weil
    /// Netcode-Replikation nur fuer Komponenten greift, die vor dem
    /// Network-Spawn auf dem Prefab existieren.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInventory : NetworkBehaviour
    {
        /// <summary>Laenge der replizierten Slot-Liste: Rucksack plus die groesste Tasche in jedem Taschen-Slot.</summary>
        public static int MaxSlots => InventorySettings.Current.MaxSlots;

        // Nur Server und Owner lesen das Inventar; Ausruestung bleibt fuer die Visuals oeffentlich.
        private readonly NetworkList<InventoryItem> m_Slots = new(
            readPerm: NetworkVariableReadPermission.Owner,
            writePerm: NetworkVariableWritePermission.Server);

        private InventoryItem[] m_Scratch;
        private PlayerBags m_Bags;

        /// <summary>
        /// Feuert auf Server und Owner, sobald sich ein Slot aendert. Payload:
        /// <c>(slotIndex, newValue)</c>. HUDs/Inventory-Views koennen damit
        /// gezielt eine Zelle redrawn, ohne den ganzen Container zu re-rendern.
        /// </summary>
        public event Action<int, InventoryItem> SlotChanged;

        /// <summary>
        /// Nutzbare Slots: Rucksack plus angelegte Taschen (0 auf fremden Clients). Jede Anfrage und
        /// jede Suche gilt nur fuer Indizes darunter.
        /// </summary>
        public int Count => Math.Min(m_Slots.Count, m_Bags != null ? m_Bags.Capacity : InventorySettings.Current.BackpackSlots);

        /// <summary>Lesezugriff auf einen Slot. Out-of-range gibt <see cref="InventoryItem.Empty"/> zurueck.</summary>
        public InventoryItem GetSlot(int index)
        {
            if (index < 0 || index >= m_Slots.Count)
            {
                return InventoryItem.Empty;
            }
            return m_Slots[index];
        }

        // -------------------------------------------------------------------------
        // Lifecycle
        // -------------------------------------------------------------------------

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            TryGetComponent(out m_Bags);

            if (IsServer)
            {
                // Server initialisiert die Slot-Liste einmalig mit Empty-Eintraegen,
                // damit Client-Diffs immer feste Indizes referenzieren koennen.
                if (m_Slots.Count == 0)
                {
                    int maxSlots = MaxSlots;
                    for (int i = 0; i < maxSlots; i++)
                    {
                        m_Slots.Add(InventoryItem.Empty);
                    }
                }
            }

            m_Slots.OnListChanged += HandleListChanged;
        }

        public override void OnNetworkDespawn()
        {
            m_Slots.OnListChanged -= HandleListChanged;
            base.OnNetworkDespawn();
        }

        private void HandleListChanged(NetworkListEvent<InventoryItem> evt)
        {
            // Wir interessieren uns nur fuer Slot-Mutationen — Add/Remove gibt es
            // im Steady-State nicht (Liste hat fest MaxSlots Eintraege).
            if (evt.Type == NetworkListEvent<InventoryItem>.EventType.Value && SlotChanged != null)
            {
                SlotChanged(evt.Index, evt.Value);
            }
        }

        // -------------------------------------------------------------------------
        // Server-API (autoritativ)
        // -------------------------------------------------------------------------

        /// <summary>
        /// Owner-Client-Einstieg fuer <c>/give</c>. Schickt eine ServerRpc, der
        /// Server validiert das Template und versucht das Item in die Slot-Liste
        /// zu legen. Antwort kommt implizit ueber die NetworkList-Aenderung.
        /// Spielleiter-Kommando: der Server fuehrt es nur fuer eine ausreichende Zugriffsstufe aus
        /// (<see cref="CommandAccessRules"/>).
        /// </summary>
        [ServerRpc]
        public void RequestGiveServerRpc(int templateId, int count, ServerRpcParams rpc = default)
        {
            if (!TryGetComponent(out PlayerIdentity identity) || !identity.ServerAuthorize(CommandAccessRules.Give))
            {
                return;
            }
            if (count <= 0)
            {
                return;
            }
            TryAddItemServer(templateId, count);
        }

        /// <summary>
        /// Server-API: leert <paramref name="count"/> Stueck aus dem Slot. Wenn
        /// danach Count &lt;= 0, wird der Slot auf <see cref="InventoryItem.Empty"/>
        /// gesetzt. Owner ruft via <see cref="RequestRemoveSlotServerRpc"/>.
        /// </summary>
        public bool TryRemoveAtServer(int slotIndex, int count)
        {
            if (!IsServer || count <= 0 || slotIndex < 0 || slotIndex >= m_Slots.Count)
            {
                return false;
            }
            InventoryItem cur = m_Slots[slotIndex];
            if (cur.IsEmpty || cur.Count < count)
            {
                return false;
            }
            int newCount = cur.Count - count;
            // Phase 19: Instance erhalten, nicht aus TemplateId neu bauen
            // (sonst gehen Rarity/Affixe bei Stack-Decrement verloren).
            m_Slots[slotIndex] = newCount > 0 ? new InventoryItem(cur.Instance, newCount) : InventoryItem.Empty;
            return true;
        }

        [ServerRpc]
        public void RequestRemoveSlotServerRpc(int slotIndex, int count, ServerRpcParams rpc = default)
        {
            TryRemoveAtServer(slotIndex, count);
        }

        /// <summary>
        /// Server-API: legt <paramref name="count"/> Stueck von <paramref name="instance"/> ab
        /// (<see cref="InventoryStacking"/>: erst gleiche Stapel auffuellen, dann leere Slots).
        /// </summary>
        /// <param name="instance">Fertige Instanz inklusive Rarity und Affixen.</param>
        /// <param name="count">Stueckzahl.</param>
        /// <returns>Untergebrachte Stueckzahl; kleiner als <paramref name="count"/>, wenn das Inventar voll ist.</returns>
        public int AddServer(ItemInstance instance, int count)
        {
            if (!IsServer || instance.IsEmpty || count <= 0)
            {
                return 0;
            }
            ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(instance.TemplateId);
            if (template == null)
            {
                Debug.LogWarning($"[PlayerInventory] AddServer: unbekanntes Template {instance.TemplateId}");
                return 0;
            }
            int slotCount = Count;
            int added = AddToScratch(instance, count, template);
            for (int i = 0; i < slotCount; i++)
            {
                if (!m_Scratch[i].Equals(m_Slots[i]))
                {
                    m_Slots[i] = m_Scratch[i];
                }
            }
            return added;
        }

        /// <summary>
        /// Server-API: Stueckzahl von <paramref name="instance"/>, die <see cref="AddServer"/> jetzt
        /// unterbringen wuerde, ohne etwas zu aendern. Fuer Kaeufe, die ganz oder gar nicht gelten.
        /// </summary>
        /// <param name="instance">Fertige Instanz inklusive Rarity und Affixen.</param>
        /// <param name="count">Stueckzahl.</param>
        public int RoomFor(ItemInstance instance, int count)
        {
            if (!IsServer || instance.IsEmpty || count <= 0)
            {
                return 0;
            }
            ItemTemplate template = ItemCatalogLoader.GetTemplateOrNull(instance.TemplateId);
            return template != null ? AddToScratch(instance, count, template) : 0;
        }

        /// <summary>Kopiert die nutzbaren Slots in den Scratch-Puffer und legt das Item dort ab.</summary>
        private int AddToScratch(ItemInstance instance, int count, ItemTemplate template)
        {
            int slotCount = Count;
            if (m_Scratch == null || m_Scratch.Length < slotCount)
            {
                m_Scratch = new InventoryItem[m_Slots.Count];
            }
            for (int i = 0; i < slotCount; i++)
            {
                m_Scratch[i] = m_Slots[i];
            }
            return InventoryStacking.Add(m_Scratch, slotCount, instance, count, template.IsStackable ? template.StackCount : 1);
        }

        /// <summary>Server-API: Anzahl leerer Slots.</summary>
        public int CountEmptySlots()
        {
            int empty = 0;
            int slotCount = Count;
            for (int i = 0; i < slotCount; i++)
            {
                if (m_Slots[i].IsEmpty)
                {
                    empty++;
                }
            }
            return empty;
        }

        // -------------------------------------------------------------------------
        // Server-API fuer Equipment-Move-Semantik (Phase 16B)
        // -------------------------------------------------------------------------

        /// <summary>
        /// Server-API: erzeugt <paramref name="count"/> Stueck des Templates (Rarity folgt der
        /// Template-Quality, anlegbare Items rollen je Stueck ihre Affixe) und legt sie ueber
        /// <see cref="AddServer"/> ab. Gibt <c>true</c> zurueck, sobald mindestens 1 Stueck
        /// untergebracht werden konnte; der Rest verfaellt.
        /// </summary>
        public bool TryAddItemServer(int templateId, int count)
        {
            if (!IsServer || count <= 0 || templateId <= 0)
            {
                return false;
            }
            if (!ItemCatalogLoader.TryGetTemplate(templateId, out ItemTemplate template) || template == null)
            {
                Debug.LogWarning($"[PlayerInventory] TryAddItemServer: unbekanntes Template {templateId}");
                return false;
            }
            if (template.IsStackable)
            {
                return AddServer(ItemFactory.CreateNew(templateId), count) > 0;
            }
            int added = 0;
            for (int i = 0; i < count && AddServer(ItemFactory.CreateNew(templateId), 1) > 0; i++)
            {
                added++;
            }
            return added > 0;
        }

        /// <summary>
        /// Server-API: index des ersten leeren Slots oder -1. Wird vom
        /// Equipment-Pfad benoetigt, um vor einem Equip-Versuch zu pruefen ob
        /// ein bereits ausgeruestetes Item zurueck ins Inventar passt (Swap-Case).
        /// </summary>
        public int FindFirstEmptySlot()
        {
            int slotCount = Count;
            for (int i = 0; i < slotCount; i++)
            {
                if (m_Slots[i].IsEmpty)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// Server-API (Phase 19): legt eine fertig gerollte
        /// <see cref="ItemInstance"/> in den ersten freien Slot. Macht KEIN
        /// Stack-Merge — Equipment-Items sind nicht stackable und jede
        /// Instanz hat ihren eigenen Affix-Roll. Gibt <c>false</c> zurueck,
        /// wenn das Inventar voll ist.
        /// <para>
        /// Hauptaufrufer: <c>PlayerEquipment.TryUnequipServer</c> — legt das
        /// gerade ausgeruestete Item samt Affixen zurueck ins Inventar.
        /// </para>
        /// </summary>
        public bool TryAddInstanceServer(ItemInstance instance)
        {
            if (!IsServer || instance.IsEmpty)
            {
                return false;
            }
            int slot = FindFirstEmptySlot();
            if (slot < 0)
            {
                return false;
            }
            m_Slots[slot] = new InventoryItem(instance, 1);
            return true;
        }

        /// <summary>
        /// Server-API: schreibt direkt in einen Slot der replizierten Liste (kein Stack-Merge, keine
        /// Pruefung gegen <see cref="Count"/>: der Aufrufer validiert den Index). Wird vom
        /// Equipment-Pfad fuer den 1:1-Swap genutzt (Equip aus Slot N → vorher ausgeruestetes Item
        /// zurueck in Slot N) und von <see cref="PlayerBags"/> beim Umlegen der Taschen-Abschnitte.
        /// Akzeptiert <see cref="InventoryItem.Empty"/> zum Loeschen.
        /// </summary>
        public bool TrySetSlotServer(int slotIndex, InventoryItem item)
        {
            if (!IsServer || slotIndex < 0 || slotIndex >= m_Slots.Count)
            {
                return false;
            }
            m_Slots[slotIndex] = item;
            return true;
        }
    }
}
