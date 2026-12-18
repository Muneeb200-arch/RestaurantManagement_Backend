namespace RestaurantManagement.API.Models;

public class Payment
{
    public int Id { get; set; }

    public int BillId { get; set; }

    public decimal Amount { get; set; }

    public string PaymentMethod { get; set; } = "COD";

    public string Status { get; set; } = "Pending";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? PaidAt { get; set; }

    // Admin or Staff member ID
    public string? ConfirmedByUserId { get; set; }

    // Navigation properties
    public Bill? Bill { get; set; }

    public Receipt? Receipt { get; set; }
}
