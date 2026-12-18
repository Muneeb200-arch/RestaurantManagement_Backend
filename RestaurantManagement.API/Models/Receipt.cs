namespace RestaurantManagement.API.Models;

public class Receipt
{
    public int Id { get; set; }

    public string ReceiptNumber { get; set; } = string.Empty;

    public int PaymentId { get; set; }

    public decimal AmountPaid { get; set; }

    public string PaymentMethod { get; set; } = "COD";

    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    public Payment? Payment { get; set; }
}
