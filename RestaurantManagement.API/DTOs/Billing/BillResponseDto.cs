namespace RestaurantManagement.API.DTOs.Billing;

public class BillResponseDto
{
    public int Id { get; set; }

    public string BillNumber { get; set; } = string.Empty;

    public int OrderId { get; set; }

    public string OrderNumber { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public string PhoneNumber { get; set; } = string.Empty;

    public decimal Subtotal { get; set; }

    public decimal TotalAmount { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<BillItemResponseDto> Items { get; set; }
        = new();

    public PaymentSummaryDto? Payment { get; set; }
}
