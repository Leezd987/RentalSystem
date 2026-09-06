namespace RentalSys.Models.ViewModels
{
    public class CategoryTileDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int PropertyCount { get; set; }
        public string? Icon { get; set; }
    }
}