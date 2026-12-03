namespace RMuseum.Models.Ganjoor
{
    /// <summary>Historical geographical region used to classify locations.</summary>
    public class GanjoorGeoRegion
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public int? ParentId { get; set; }
        public GanjoorGeoRegion Parent { get; set; }
        public int DisplayOrder { get; set; }
    }
}
