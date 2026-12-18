namespace RestaurantManagement.API.DTOs.Billing;

public class BillItemResponseDto
{
    public int Id { get; set; }

    public string ItemName { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal Subtotal { get; set; }
}
