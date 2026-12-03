namespace RMuseum.Models.Ganjoor
{
    /// <summary>Explicit administrative assignment; null RegionId clears the assignment.</summary>
    public class GanjoorGeoRegionAssignment
    {
        public int[] LocationIds { get; set; }
        public int? RegionId { get; set; }
    }
}
