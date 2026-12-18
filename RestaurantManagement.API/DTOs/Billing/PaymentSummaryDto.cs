namespace RestaurantManagement.API.DTOs.Billing;

public class PaymentSummaryDto
{
    public int Id { get; set; }

    public decimal Amount { get; set; }

    public string PaymentMethod { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime? PaidAt { get; set; }

    public string? ReceiptNumber { get; set; }
}
