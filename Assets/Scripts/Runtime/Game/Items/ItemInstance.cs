using System;
using Unity.Netcode;

namespace Riftstorm.Game.Items
{
    /// <summary>
    /// Server-autoritative Roll-Daten fuer ein konkretes Item in einem
    /// <see cref="EquipSlot"/>. Der Template-Base (bis zu 4 Stats aus
    /// <c>_templates.json</c>) wird ueber <see cref="TemplateId"/> weiterhin
    /// per <c>ItemCatalogLoader</c> aufgeloest — diese Struktur traegt nur
    /// die *zusaetzlichen* Rolls: Rarity, bis zu sechs Affixe (Slots 0..2
    /// Prefixe, 3..5 Suffixe) und bis zu 4 Gems. Jedes Affix referenziert per
    /// Id eine Definition im <c>AffixCatalogLoader</c> und traegt einen 0..100
    /// Score, mit dem <see cref="ItemAffixStats"/> die Katalogwerte skaliert.
    /// <para>
    /// Wire-Size (Version 2): 1 + 4 + 1 + 1 (Affix-Maske) + 5 je belegtem
    /// Affix + 4*2 + 1 = <b>16 Byte</b> ohne Affix bis <b>46 Byte</b> mit
    /// sechs; unter dem 64-Byte-Budget fuer <see cref="NetworkList{T}"/>-Elemente.
    /// Version 1 (zwei Affixe mit 16-Bit-Ids, fest 21 Byte) wird weiterhin gelesen.
    /// </para>
    /// <para>
    /// <c>Empty</c> entspricht einem leeren Slot (TemplateId 0, Common,
    /// alle Affix-/Gem-Ids 0). PlayerEquipment haelt eine 13-grosse
    /// <c>NetworkList&lt;ItemInstance&gt;</c> parallel zur bestehenden
    /// <c>NetworkList&lt;int&gt;</c> mit dem TemplateId — die Instance-Liste
    /// ist der Single Source of Truth fuer Affix-Aggregation, der int-
    /// Liste-Spiegel bleibt fuer Backwards-Kompatibilitaet (CharacterHUD,
    /// PlayerCombat-Bridge, Inventory-Swap).
    /// </para>
    /// </summary>
    public struct ItemInstance : INetworkSerializable, IEquatable<ItemInstance>
    {
        /// <summary>Format-Version, die geschrieben wird; wird mitserialisiert.</summary>
        public const byte CurrentVersion = 2;

        /// <summary>Format mit zwei Affixen (Prefix, Suffix) und 16-Bit-Affix-Ids.</summary>
        public const byte TwoAffixVersion = 1;

        /// <summary>Wire-Versionstag (immer <see cref="CurrentVersion"/> beim Erzeugen).</summary>
        public byte Version;

        /// <summary>Item-Template-Id (1:1 zum bestehenden <c>NetworkList&lt;int&gt; m_EquippedTemplates</c>). 0 = leerer Slot.</summary>
        public int TemplateId;

        /// <summary>Gerollte Rarity, abgeleitet aus der Template-Qualitaet (<see cref="ItemQuality.ToRarity"/>).</summary>
        public ItemRarity Rarity;

        private int m_Affix0Id;
        private int m_Affix1Id;
        private int m_Affix2Id;
        private int m_Affix3Id;
        private int m_Affix4Id;
        private int m_Affix5Id;
        private byte m_Affix0Score;
        private byte m_Affix1Score;
        private byte m_Affix2Score;
        private byte m_Affix3Score;
        private byte m_Affix4Score;
        private byte m_Affix5Score;

        /// <summary>Gem-Affix-Id Socket 0 — 0 = leerer Socket.</summary>
        public ushort Gem0Id;

        /// <summary>Gem-Affix-Id Socket 1.</summary>
        public ushort Gem1Id;

        /// <summary>Gem-Affix-Id Socket 2.</summary>
        public ushort Gem2Id;

