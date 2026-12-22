using RSecurityBackend.Models.Auth.Db;
using System;
using System.ComponentModel.DataAnnotations;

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
        /// Public page metadata captured when the shortcut is created.
        /// This deliberately does not follow subsequent content edits.
        /// </summary>
        public GanjoorPageType GanjoorPageType { get; set; }

        public string Title { get; set; }

        public string FullTitle { get; set; }

        [MaxLength(450)]
        public string FullUrl { get; set; }

        public int? PoetId { get; set; }

        public string PoetName { get; set; }

        /// <summary>Relative API URL of the poet portrait at pin time.</summary>
        public string PoetImageUrl { get; set; }

        public int? CatId { get; set; }

        public GanjoorCatType? CatType { get; set; }

        public int? PoemId { get; set; }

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
