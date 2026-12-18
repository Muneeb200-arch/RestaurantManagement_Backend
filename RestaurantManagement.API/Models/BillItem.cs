namespace RestaurantManagement.API.Models;

public class BillItem
{
    public int Id { get; set; }

    public int BillId { get; set; }

    public string ItemName { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal Subtotal { get; set; }

    // Navigation property
    public Bill? Bill { get; set; }
}
