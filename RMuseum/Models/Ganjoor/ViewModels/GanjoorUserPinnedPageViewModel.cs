using System;

namespace RMuseum.Models.Ganjoor.ViewModels
{
    /// <summary>
    /// A personal shortcut with current page information, not a stored copy
    /// of the title or URL.
    /// </summary>
    public class GanjoorUserPinnedPageViewModel
    {
        public int PageId { get; set; }

        public int DisplayOrder { get; set; }

        public DateTime DateTime { get; set; }

        /// <summary>
        /// False if the page is no longer available for pinning.
        /// Only PageId, DisplayOrder and DateTime are then populated.
        /// This allows the user to remove unavailable shortcuts.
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
