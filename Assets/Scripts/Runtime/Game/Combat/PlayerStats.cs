using System;
using System.Collections.Generic;
using System.Text;
using Riftstorm.Game.Items;
using UnityEngine;

namespace Riftstorm.Game.Combat
{
    /// <summary>
    /// Stat-Ids. 1..24, 28..35 und 38 sind durch die Originaldaten belegt (Affix-Namen des
    /// Original-Generators, Gems, Spell-Masken, <c>player_desirable_stats</c>); 25..27, 36, 37
    /// und 39..41 nutzt kein Original-Datensatz. Ab 42 folgen
    /// Riftstorm-Stats. Die Werte sind die der Daten, damit
    /// JSON-Item-/Spell-Templates (<c>StatType1..4</c>, <c>equip_type</c>-Boni)
    /// ohne Mapping konsumiert werden koennen. <see cref="NumStats"/> ist der
    /// Sentinel ueber der hoechsten Id und keine echte Stat. Nicht jede Stat hat (noch) ein
    /// Base-Mapping in <see cref="UnitStats"/> — fehlende geben ueber
    /// <see cref="GetBase"/> 0 zurueck und fallen implizit auf Equipment-Boni.
    /// </summary>
    public enum StatId
    {
        /// <summary>Kein Stat / DB-Sentinel.</summary>
        None = 0,
        Mana = 1,
        Health = 2,
        ArmorValue = 3,
        Strength = 4,
        Agility = 5,
        Willpower = 6,
        Intelligence = 7,
        Courage = 8,
        Regeneration = 9,
        Meditate = 10,
        WeaponValue = 11,
        /// <summary>Alias auf <see cref="WeaponValue"/> (Source <c>MeleeValue</c>).</summary>
        MeleeValue = WeaponValue,
        MeleeCooldown = 12,
        RangedWeaponValue = 13,
        /// <summary>Alias auf <see cref="RangedWeaponValue"/> (Source <c>RangedValue</c>).</summary>
        RangedValue = RangedWeaponValue,
        RangedCooldown = 14,
        MeleeCritical = 15,
        RangedCritical = 16,
        SpellCritical = 17,
        DodgeRating = 18,
        BlockRating = 19,
        ParryRating = 20,
        ResistFrost = 21,
        ResistFire = 22,
        ResistShadow = 23,
        ResistHoly = 24,
        Bartering = 25,
        Lockpicking = 26,
        Perception = 27,
        StaffSkill = 28,
        MaceSkill = 29,
        AxesSkill = 30,
        SwordSkill = 31,
        RangedSkill = 32,
        DaggerSkill = 33,
        WandSkill = 34,
        ShieldSkill = 35,
        NpcMeleeSkill = 36,
        NpcRangedSkill = 37,
        ParryChanceBonus = 38,
        BlockChanceBonus = 39,
        DodgeChanceBonus = 40,
        Fortitude = 41,

        // Riftstorm-Stats ab 42. Die Stat-Masken der Auren sind 64 Bit breit (Bit = Id - 1), Ids bleiben <= 63.

        /// <summary>Physischer Schadensbonus; Strength traegt dazu bei.</summary>
        AttackPower = 42,
        /// <summary>Schadensbonus mit der Fernkampfwaffe; Agility traegt dazu bei.</summary>
        RangedPower = 43,
        /// <summary>Magischer Schadensbonus; Intelligence traegt dazu bei.</summary>
        SpellPower = 44,
        /// <summary>Heilbonus; Intelligence und Willpower tragen dazu bei.</summary>
        HealingPower = 45,
        /// <summary>Prozentpunkte auf den Crit-Faktor.</summary>
        CriticalDamage = 46,
        /// <summary>Prozentpunkte Trefferchance.</summary>
        HitRating = 47,

        // 48 und 49 bleiben frei: die Stat-Maske von Eye Gouge (Spell 59) traegt ihre Bits.