        /// <summary>Gem-Affix-Id Socket 3.</summary>
        public ushort Gem3Id;

        /// <summary>
        /// Enchant-Level (0..N). Wirkt als globaler Bonus-Multiplikator auf
        /// Affix-Werte (z. B. +5% pro Level). Heute nur Daten — die
        /// Verrechnung passiert spaeter in <c>ItemRoller</c>/<c>PlayerStats</c>.
        /// </summary>
        public byte EnchantLevel;

        /// <summary>Leerer Slot — TemplateId 0.</summary>
        public static readonly ItemInstance Empty = default;

        /// <summary>True, wenn dieser Slot leer ist (TemplateId &lt;= 0).</summary>
        public readonly bool IsEmpty => TemplateId <= 0;

        /// <summary>Anzahl belegter Affix-Slots.</summary>
        public readonly int AffixCount
        {
            get
            {
                int count = 0;
                for (int slot = 0; slot < RarityRules.MaxAffixSlots; slot++)
                {
                    count += GetAffix(slot).id != 0 ? 1 : 0;
                }
                return count;
            }
        }

        /// <summary>
        /// Liest den Affix-Eintrag (Id, Score 0..100) eines Slots: 0..2 sind Prefixe, 3..5
        /// Suffixe (<see cref="RarityRules.IsPrefixSlot"/>). Andere Indizes liefern (0, 0).
        /// </summary>
        public readonly (int id, byte score) GetAffix(int slotIndex) => slotIndex switch
        {
            0 => (m_Affix0Id, m_Affix0Score),
            1 => (m_Affix1Id, m_Affix1Score),
            2 => (m_Affix2Id, m_Affix2Score),
            3 => (m_Affix3Id, m_Affix3Score),
            4 => (m_Affix4Id, m_Affix4Score),
            5 => (m_Affix5Id, m_Affix5Score),
            _ => (0, (byte)0),
        };

        /// <summary>Belegt einen Affix-Slot; Id 0 leert ihn. Andere Indizes als 0..5 werden ignoriert.</summary>
        /// <param name="slotIndex">0..2 Prefix, 3..5 Suffix.</param>
        /// <param name="id">Affix-Entry oder 0.</param>
        /// <param name="score">Roll 0..100.</param>
        public void SetAffix(int slotIndex, int id, byte score)
        {
            byte kept = id != 0 ? score : (byte)0;
            switch (slotIndex)
            {
                case 0: m_Affix0Id = id; m_Affix0Score = kept; break;
                case 1: m_Affix1Id = id; m_Affix1Score = kept; break;
                case 2: m_Affix2Id = id; m_Affix2Score = kept; break;
                case 3: m_Affix3Id = id; m_Affix3Score = kept; break;
                case 4: m_Affix4Id = id; m_Affix4Score = kept; break;
                case 5: m_Affix5Id = id; m_Affix5Score = kept; break;
            }
        }

        /// <summary>Liest die Gem-Affix-Id fuer Socket 0..3. Andere Indizes liefern 0.</summary>
        public readonly ushort GetGem(int socketIndex) => socketIndex switch
        {
            0 => Gem0Id,
            1 => Gem1Id,
            2 => Gem2Id,
            3 => Gem3Id,
            _ => (ushort)0,
        };

        /// <summary>
        /// Initialisiert eine Common-Instanz nur mit TemplateId (keine
        /// Affixe, keine Gems). Convenience fuer Default-Loadout und
        /// nicht-rollende Pfade (Quest-Items, Reagents).
        /// </summary>
        public static ItemInstance FromTemplate(int templateId) => new()
        {
            Version = CurrentVersion,
            TemplateId = templateId,
            Rarity = ItemRarity.Common,
        };

