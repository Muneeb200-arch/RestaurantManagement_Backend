namespace RestaurantManagement.API.DTOs.Billing;

public class ReceiptResponseDto
{
    public int Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;

    public int PaymentId { get; set; }
    public int BillId { get; set; }
    public string BillNumber { get; set; } = string.Empty;

    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;

    public decimal AmountPaid { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public DateTime IssuedAt { get; set; }

    public List<BillItemResponseDto> Items { get; set; } = new();
}