        /// <summary>Prozent schnellere Auto-Attacks.</summary>
        AttackSpeed = 50,
        /// <summary>Prozent kuerzere Zauberzeiten.</summary>
        CastSpeed = 51,
        /// <summary>Prozent kuerzere Spell-Cooldowns.</summary>
        CooldownReduction = 52,
        /// <summary>Prozent des direkten physischen Schadens als Leben.</summary>
        LifeSteal = 53,
        /// <summary>Prozent des direkten physischen Schadens als Mana.</summary>
        ManaSteal = 54,
        /// <summary>Flacher Schaden an Nahkampf-Angreifer.</summary>
        Thorns = 55,
        /// <summary>Prozent Bewegungstempo (Spieler).</summary>
        MoveSpeed = 56,
        /// <summary>Prozent bessere Gegenstands-Qualitaet.</summary>
        MagicFind = 57,
        /// <summary>Prozent mehr Gold.</summary>
        GoldFind = 58,
        /// <summary>Prozent mehr Erfahrung aus Kills.</summary>
        ExperienceBonus = 59,
        /// <summary>Resistenz gegen jede magische Schule; Courage traegt dazu bei.</summary>
        ResistAll = 60,
        /// <summary>Prozent mehr maximales Leben.</summary>
        HealthPercent = 61,
        /// <summary>Prozent mehr maximales Mana.</summary>
        ManaPercent = 62,
        /// <summary>Eins ueber der hoechsten Stat-Id (Sentinel, keine Stat).</summary>
        NumStats = 63,
    }
[DisallowMultipleComponent]

    /// <summary>
    /// Read-only Aggregator ueber <see cref="UnitStats"/> (Base) +
    /// <see cref="PlayerEquipment"/> (Item-Boni). Buffs/Auras kommen in
    /// Phase 17. Liegt als MonoBehaviour (nicht NetworkBehaviour) auf dem
    /// PlayerCharacter-Prefab; die replizierten Quellen sind UnitStats und
    /// PlayerEquipment — diese Klasse rechnet rein lokal pro Peer.
    ///
    /// <para>
    /// Lifecycle: rechnet die Equipment-Summe nur dann neu, wenn
    /// <see cref="PlayerEquipment.EquipChanged"/> feuert (event-driven, kein
    /// Polling). HUD/CombatFormulas haengen sich an <see cref="StatsChanged"/>.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(UnitStats))]
    [RequireComponent(typeof(PlayerEquipment))]
    public sealed class PlayerStats : MonoBehaviour
    {
        [Tooltip("Quelle der Basis-Werte. Wird in Awake auf das eigene GameObject aufgeloest, wenn leer.")]
        [SerializeField] private UnitStats m_BaseStats;

        [Tooltip("Quelle der Equipment-Boni. Wird in Awake auf das eigene GameObject aufgeloest, wenn leer.")]
        [SerializeField] private PlayerEquipment m_Equipment;

        /// <summary>
        /// Aggregierte Item-Boni je <see cref="StatId"/>. Wird komplett neu
        /// gebaut bei jedem <see cref="PlayerEquipment.EquipChanged"/>. Buffs
        /// sind in v1 nicht enthalten — TODO Phase 17.
        /// </summary>
        private readonly Dictionary<StatId, int> m_EquipmentSums = new();

        private static readonly Func<int, ItemAffix> s_FindAffix = ItemAffixStats.FindInCatalog;
        private Action<int, int> m_AccumulateStat;

        /// <summary>
        /// Feuert auf dem lokalen Peer, sobald die aggregierten Stats sich
        /// geaendert haben (Equip/Unequip oder spaeter Buff-Up/Down). HUDs
        /// koennen damit gezielt Bars/Tooltips refreshen.
        /// </summary>
        public event Action StatsChanged;

        private void Awake()
        {
            if (m_BaseStats == null)
            {
                m_BaseStats = GetComponent<UnitStats>();
            }
            if (m_Equipment == null)
            {
                m_Equipment = GetComponent<PlayerEquipment>();
            }
        }

        private void OnEnable()
        {
            if (m_Equipment != null)
            {
                m_Equipment.EquipChanged += OnEquipChanged;
            }
            RecomputeEquipmentSums();
        }

        private void OnDisable()
        {
            if (m_Equipment != null)
            {
                m_Equipment.EquipChanged -= OnEquipChanged;
            }
        }

        private void OnEquipChanged(EquipSlot _, int __)
        {
            RecomputeEquipmentSums();
        }

        // -------------------------------------------------------------------------
        // Lese-API
        // -------------------------------------------------------------------------

        /// <summary>Equipment-Bonus auf einen Stat (nur Item-Boni, keine Base, keine Buffs).</summary>
        public int GetEquipmentBonus(StatId stat) => m_EquipmentSums.TryGetValue(stat, out int v) ? v : 0;

        /// <summary>
        /// Basis-Wert aus <see cref="UnitStats"/> (Inspector-konfiguriert, ggf.
        /// per <c>UnitStats.ApplyBaseStats</c> ueberschrieben). Liest gezielt
        /// den rohen Feldwert (<see cref="UnitStats.GetRawStat"/>), damit kein
        /// Zyklus entsteht: die oeffentlichen <c>UnitStats</c>-Getter routen
        /// ihrerseits durch <see cref="GetTotal"/>, das wiederum <c>GetBase</c>
        /// aufruft. Stats ohne Feld in UnitStats geben 0 zurueck — der Aggregator
        /// faellt damit implizit auf den Equipment-Bonus zurueck.
        /// </summary>
        public int GetBase(StatId stat)
        {
            return m_BaseStats != null ? m_BaseStats.GetRawStat(stat) : 0;
        }

