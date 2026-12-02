using Riftstorm.Gameplay.Combat;
using Tolik.Riftstorm.Runtime.ApplicationLifecycle;

namespace Riftstorm.Game.Combat
{
    public sealed partial class PlayerCombat
    {
        private OffhandDefinition m_ResolvedOffhand;
        private bool m_OffhandResolved;

        /// <summary>
        /// Definition der ausgeruesteten Offhand aus <c>combat/offhand_items.json</c> oder
        /// <c>null</c> (leerer Slot, Katalog noch nicht geladen). Auf jedem Peer lesbar;
        /// <see cref="UnitStats"/> leitet daraus Schild und Block-Chance ab.
        /// </summary>
        public OffhandDefinition CurrentOffhand
        {
            get
            {
                if (!m_OffhandResolved)
                {
                    ResolveOffhand();
                }
                return m_ResolvedOffhand;
            }
        }

        /// <summary>Verwirft die aufgeloeste Offhand, wenn der Slot wechselt.</summary>
        private void InvalidateResolvedOffhand()
        {
            m_ResolvedOffhand = null;
            m_OffhandResolved = false;
        }

        private void ResolveOffhand()
        {
            m_ResolvedOffhand = null;
            if (m_CurrentOffhandId.Value.Length == 0)
            {
                m_OffhandResolved = true;
                return;
            }
            m_OffhandCatalogLoader ??= ServiceLocator.Get<OffhandCatalogLoader>();
            OffhandCatalog catalog = m_OffhandCatalogLoader?.GetCached();
            // Ohne Katalog bleibt die Aufloesung offen und wird beim naechsten Zugriff wiederholt.
            if (catalog == null)
            {
                return;
            }
            m_ResolvedOffhand = catalog.Get(m_CurrentOffhandId.Value.ToString());
            m_OffhandResolved = true;
        }
    }
}
