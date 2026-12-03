namespace Riftstorm.Game.Vendors
{
    /// <summary>
    /// Owner side of the vendor trade: which vendor the player asked for and which one he trades
    /// with. The inventory asks <see cref="IsOpen"/> to sell instead of use; stock messages of a
    /// trade the player already closed are refused, so a late update cannot reopen the window. Pure.
    /// </summary>
    public sealed class VendorSession
    {
        private const ulong NoVendor = 0UL;

        private ulong m_AwaitedVendorId;

        /// <summary>Network object id of the vendor the player trades with; 0 while no trade is open.</summary>
        public ulong VendorId { get; private set; }

        /// <summary>True while the player trades with a vendor.</summary>
        public bool IsOpen => VendorId != NoVendor;

        /// <summary>The player asked the server for the goods of <paramref name="vendorId"/>.</summary>
        /// <param name="vendorId">Network object id of the vendor NPC.</param>
        public void NoteRequested(ulong vendorId)
        {
            m_AwaitedVendorId = vendorId;
        }

        /// <summary>
        /// Decides about a stock message: it counts when it answers the last request or updates the
        /// open trade, and it makes <paramref name="vendorId"/> the open trade.
        /// </summary>
        /// <param name="vendorId">Vendor the message is about.</param>
        /// <returns>False for a message nobody waits for.</returns>
        public bool Accept(ulong vendorId)
        {
            if (vendorId == NoVendor || (vendorId != VendorId && vendorId != m_AwaitedVendorId))
            {
                return false;
            }
            if (vendorId == m_AwaitedVendorId)
            {
                m_AwaitedVendorId = NoVendor;
            }
            VendorId = vendorId;
            return true;
        }

        /// <summary>Ends the trade and forgets a request that is still under way.</summary>
        public void Close()
        {
            VendorId = NoVendor;
            m_AwaitedVendorId = NoVendor;
        }
    }
}
