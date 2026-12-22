namespace RMuseum.Models.Ganjoor.ViewModels
{
    /// <summary>
    /// A recently visited poem, represented only by its link information.
    /// </summary>
    public class GanjoorRecentPoemViewModel
    {
        /// <summary>Poem identifier.</summary>
        public int PoemId { get; set; }

        /// <summary>Full title, including the poet and section.</summary>
        public string FullTitle { get; set; }

        /// <summary>Canonical relative URL.</summary>
        public string FullUrl { get; set; }
    }
}
