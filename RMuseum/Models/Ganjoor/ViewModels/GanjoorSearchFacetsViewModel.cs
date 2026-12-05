namespace RMuseum.Models.Ganjoor.ViewModels
{
    /// <summary>Lightweight, current search metadata for published poets.</summary>
    public class GanjoorSearchFacetsViewModel
    {
        public GanjoorSearchFacet[] Centuries { get; set; }
        public GanjoorSearchFacet[] Regions { get; set; }
        public GanjoorSearchPoetFacet[] Poets { get; set; }
    }
    public class GanjoorSearchFacet
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public int Order { get; set; }
    }
    public class GanjoorSearchPoetFacet
    {
        public int Id { get; set; }
        public int? BirthLocationId { get; set; }
        public int? RegionId { get; set; }
        public int[] CenturyIds { get; set; }
    }
}
