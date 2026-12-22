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
public class PaymentsController : ControllerBase
{
    private readonly RestaurantDbContext _context;

    public PaymentsController(RestaurantDbContext context)
    {
        _context = context;
    }

    private IQueryable<PaymentResponseDto> ProjectPayments(
        IQueryable<Payment> payments)
    {
        return payments.Select(p => new PaymentResponseDto
        {
            Id = p.Id,

            BillId = p.BillId,

            BillNumber = p.Bill != null
                ? p.Bill.BillNumber
                : string.Empty,

            OrderId = p.Bill != null
                ? p.Bill.OrderId
                : 0,

            OrderNumber = p.Bill != null &&
                          p.Bill.Order != null
                ? p.Bill.Order.OrderNumber
                : string.Empty,

            CustomerName = p.Bill != null
                ? p.Bill.CustomerName
                : string.Empty,

            PhoneNumber = p.Bill != null
                ? p.Bill.PhoneNumber
                : string.Empty,

            OrderStatus = p.Bill != null &&
                          p.Bill.Order != null
                ? p.Bill.Order.Status
                : string.Empty,

            Amount = p.Amount,

            PaymentMethod = p.PaymentMethod,

            Status = p.Status,

            CreatedAt = p.CreatedAt,

            PaidAt = p.PaidAt,

            ConfirmedByUserId = p.ConfirmedByUserId,

            ReceiptNumber = p.Receipt != null
                ? p.Receipt.ReceiptNumber
                : null
        });
    }

    private IQueryable<Payment> GetAccessiblePayments()
    {
        var query = _context.Payments
            .AsNoTracking()
            .AsQueryable();

        // Customers can only view their own payments.
        if (User.IsInRole("Customer"))
        {
            var customerId = User.FindFirstValue(
                ClaimTypes.NameIdentifier
            );

            query = query.Where(p =>
                p.Bill != null &&
                p.Bill.Order != null &&
                p.Bill.Order.CustomerId == customerId
            );
        }

        return query;
    }

    private bool HasAllowedRole()
    {
        return User.IsInRole("Admin")
            || User.IsInRole("Staff")
            || User.IsInRole("Customer");
    }

    // GET: api/payments
    [HttpGet]
    public async Task<ActionResult<IEnumerable<PaymentResponseDto>>>
        GetPayments()
    {
        if (!HasAllowedRole())
            return Forbid();

        if (User.IsInRole("Customer") &&
            string.IsNullOrEmpty(
                User.FindFirstValue(ClaimTypes.NameIdentifier)))
        {
            return Unauthorized();
        }

        var payments = await ProjectPayments(
                GetAccessiblePayments()
            )
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        return Ok(payments);
    }

    // GET: api/payments/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<PaymentResponseDto>>
        GetPaymentById(int id)
    {
        if (!HasAllowedRole())
            return Forbid();

        if (User.IsInRole("Customer") &&
            string.IsNullOrEmpty(
                User.FindFirstValue(ClaimTypes.NameIdentifier)))
        {
            return Unauthorized();
        }

        var payment = await ProjectPayments(
                GetAccessiblePayments()
            )
            .FirstOrDefaultAsync(p => p.Id == id);

        if (payment == null)
        {
            return NotFound(new
            {
                message = "Payment not found."
            });
        }

        return Ok(payment);
    }

    // Admin and staff can confirm the payment
    [HttpPut("{id:int}/confirm")]
    [Authorize(Roles = "Admin,Staff")]
    public async Task<ActionResult<PaymentResponseDto>>
        ConfirmPayment(int id)
    {
        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier
        );

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        try
        {
            // Find payment and related records.
            var payment = await _context.Payments
                .Include(p => p.Bill)
                    .ThenInclude(b => b!.Order)
                .Include(p => p.Receipt)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (payment == null)
            {
                return NotFound(new
                {
                    message = "Payment not found."
                });
            }

            if (payment.PaymentMethod != "COD")
            {
                return BadRequest(new
                {
                    message = "Only COD payments available currently"
                });
            }

            // Prevent duplicate confirmation.
            if (payment.Status == "Paid")
            {
                return Conflict(new
                {
                    message = "This payment has already been confirmed.",
                    paymentId = payment.Id,
                    receiptNumber = payment.Receipt?.ReceiptNumber
                });
            }

            if (payment.Status != "Pending")
            {
                return BadRequest(new
                {
                    message = "Only pending payments can be confirmed."
                });
            }

            // No cash is collected for an order that was cancelled.
            if (payment.Bill?.Order?.Status == "Cancelled")
            {
                return BadRequest(new
                {
                    message = "This order was cancelled, so there is no cash to collect."
                });
            }

            // Confirm cash collection.
            payment.Status = "Paid";

            payment.PaidAt = DateTime.UtcNow;

            payment.ConfirmedByUserId = userId;

            // Generate receipt.
            var receipt = new Receipt
            {
                ReceiptNumber =
                    $"REC-{DateTime.UtcNow:yyMM}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",

                PaymentId = payment.Id,

                AmountPaid = payment.Amount,

                PaymentMethod = payment.PaymentMethod,

                IssuedAt = DateTime.UtcNow
            };

            _context.Receipts.Add(receipt);

            await _context.SaveChangesAsync();

            await transaction.CommitAsync();

            // Prepare response.
            var response = new PaymentResponseDto
            {
                Id = payment.Id,

                BillId = payment.BillId,

                BillNumber = payment.Bill!.BillNumber,

                OrderId = payment.Bill.OrderId,

                OrderNumber = payment.Bill.Order!.OrderNumber,

                OrderStatus = payment.Bill.Order.Status,

                CustomerName = payment.Bill.CustomerName,

                PhoneNumber = payment.Bill.PhoneNumber,

                Amount = payment.Amount,

                PaymentMethod = payment.PaymentMethod,

                Status = payment.Status,

                CreatedAt = payment.CreatedAt,

                PaidAt = payment.PaidAt,

                ConfirmedByUserId = payment.ConfirmedByUserId,

                ReceiptNumber = receipt.ReceiptNumber
            };

            return Ok(new
            {
                message = "Payment confirmed successfully. Receipt generated.",

                payment = response
            });
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();

            return Conflict(new
            {
                message = "Payment already confirmed."
            });
        }
        catch
        {
            await transaction.RollbackAsync();

            throw;
        }
    }
}