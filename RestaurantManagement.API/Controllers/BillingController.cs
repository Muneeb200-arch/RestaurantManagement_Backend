using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

using RestaurantManagement.API.Data;
using RestaurantManagement.API.Models;
using RestaurantManagement.API.DTOs.Billing;

namespace RestaurantManagement.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class BillingController : ControllerBase
{
    private readonly RestaurantDbContext _context;

    public BillingController(RestaurantDbContext context)
    {
        _context = context;
    }

    private bool HasBillingRole()
    {
        return User.IsInRole("Admin")
            || User.IsInRole("Staff")
            || User.IsInRole("Customer");
    }

    private string? GetCustomerId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier);
    }

    private IQueryable<Bill> GetAccessibleBills()
    {
        var query = _context.Bills
            .AsNoTracking()
            .AsQueryable();

        // Customers can only access their own bills.
        if (User.IsInRole("Customer"))
        {
            var customerId = GetCustomerId();

            query = query.Where(
                b => b.Order != null &&
                     b.Order.CustomerId == customerId
            );
        }

        // Admin and Staff can access all bills.
        return query;
    }

    private IQueryable<BillResponseDto> ProjectBills(
        IQueryable<Bill> bills)
    {
        return bills.Select(b => new BillResponseDto
        {
            Id = b.Id,

            BillNumber = b.BillNumber,

            OrderId = b.OrderId,

            OrderNumber = b.Order != null
                ? b.Order.OrderNumber
                : string.Empty,

            CustomerName = b.CustomerName,

            PhoneNumber = b.PhoneNumber,

            Subtotal = b.Subtotal,

            TotalAmount = b.TotalAmount,

            CreatedAt = b.CreatedAt,

            Items = b.Items.Select(item =>
                new BillItemResponseDto
                {
                    Id = item.Id,
                    ItemName = item.ItemName,
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    Subtotal = item.Subtotal
                }).ToList(),

            Payment = b.Payment == null
                ? null
                : new PaymentSummaryDto
                {
                    Id = b.Payment.Id,

                    Amount = b.Payment.Amount,

                    PaymentMethod = b.Payment.PaymentMethod,

                    Status = b.Payment.Status,

                    CreatedAt = b.Payment.CreatedAt,

                    PaidAt = b.Payment.PaidAt,

                    ReceiptNumber = b.Payment.Receipt != null
                        ? b.Payment.Receipt.ReceiptNumber
                        : null
                }
        });
    }

    // =========================================
    // GET: api/billing
    // =========================================

    [HttpGet]
    public async Task<ActionResult<IEnumerable<BillResponseDto>>> GetBills()
    {
        if (!HasBillingRole())
            return Forbid();

        if (User.IsInRole("Customer") &&
            string.IsNullOrEmpty(GetCustomerId()))
        {
            return Unauthorized();
        }

        var bills = await ProjectBills(GetAccessibleBills())
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync();

        return Ok(bills);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<BillResponseDto>> GetBillById(
        int id)
    {
        if (!HasBillingRole())
            return Forbid();

        if (User.IsInRole("Customer") &&
            string.IsNullOrEmpty(GetCustomerId()))
        {
            return Unauthorized();
        }

        var bill = await ProjectBills(GetAccessibleBills())
            .FirstOrDefaultAsync(b => b.Id == id);

        if (bill == null)
        {
            return NotFound(new
            {
                message = "Bill not found."
            });
        }

        return Ok(bill);
    }

    [HttpGet("order/{orderId:int}")]
    public async Task<ActionResult<BillResponseDto>> GetBillByOrderId(
        int orderId)
    {
        if (!HasBillingRole())
            return Forbid();

        if (User.IsInRole("Customer") &&
            string.IsNullOrEmpty(GetCustomerId()))
        {
            return Unauthorized();
        }

        var bill = await ProjectBills(GetAccessibleBills())
            .FirstOrDefaultAsync(b => b.OrderId == orderId);

        if (bill == null)
        {
            return NotFound(new
            {
                message = "Bill not found for this order."
            });
        }

        return Ok(bill);
    }
}
