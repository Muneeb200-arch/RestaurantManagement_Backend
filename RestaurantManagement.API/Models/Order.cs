namespace RestaurantManagement.API.Models;

public class Order
{
    public int Id { get; set; }

    public string OrderNumber { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public string? CustomerId { get; set; }

    public string PhoneNumber { get; set; } = string.Empty;

    public string OrderType { get; set; } = "DineIn";

    public string? DeliveryAddress { get; set; }

    public string? SpecialInstructions { get; set; }

    public string Status { get; set; } = "Pending";

    public decimal DeliveryCharge { get; set; }

    public decimal TotalAmount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<OrderItem> OrderItems { get; set; }
        = new List<OrderItem>();

    // Billing relationship
    public Bill? Bill { get; set; }
}