        /// <summary>Gesamtwert = Base + Equipment + Buffs (Buffs=0 in v1).</summary>
        public int GetTotal(StatId stat) => GetBase(stat) + GetEquipmentBonus(stat);

        /// <summary>Meldet geaenderte Basiswerte (Level, verteilte Punkte) ueber <see cref="StatsChanged"/>.</summary>
        public void NotifyBaseStatsChanged()
        {
            StatsChanged?.Invoke();
        }

        // -------------------------------------------------------------------------
        // Recompute
        // -------------------------------------------------------------------------

        /// <summary>
        /// Baut <see cref="m_EquipmentSums"/> neu auf, indem alle 11 Equip-Slots
        /// gelesen, das jeweilige <see cref="ItemTemplate"/> ueber den
        /// <see cref="ItemCatalogLoader"/> aufgeloest und die vier StatType/Value-
        /// Paare pro Template summiert werden. Source-Parity: Templates
        /// referenzieren bis zu 4 Statboni.
        /// </summary>
        public void RecomputeEquipmentSums()
        {
            m_EquipmentSums.Clear();

            if (m_Equipment == null)
            {
                StatsChanged?.Invoke();
                return;
            }

            int slotsRead = 0;
            int slotsWithItem = 0;
            int slotsResolved = 0;
            for (int slotIdx = 1; slotIdx <= PlayerEquipment.SlotCount; slotIdx++)
            {
                EquipSlot slot = (EquipSlot)slotIdx;
                int templateId = m_Equipment.GetEquipped(slot);
                slotsRead++;
                if (templateId <= 0)
                {
                    continue;
                }
                slotsWithItem++;
                if (!ItemCatalogLoader.TryGetTemplate(templateId, out ItemTemplate template) || template == null)
                {
                    Debug.LogWarning($"[PlayerStats] Recompute: Slot {slot} hat Template {templateId}, aber ItemCatalogLoader liefert null.");
                    continue;
                }
                slotsResolved++;
                AccumulateStat(template.StatType1, template.StatValue1);
                AccumulateStat(template.StatType2, template.StatValue2);
                AccumulateStat(template.StatType3, template.StatValue3);
                AccumulateStat(template.StatType4, template.StatValue4);
                AccumulateStat((int)StatId.ArmorValue, ItemBaseStats.ArmorOf(template));
                Debug.Log(
                    $"[PlayerStats] Recompute: Slot {slot} Template {templateId} -> "
                    + $"({template.StatType1}:{template.StatValue1}, {template.StatType2}:{template.StatValue2}, "
                    + $"{template.StatType3}:{template.StatValue3}, {template.StatType4}:{template.StatValue4})");

                // Affixe (Phase 18): zusaetzliche Stat-Boni aus den Rolls. Gems
                // bleiben fuer Phase 19 ausgespart (separates Schema in _gems.json).
                ItemInstance instance = m_Equipment.GetEquippedInstance(slot);
                ItemAffixStats.Accumulate(instance, s_FindAffix, m_AccumulateStat ??= AccumulateStat);
            }

            // Aggregierte Summen als kompakte Zeile loggen, damit auf einen Blick
            // sichtbar ist, ob die Equipment-Boni wirklich beim Aggregator
            // ankommen. Wird in Phase 17 / nach dem Debugging wieder entfernt.
            StringBuilder sums = new(64);
            foreach (KeyValuePair<StatId, int> kv in m_EquipmentSums)
            {
                if (sums.Length > 0) sums.Append(", ");
                sums.Append(kv.Key).Append('=').Append(kv.Value);
            }
            Debug.Log($"[PlayerStats] Recompute done (slots={slotsRead}, items={slotsWithItem}, resolved={slotsResolved}). Sums: [{sums}]");

            StatsChanged?.Invoke();
        }

        private void AccumulateStat(int statTypeId, int statValue)
        {
            if (statTypeId <= 0 || statValue == 0)
            {
                return;
            }
            StatId id = (StatId)statTypeId;
            if (m_EquipmentSums.TryGetValue(id, out int current))
            {
                m_EquipmentSums[id] = current + statValue;
            }
            else
            {
                m_EquipmentSums[id] = statValue;
            }
        }

    }
}
