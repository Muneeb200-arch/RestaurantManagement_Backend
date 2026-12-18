namespace RestaurantManagement.API.Models;

public class Category
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    // Navigation property
    // One category can have multiple menu items, i.e one to many relationship

    public ICollection<MenuItem> MenuItems { get; set; } = new List<MenuItem>();

}