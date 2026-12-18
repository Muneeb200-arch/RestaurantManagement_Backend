using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.API.Data;
using RestaurantManagement.API.DTOs.Billing;
using RestaurantManagement.API.Models;

namespace RestaurantManagement.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ReceiptsController : ControllerBase
{
    private readonly RestaurantDbContext _context;

    public ReceiptsController(RestaurantDbContext context)
    {
        _context = context;
    }

    // Returns receipts accessible to the currently logged-in user.
    // Admin and Staff can access all receipts.
    // Customers can access only their own receipts.
    private IQueryable<Receipt> GetAccessibleReceipts()
    {
        var query = _context.Receipts
            .Include(r => r.Payment)
                .ThenInclude(p => p!.Bill)
                    .ThenInclude(b => b!.Order)
            .Include(r => r.Payment)
                .ThenInclude(p => p!.Bill)
                    .ThenInclude(b => b!.Items)
            .AsQueryable();

        if (User.IsInRole("Admin") || User.IsInRole("Staff"))
        {
            return query;
        }

        var customerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        return query.Where(r =>
            r.Payment != null &&
            r.Payment.Bill != null &&
            r.Payment.Bill.Order != null &&
            r.Payment.Bill.Order.CustomerId == customerId);
    }

    // GET: api/receipts
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ReceiptResponseDto>>> GetReceipts()
    {
        var receipts = await GetAccessibleReceipts()
            .OrderByDescending(r => r.IssuedAt)
            .ToListAsync();

        var response = receipts.Select(MapReceipt).ToList();

        return Ok(response);
    }

    // GET: api/receipts/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ReceiptResponseDto>> GetReceipt(int id)
    {
        var receipt = await GetAccessibleReceipts()
            .FirstOrDefaultAsync(r => r.Id == id);

        if (receipt == null)
        {
            return NotFound(new
            {
                message = "Receipt not found."
            });
        }

        return Ok(MapReceipt(receipt));
    }

    // GET: api/receipts/order/5
    [HttpGet("order/{orderId:int}")]
    public async Task<ActionResult<ReceiptResponseDto>> GetReceiptByOrder(
        int orderId)
    {
        var receipt = await GetAccessibleReceipts()
            .FirstOrDefaultAsync(r =>
                r.Payment != null &&
                r.Payment.Bill != null &&
                r.Payment.Bill.OrderId == orderId);

        if (receipt == null)
        {
            return NotFound(new
            {
                message = "No receipt found for this order."
            });
        }

        return Ok(MapReceipt(receipt));
    }

    // Converts the database Receipt entity into a response DTO.
    private static ReceiptResponseDto MapReceipt(Receipt receipt)
    {
        var payment = receipt.Payment!;
        var bill = payment.Bill!;
        var order = bill.Order!;

        return new ReceiptResponseDto
        {
            Id = receipt.Id,
            ReceiptNumber = receipt.ReceiptNumber,

            PaymentId = payment.Id,
            BillId = bill.Id,
            BillNumber = bill.BillNumber,

            OrderId = order.Id,
            OrderNumber = order.OrderNumber,

            CustomerName = order.CustomerName,
            PhoneNumber = order.PhoneNumber,

            AmountPaid = receipt.AmountPaid,
            PaymentMethod = receipt.PaymentMethod,
            IssuedAt = receipt.IssuedAt,

            Items = bill.Items.Select(item => new BillItemResponseDto
            {
                Id = item.Id,
                ItemName = item.ItemName,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                Subtotal = item.Subtotal
            }).ToList()
        };
    }
}