        /// <inheritdoc/>
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Version);
            serializer.SerializeValue(ref TemplateId);
            byte rarity = (byte)Rarity;
            serializer.SerializeValue(ref rarity);
            if (serializer.IsReader)
            {
                Rarity = (ItemRarity)rarity;
            }
            if (serializer.IsReader && Version == TwoAffixVersion)
            {
                ReadTwoAffixLayout(serializer);
            }
            else
            {
                SerializeAffixes(serializer);
            }
            serializer.SerializeValue(ref Gem0Id);
            serializer.SerializeValue(ref Gem1Id);
            serializer.SerializeValue(ref Gem2Id);
            serializer.SerializeValue(ref Gem3Id);
            serializer.SerializeValue(ref EnchantLevel);
        }

        private void SerializeAffixes<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            byte mask = 0;
            for (int slot = 0; slot < RarityRules.MaxAffixSlots; slot++)
            {
                mask |= (byte)(GetAffix(slot).id != 0 ? 1 << slot : 0);
            }
            serializer.SerializeValue(ref mask);
            for (int slot = 0; slot < RarityRules.MaxAffixSlots; slot++)
            {
                (int id, byte score) = GetAffix(slot);
                if ((mask & (1 << slot)) != 0)
                {
                    serializer.SerializeValue(ref id);
                    serializer.SerializeValue(ref score);
                }
                else
                {
                    id = 0;
                    score = 0;
                }
                if (serializer.IsReader)
                {
                    SetAffix(slot, id, score);
                }
            }
        }

        private void ReadTwoAffixLayout<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            ushort prefixId = 0;
            byte prefixScore = 0;
            ushort suffixId = 0;
            byte suffixScore = 0;
            serializer.SerializeValue(ref prefixId);
            serializer.SerializeValue(ref prefixScore);
            serializer.SerializeValue(ref suffixId);
            serializer.SerializeValue(ref suffixScore);
            for (int slot = 0; slot < RarityRules.MaxAffixSlots; slot++)
            {
                SetAffix(slot, 0, 0);
            }
            SetAffix(0, prefixId, prefixScore);
            SetAffix(RarityRules.FirstSuffixSlot, suffixId, suffixScore);
            Version = CurrentVersion;
        }

        /// <inheritdoc/>
        public readonly bool Equals(ItemInstance other) =>
            Version == other.Version
            && TemplateId == other.TemplateId
            && Rarity == other.Rarity
            && m_Affix0Id == other.m_Affix0Id && m_Affix0Score == other.m_Affix0Score
            && m_Affix1Id == other.m_Affix1Id && m_Affix1Score == other.m_Affix1Score
            && m_Affix2Id == other.m_Affix2Id && m_Affix2Score == other.m_Affix2Score
            && m_Affix3Id == other.m_Affix3Id && m_Affix3Score == other.m_Affix3Score
            && m_Affix4Id == other.m_Affix4Id && m_Affix4Score == other.m_Affix4Score
            && m_Affix5Id == other.m_Affix5Id && m_Affix5Score == other.m_Affix5Score
            && Gem0Id == other.Gem0Id
            && Gem1Id == other.Gem1Id
            && Gem2Id == other.Gem2Id
            && Gem3Id == other.Gem3Id
            && EnchantLevel == other.EnchantLevel;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is ItemInstance other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            // HashCode.Combine erlaubt max 8 Argumente — in Runden falten.
            int head = HashCode.Combine(Version, TemplateId, (byte)Rarity, EnchantLevel, Gem0Id, Gem1Id, Gem2Id, Gem3Id);
            int ids = HashCode.Combine(m_Affix0Id, m_Affix1Id, m_Affix2Id, m_Affix3Id, m_Affix4Id, m_Affix5Id);
            int scores = HashCode.Combine(m_Affix0Score, m_Affix1Score, m_Affix2Score, m_Affix3Score, m_Affix4Score, m_Affix5Score);
            return HashCode.Combine(head, ids, scores);
        }

        /// <inheritdoc/>
        public static bool operator ==(ItemInstance left, ItemInstance right) => left.Equals(right);

        /// <inheritdoc/>
        public static bool operator !=(ItemInstance left, ItemInstance right) => !left.Equals(right);
    }
}
