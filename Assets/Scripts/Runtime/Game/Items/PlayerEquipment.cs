using System;
using Riftstorm.Game.Combat;
using Riftstorm.Game.Progression;
using Riftstorm.Gameplay.Combat;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Items
{
[DisallowMultipleComponent]

    /// <summary>
    /// Server-autoritatives Equipment des Spielers — eine
    /// <see cref="NetworkList{T}"/> aus Template-Entries (0 = leer), indiziert
    /// per <see cref="EquipSlot"/>. Index 0 (<c>None</c>) ist reserviert und
    /// bleibt unbenutzt; die echten Slots laufen von 1..11.
    ///
    /// <para>
    /// Move-Semantik: Equip aus Inventar konsumiert den Inventory-Slot
    /// (vorhandenes Equipment-Item wandert in den gleichen Slot zurueck —
    /// 1:1-Swap). Unequip legt das Item ueber
    /// <see cref="PlayerInventory.TryAddItemServer(int,int)"/> zurueck. Keine
    /// Item-Duplikation, alle Schreibwege server-only via
    /// <see cref="ServerRpcAttribute"/>.
    /// </para>
    /// <para>
    /// Bridge zu <see cref="PlayerCombat"/>: Aenderungen an
    /// <see cref="EquipSlot.MainHand"/>, <see cref="EquipSlot.Offhand"/> und
    /// <see cref="EquipSlot.Ranged"/> werden server-seitig in die bestehenden
    /// String-Id-Pfade (<c>Server_ApplyWeaponFromTemplate</c> /
    /// <c>Server_ApplyOffhandFromTemplate</c>) gespiegelt. So bleibt der
    /// WeaponCatalog/OffhandCatalog die Quelle der Combat-Mechanik, waehrend
    /// die ItemCatalog-Entries die kanonische "was steckt im Slot"-Wahrheit
    /// werden.
    /// </para>
    /// <para>
    /// Komponenten-Lifecycle: muss als <c>NetworkBehaviour</c> auf dem
    /// PlayerCharacter-Prefab liegen (Drag&amp;Drop im Inspector), weil
    /// Netcode-Replikation nur fuer Komponenten greift, die vor dem
    /// Network-Spawn auf dem Prefab existieren.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerCombat))]
    public sealed class PlayerEquipment : NetworkBehaviour
    {
        /// <summary>Anzahl echter Equip-Slots (1..12). Index 0 ist <see cref="EquipSlot.None"/> und ungenutzt.</summary>
        public const int SlotCount = 12;

        /// <summary>Interne Listenlaenge inklusive reservierter Index 0.</summary>
        private const int k_ListLength = SlotCount + 1;

        private readonly NetworkList<int> m_EquippedTemplates = new(
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        /// <summary>
        /// Parallel zu <see cref="m_EquippedTemplates"/> indizierte Instanz-Daten
        /// (Rarity + Affix-Slots + Gem-Sockets + Quality-Scores). Identische
        /// Laenge und Index-Mapping; Index 0 ist reserviert
        /// (<see cref="EquipSlot.None"/>) und enthaelt immer
        /// <see cref="ItemInstance.Empty"/>. Jede Schreiboperation auf einen
        /// Slot MUSS beide Listen aktualisieren — kanalisiert ueber
        /// <see cref="SetSlotServer"/> / <see cref="ClearSlotServer"/>.
        /// <para>
        /// Bewusst zweite Liste statt komplettes Schema in einer einzigen
        /// <c>NetworkList&lt;ItemInstance&gt;</c>: <see cref="GetEquipped"/>
        /// und der HUD-/Combat-Pfad sind heute auf Template-Ids gebaut und
        /// bleiben unveraendert lesbar. Phase 19 wird, wenn Inventory ebenfalls
        /// auf Instanzen lebt, die Trennung wieder kollabieren koennen.
        /// </para>
        /// </summary>
        private readonly NetworkList<ItemInstance> m_EquipInstances = new(
            readPerm: NetworkVariableReadPermission.Everyone,
            writePerm: NetworkVariableWritePermission.Server);

        private PlayerInventory m_Inventory;
        private PlayerCombat m_Combat;
        private PlayerProgression m_Progression;
        private PlayerItemActions m_Actions;
        private WeaponCatalogLoader m_WeaponCatalogLoader;

        /// <summary>
        /// Feuert auf jedem Peer, sobald sich der Inhalt eines Slots aendert.
        /// Payload: <c>(slot, newTemplateId)</c>; <c>newTemplateId == 0</c>
        /// bedeutet leerer Slot. UI-/Stats-Konsumenten sollten den alten Wert
        /// selbst zwischen-cachen wenn benoetigt — Netcode liefert hier nur
        /// das neue Value-Diff.
        /// </summary>
        public event Action<EquipSlot, int> EquipChanged;

        // -------------------------------------------------------------------------
        // Lese-API
        // -------------------------------------------------------------------------

        /// <summary>Template-Entry im angegebenen Slot, oder 0 wenn leer / out-of-range.</summary>
        public int GetEquipped(EquipSlot slot)
        {
            int idx = (int)slot;
            if (idx <= 0 || idx >= m_EquippedTemplates.Count)
            {
                return 0;
            }
            return m_EquippedTemplates[idx];
        }

        /// <summary>
        /// Liefert die vollstaendige <see cref="ItemInstance"/> im angegebenen
        /// Slot (inkl. Rarity, Affix-Ids und Scores). Bei leerem oder
        /// out-of-range Slot wird <see cref="ItemInstance.Empty"/> zurueckgegeben.
        /// Hauptkonsument: <c>PlayerStats</c> fuer die Affix-Aggregation.
        /// </summary>
        public ItemInstance GetEquippedInstance(EquipSlot slot)
        {
            int idx = (int)slot;
            if (idx <= 0 || idx >= m_EquipInstances.Count)
            {
                return ItemInstance.Empty;
            }
            return m_EquipInstances[idx];
        }

        /// <summary>True wenn der Slot mindestens einen gueltigen Template-Eintrag haelt.</summary>
        public bool IsEquipped(EquipSlot slot) => GetEquipped(slot) > 0;

        // -------------------------------------------------------------------------
        // Lifecycle
        // -------------------------------------------------------------------------

        private void Awake()
        {
            // Komponenten am selben GameObject — beide MUESSEN auf dem Prefab
            // liegen, sonst kann Netcode sie nicht synchron spawnen.
            m_Inventory = GetComponent<PlayerInventory>();
            m_Combat = GetComponent<PlayerCombat>();
            m_Progression = GetComponent<PlayerProgression>();
            m_Actions = GetComponent<PlayerItemActions>();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsServer && m_EquippedTemplates.Count == 0)
            {
                // Index 0..12; Index 0 (EquipSlot.None) ist reserviert und bleibt 0 / Empty.
                for (int i = 0; i < k_ListLength; i++)
                {
                    m_EquippedTemplates.Add(0);
                    m_EquipInstances.Add(ItemInstance.Empty);
                }
            }

            m_EquippedTemplates.OnListChanged += HandleListChanged;

            if (!IsServer)
            {
                // Client: NGO synchronisiert die NetworkList VOR OnNetworkSpawn,
                // OnListChanged feuert daher fuer die Initial-Sync nicht.
                // Wir holen das hier nach, damit PlayerStats/CharacterHUD den
                // initialen Equip-State sehen (sonst bleiben Equipment-Boni
                // client-seitig auf 0 und das HUD zeigt nur die Base-Stats).
                for (int i = 1; i <= SlotCount; i++)
                {
                    int templateId = m_EquippedTemplates[i];
                    if (templateId != 0)
                    {
                        EquipChanged?.Invoke((EquipSlot)i, templateId);
                    }
                }
            }
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            m_EquippedTemplates.OnListChanged -= HandleListChanged;
            base.OnNetworkDespawn();
        }

        private void HandleListChanged(NetworkListEvent<int> evt)
        {
            if (evt.Type != NetworkListEvent<int>.EventType.Value)
            {
                return;
            }
            if (evt.Index <= 0 || evt.Index > SlotCount)
            {
                return;
            }

            EquipSlot slot = (EquipSlot)evt.Index;
            EquipChanged?.Invoke(slot, evt.Value);

            // Server-Bridge in die bestehenden Combat-Pfade (WeaponCatalog /
            // OffhandCatalog). Reine Visuals/HUD-Konsumenten haengen sich am
            // EquipChanged-Event auf — kein direkter NetVar-Zugriff von aussen.
            if (IsServer)
            {
                ApplyServerSideBridge(slot, evt.Value);
            }
        }

        // -------------------------------------------------------------------------
        // Server-API
        // -------------------------------------------------------------------------

        /// <summary>
        /// Owner-Einstieg fuer <c>/equip &lt;inventorySlot&gt;</c>. Server
        /// validiert (Spawned, Slot in Range, Template equippable), zieht das
        /// Item aus dem Inventar in den passenden Equip-Slot und stoesst ggf.
        /// zurueck-zu-tauschende Items 1:1 in den freigewordenen Inventory-Slot.
        /// </summary>
        [ServerRpc]
        public void RequestEquipFromInventoryServerRpc(int inventoryIndex, ServerRpcParams rpc = default)
        {
            TryEquipFromInventoryServer(inventoryIndex);
        }

        /// <summary>
        /// Owner-Einstieg fuer <c>/unequip &lt;slot&gt;</c>. Server legt das
        /// aktuell ausgeruestete Item ueber den regulaeren Add-Pfad zurueck
        /// ins Inventar; wenn voll, bleibt das Item ausgeruestet.
        /// </summary>
        [ServerRpc]
        public void RequestUnequipServerRpc(EquipSlot slot, ServerRpcParams rpc = default)
        {
            TryUnequipServer(slot);
        }

        /// <summary>
        /// Direkter Server-Pfad ohne RPC — fuer interne Aufrufer (Tests,
        /// AI-Loadout-Init, Phase-16C-Stat-Aggregator). Move-Semantik
        /// identisch zur <see cref="RequestEquipFromInventoryServerRpc"/>.
        /// </summary>
        public bool TryEquipFromInventoryServer(int inventoryIndex)
        {
            if (!IsServer || m_Inventory == null)
            {
                return false;
            }

            InventoryItem invItem = m_Inventory.GetSlot(inventoryIndex);
            if (invItem.IsEmpty)
            {
                return false;
            }

            if (!ItemCatalogLoader.TryGetTemplate(invItem.TemplateId, out ItemTemplate template) || template == null)
            {
                Debug.LogWarning($"[PlayerEquipment] Equip: unbekanntes Template {invItem.TemplateId} in Slot {inventoryIndex}");
                return false;
            }

            if (!template.IsEquippable)
            {
                Debug.LogWarning($"[PlayerEquipment] Equip: Template {invItem.TemplateId} ist nicht equippable (EquipType=0).");
                return false;
            }

            EquipSlot target = ResolveTargetSlot(template);
            if (target == EquipSlot.None)
            {
                Debug.LogWarning($"[PlayerEquipment] Equip: Template {invItem.TemplateId} hat ungueltigen EquipType={template.EquipType}.");
                return false;
            }

            ItemRequirementResult requirement = ItemRequirementRules.Check(template, CharacterLevel);
            if (requirement != ItemRequirementResult.Ok)
            {
                Notify(ItemRequirementRules.Message(requirement, template));
                return false;
            }
            if (m_Combat != null && !m_Combat.ServerAcceptsEquipment(target, template))
            {
                Notify(EquipRules.CannotUseMessage);
                return false;
            }

            int targetIndex = (int)target;
            int previouslyEquipped = m_EquippedTemplates[targetIndex];
            ItemInstance previousInstance = m_EquipInstances[targetIndex];

            // Source-Parity: Zweihaender belegt MainHand + raeumt Offhand/Ranged. Alles oder nichts:
            // passt nicht beides ins Inventar, bleibt die Ausruestung unveraendert.
            bool isTwoHandedWeapon = target == EquipSlot.MainHand && ResolveIsTwoHanded(template);
            if (isTwoHandedWeapon)
            {
                int toStash = (IsEquipped(EquipSlot.Offhand) ? 1 : 0) + (IsEquipped(EquipSlot.Ranged) ? 1 : 0);
                bool sourceSlotBecomesFree = previouslyEquipped <= 0 && invItem.Count == 1;
                if (!EquipRules.TwoHandedStashFits(toStash, m_Inventory.CountEmptySlots(), sourceSlotBecomesFree))
                {
                    Notify(EquipRules.NoRoomMessage);
                    return false;
                }
            }

            // 1) Item aus Inventory-Slot entfernen.
            if (!m_Inventory.TryRemoveAtServer(inventoryIndex, 1))
            {
                return false;
            }

            // 2) Vorher ausgeruestetes Item samt Affixen 1:1 in den jetzt leeren Inventory-Slot.
            if (previouslyEquipped > 0)
            {
                m_Inventory.TrySetSlotServer(inventoryIndex, new InventoryItem(previousInstance, 1));
            }
            if (isTwoHandedWeapon)
            {
                StashEquippedToInventoryIfPresent(EquipSlot.Offhand);
                StashEquippedToInventoryIfPresent(EquipSlot.Ranged);
            }

            // 3) Neues Item in Equip-Slot schreiben — triggert OnListChanged → Bridge. Slots ohne
            //    Roll-Daten bekommen eine Instanz nach Template-Quality.
            ItemInstance equipInstance = invItem.Instance;
            if (equipInstance.IsEmpty || equipInstance.TemplateId != invItem.TemplateId)
            {
                ulong seed = ItemRoller.MakeSeed(OwnerClientId, (ulong)invItem.TemplateId, (ulong)targetIndex);
                equipInstance = ItemFactory.Create(invItem.TemplateId, seed);
            }
            SetSlotServer(targetIndex, equipInstance);
            return true;
        }

        /// <summary>
        /// Server: legt eine neue Instanz direkt an, wenn ihr Slot frei ist und Level und
        /// Combat sie zulassen (Startausruestung). Das Inventar bleibt unberuehrt.
        /// </summary>
        /// <param name="instance">Fertige Instanz eines anlegbaren Items.</param>
        /// <returns><c>true</c>, wenn das Item jetzt ausgeruestet ist.</returns>
        public bool TryEquipNewServer(ItemInstance instance)
        {
            if (!IsServer || instance.IsEmpty
                || !ItemCatalogLoader.TryGetTemplate(instance.TemplateId, out ItemTemplate template) || template == null)
            {
                return false;
            }
            EquipSlot target = ResolveTargetSlot(template);
            if (target == EquipSlot.None || IsEquipped(target)
                || ItemRequirementRules.Check(template, CharacterLevel) != ItemRequirementResult.Ok)
            {
                return false;
            }
            bool blockedTwoHander = target == EquipSlot.MainHand && ResolveIsTwoHanded(template)
                && (IsEquipped(EquipSlot.Offhand) || IsEquipped(EquipSlot.Ranged));
            if (blockedTwoHander || (m_Combat != null && !m_Combat.ServerAcceptsEquipment(target, template)))
            {
                return false;
            }
            SetSlotServer((int)target, instance);
            return true;
        }

        /// <summary>
        /// Slot, in den ein Template gehoert; <see cref="EquipSlot.None"/>, wenn es nicht anlegbar ist.
        /// Ringe gehen in <see cref="EquipSlot.Ring2"/>, solange nur <see cref="EquipSlot.Ring1"/> belegt ist.
        /// </summary>
        private EquipSlot ResolveTargetSlot(ItemTemplate template)
        {
            EquipSlot target = template.IsEquippable ? template.EquipType.ToEquipSlot() : EquipSlot.None;
            if (target == EquipSlot.None || (int)target > SlotCount)
            {
                return EquipSlot.None;
            }
            if (target == EquipSlot.Ring1
                && m_EquippedTemplates[(int)EquipSlot.Ring1] > 0
                && m_EquippedTemplates[(int)EquipSlot.Ring2] == 0)
            {
                target = EquipSlot.Ring2;
            }
            return target;
        }

        private int CharacterLevel => m_Progression != null ? m_Progression.Level : int.MaxValue;

        private void Notify(string message)
        {
            if (m_Actions != null)
            {
                m_Actions.ServerNotify(message);
            }
        }

        /// <summary>
        /// Direkter Server-Pfad ohne RPC. Versucht das Item aus dem
        /// angegebenen Equip-Slot ins Inventar zurueckzulegen; gibt
        /// <c>false</c> wenn der Slot leer ist oder das Inventar voll war.
        /// </summary>
        public bool TryUnequipServer(EquipSlot slot)
        {
            if (!IsServer || m_Inventory == null)
            {
                return false;
            }
            int idx = (int)slot;
            if (idx <= 0 || idx > SlotCount)
            {
                return false;
            }

            int currentTemplate = m_EquippedTemplates[idx];
            if (currentTemplate <= 0)
            {
                return false;
            }

            // Phase 19: vollstaendige ItemInstance (Rarity + Affixe) ins
            // Inventar zurueckschieben; legacy TryAddItemServer-Pfad bleibt
            // fuer Stack-Consumables erhalten.
            ItemInstance instance = m_EquipInstances[idx];
            if (!m_Inventory.TryAddInstanceServer(instance))
            {
                Debug.LogWarning($"[PlayerEquipment] Unequip {slot}: Inventar voll — Item bleibt equippt.");
                return false;
            }

            ClearSlotServer(idx);
            return true;
        }

        /// <summary>Server: leert einen Equip-Slot, ohne das Item ins Inventar zu legen (Verlust beim Hardcore-Tod).</summary>
        /// <param name="slot">Equip-Slot.</param>
        /// <param name="instance">Das entfernte Item.</param>
        public bool TryTakeServer(EquipSlot slot, out ItemInstance instance)
        {
            int template = IsServer ? GetEquipped(slot) : 0;
            instance = template > 0 ? GetEquippedInstance(slot) : ItemInstance.Empty;
            if (template <= 0)
            {
                return false;
            }
            if (instance.IsEmpty)
            {
                instance = ItemInstance.FromTemplate(template);
            }
            ClearSlotServer((int)slot);
            return true;
        }

        // -------------------------------------------------------------------------
        // Internals
        // -------------------------------------------------------------------------

        /// <summary>
        /// Atomare Schreib-Operation auf einen Equip-Slot: aktualisiert beide
        /// parallelen NetworkLists. <paramref name="instance"/> muss bereits
        /// die finale Roll-Information enthalten; die Template-Id wird aus
        /// <see cref="ItemInstance.TemplateId"/> uebernommen, damit Liste #1
        /// und Liste #2 konsistent bleiben.
        /// </summary>
        private void SetSlotServer(int idx, ItemInstance instance)
        {
            m_EquipInstances[idx] = instance;
            m_EquippedTemplates[idx] = instance.TemplateId; // triggert OnListChanged + Bridge.
        }

        /// <summary>Schreibt beide Listen auf "leer" zurueck.</summary>
        private void ClearSlotServer(int idx)
        {
            m_EquipInstances[idx] = ItemInstance.Empty;
            m_EquippedTemplates[idx] = 0;
        }

        /// <summary>
        /// Verwendet die WeaponCatalog (Model-Bridge) um zu bestimmen, ob ein
        /// Item-Template als Zweihaender gilt. Faellt der Catalog/Model-Lookup
        /// fehl, defaulten wir auf <c>false</c> — lieber falsch einhaendig
        /// gefuehrt als Loot-vernichtende Equip-Abbruche.
        /// </summary>
        private bool ResolveIsTwoHanded(ItemTemplate template)
        {
            if (template == null || string.IsNullOrEmpty(template.Model) || template.Model == "0")
            {
                return false;
            }
            m_WeaponCatalogLoader ??= ServiceLocator.Get<WeaponCatalogLoader>();
            WeaponCatalog catalog = m_WeaponCatalogLoader?.GetCached();
            if (catalog == null)
            {
                return false;
            }
            if (!catalog.TryGet(template.Model, out WeaponDefinition weaponDef))
            {
                return false;
            }
            return weaponDef.IsTwoHanded;
        }

        /// <summary>
        /// Hilfs-Move fuer Zweihaender-Equip: vorhandenes Offhand/Ranged zuerst
        /// ins Inventar zurueck. Gibt <c>true</c> wenn der Slot leer war oder
        /// das Item untergebracht werden konnte.
        /// </summary>
        private bool StashEquippedToInventoryIfPresent(EquipSlot slot)
        {
            int idx = (int)slot;
            int current = m_EquippedTemplates[idx];
            if (current <= 0)
            {
                return true;
            }
            // Phase 19: Affix-Roll mitnehmen, nicht nur die Template-Id.
            ItemInstance instance = m_EquipInstances[idx];
            if (!m_Inventory.TryAddInstanceServer(instance))
            {
                return false;
            }
            ClearSlotServer(idx);
            return true;
        }

        /// <summary>
        /// Server-side Bridge: spiegelt Weapon/Shield/Ranged-Aenderungen in den
        /// bestehenden PlayerCombat-Pfad. Andere Slots haben aktuell keine
        /// Combat-Auswirkung — werden erst von <c>PlayerStats</c> (Phase 16B)
        /// und Visual-Layern (Phase 17) konsumiert.
        /// </summary>
        private void ApplyServerSideBridge(EquipSlot slot, int newTemplateId)
        {
            if (m_Combat == null)
            {
                return;
            }

            switch (slot)
            {
                case EquipSlot.MainHand:
                    m_Combat.Server_ApplyWeaponFromTemplate(newTemplateId);
                    break;
                case EquipSlot.Offhand:
                    m_Combat.Server_ApplyOffhandFromTemplate(newTemplateId);
                    break;
                case EquipSlot.Ranged:
                    // Source-Parity: Bows liegen im WeaponCatalog, nicht im
                    // OffhandCatalog. Eigener Bridge-Pfad, damit der Ranged-
                    // Slot in m_CurrentRangedId landet und Aimed Shot &Co. die
                    // korrekte Bogen-Definition aus CurrentRangedWeapon lesen.
                    m_Combat.Server_ApplyRangedFromTemplate(newTemplateId);
                    break;
            }
        }
    }
}
