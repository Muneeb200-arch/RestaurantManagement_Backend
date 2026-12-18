namespace RestaurantManagement.API.Models;

public class Bill
{
    public int Id { get; set; }

    public string BillNumber { get; set; } = string.Empty;

    public int OrderId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string PhoneNumber { get; set; } = string.Empty;

    public decimal Subtotal { get; set; }

    public decimal TotalAmount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Order? Order { get; set; }

    public ICollection<BillItem> Items { get; set; }
        = new List<BillItem>();

    public Payment? Payment { get; set; }
}
