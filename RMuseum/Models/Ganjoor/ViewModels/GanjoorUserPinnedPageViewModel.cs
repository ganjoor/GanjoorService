using System;

namespace RMuseum.Models.Ganjoor.ViewModels
{
    /// <summary>
    /// A personal shortcut with public metadata captured when pinned.
    /// </summary>
    public class GanjoorUserPinnedPageViewModel
    {
        public int PageId { get; set; }

        public int DisplayOrder { get; set; }

        public DateTime DateTime { get; set; }

        /// <summary>
        /// True when a stored shortcut has usable metadata.
        /// This is not a live publication check. A legacy record without
        /// a snapshot can still be removed via its PageId.
        /// </summary>
        public bool IsAvailable { get; set; }

        public GanjoorPageType GanjoorPageType { get; set; }

        public string Title { get; set; }

        public string FullTitle { get; set; }

        public string FullUrl { get; set; }

        public int? PoetId { get; set; }

        public string PoetName { get; set; }

        /// <summary>
        /// Relative API URL of the poet's portrait, if available.
        /// </summary>
        public string PoetImageUrl { get; set; }

        public int? CatId { get; set; }

        public GanjoorCatType? CatType { get; set; }

        public int? PoemId { get; set; }
    }
}
