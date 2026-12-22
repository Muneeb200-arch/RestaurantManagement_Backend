namespace RestaurantManagement.API.DTOs.Billing;

public class PaymentResponseDto
{
    public int Id { get; set; }

    public int BillId { get; set; }

    public string BillNumber { get; set; } = string.Empty;

    public int OrderId { get; set; }

    public string OrderNumber { get; set; } = string.Empty;

    public string OrderStatus { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public string PhoneNumber { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public string PaymentMethod { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime? PaidAt { get; set; }

    public string? ConfirmedByUserId { get; set; }

    public string? ReceiptNumber { get; set; }
}