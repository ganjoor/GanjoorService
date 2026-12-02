namespace RMuseum.Models.Ganjoor.ViewModels
{
    public class GanjoorSearchCategoryViewModel
    {
        public int Id { get; set; }
        public int? ParentId { get; set; }
        public string Title { get; set; }
        public bool HasDirectPoems { get; set; }
    }
}
