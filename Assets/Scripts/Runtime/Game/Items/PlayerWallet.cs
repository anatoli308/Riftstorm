using System;
using Unity.Netcode;
using UnityEngine;

namespace Riftstorm.Game.Items
{
    /// <summary>Validation of changes to a gold balance.</summary>
    public static class GoldRules
    {
        /// <summary>Largest balance a player can hold.</summary>
        public const int MaxGold = 999_999_999;

        /// <summary>
        /// Adds <paramref name="amount"/> to <paramref name="balance"/>, capped at <see cref="MaxGold"/>.
        /// Refuses amounts of 0 or less.
        /// </summary>
        public static bool TryAdd(int balance, int amount, out int newBalance)
        {
            newBalance = balance;
            if (amount <= 0)
            {
                return false;
            }
            newBalance = (int)Math.Min((long)balance + amount, MaxGold);
            return true;
        }

        /// <summary>
        /// Takes <paramref name="amount"/> from <paramref name="balance"/>. Refuses amounts of 0 or
        /// less and amounts above the balance.
        /// </summary>
        public static bool TrySpend(int balance, int amount, out int newBalance)
        {
            newBalance = balance;
            if (amount <= 0 || amount > balance)
            {
                return false;
            }
            newBalance = balance - amount;
            return true;
        }
    }

    /// <summary>
    /// Gold of a player. The server writes the balance; only the server and the owning client
    /// read it. Must sit on the PlayerCharacter prefab.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerWallet : NetworkBehaviour
    {
        private readonly NetworkVariable<int> m_Gold = new(
            value: 0,
            readPerm: NetworkVariableReadPermission.Owner,
            writePerm: NetworkVariableWritePermission.Server);

        /// <summary>Gold balance; 0 on clients that do not own the player.</summary>
        public int Gold => m_Gold.Value;

        /// <summary>Server and owner: the balance changed; arguments are the new balance and the difference.</summary>
        public event Action<int, int> GoldChanged;

        /// <summary>True when the balance covers <paramref name="amount"/>.</summary>
        /// <param name="amount">Price to check.</param>
        public bool CanAfford(int amount) => amount > 0 && amount <= m_Gold.Value;

        /// <summary>Server: adds gold. Returns <c>false</c> for amounts of 0 or less.</summary>
        /// <param name="amount">Gold to add.</param>
        public bool ServerAdd(int amount)
        {
            if (!IsServer || !GoldRules.TryAdd(m_Gold.Value, amount, out int balance))
            {
                return false;
            }
            m_Gold.Value = balance;
            return true;
        }

        /// <summary>Server: takes gold when the balance covers it; otherwise nothing changes.</summary>
        /// <param name="amount">Gold to spend.</param>
        public bool ServerTrySpend(int amount)
        {
            if (!IsServer || !GoldRules.TrySpend(m_Gold.Value, amount, out int balance))
            {
                return false;
            }
            m_Gold.Value = balance;
            return true;
        }

        /// <summary>Server: sets the balance of a saved character, clamped to 0..<see cref="GoldRules.MaxGold"/>.</summary>
        /// <param name="gold">Saved balance.</param>
        public void ServerRestore(int gold)
        {
            if (IsServer)
            {
                m_Gold.Value = Math.Clamp(gold, 0, GoldRules.MaxGold);
            }
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            m_Gold.OnValueChanged += OnGoldValueChanged;
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            m_Gold.OnValueChanged -= OnGoldValueChanged;
        }

        private void OnGoldValueChanged(int previous, int current)
        {
            GoldChanged?.Invoke(current, current - previous);
        }
    }
}
