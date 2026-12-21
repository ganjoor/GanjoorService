using RSecurityBackend.Models.Auth.Db;
using System;

namespace RMuseum.Models.Ganjoor
{
    /// <summary>
    /// A user's personal shortcut to a poet, category or poem page.
    /// Independent of couplet bookmarks and the public poet PinOrder.
    /// </summary>
    public class GanjoorUserPinnedPage
    {
        public Guid Id { get; set; }

        public Guid UserId { get; set; }

        public RAppUser User { get; set; }

        public int PageId { get; set; }

        public GanjoorPage Page { get; set; }

        /// <summary>
        /// Zero-based position in the user's list.
        /// </summary>
        public int DisplayOrder { get; set; }

        /// <summary>
        /// When the page was pinned (UTC).
        /// </summary>
        public DateTime DateTime { get; set; }
    }
}
