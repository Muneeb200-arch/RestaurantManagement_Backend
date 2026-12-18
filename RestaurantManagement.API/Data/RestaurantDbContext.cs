using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.API.Identity;
using RestaurantManagement.API.Models;

namespace RestaurantManagement.API.Data;

public class RestaurantDbContext : IdentityDbContext<AppUser>
{
    public RestaurantDbContext(
        DbContextOptions<RestaurantDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories { get; set; }

    public DbSet<MenuItem> MenuItems { get; set; }

    public DbSet<Order> Orders { get; set; }

    public DbSet<OrderItem> OrderItems { get; set; }

    public DbSet<Bill> Bills { get; set; }

    public DbSet<BillItem> BillItems { get; set; }

    public DbSet<Payment> Payments { get; set; }

    public DbSet<Receipt> Receipts { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Menu item price
        modelBuilder.Entity<MenuItem>()
            .Property(m => m.Price)
            .HasPrecision(10, 2);

        // Order amount
        modelBuilder.Entity<Order>()
            .Property(o => o.TotalAmount)
            .HasPrecision(10, 2);

        // Order item prices
        modelBuilder.Entity<OrderItem>()
            .Property(oi => oi.UnitPrice)
            .HasPrecision(10, 2);

        modelBuilder.Entity<OrderItem>()
            .Property(oi => oi.Subtotal)
            .HasPrecision(10, 2);

        // Unique order number
        modelBuilder.Entity<Order>()
            .HasIndex(o => o.OrderNumber)
            .IsUnique();

        // Order number sequence
        modelBuilder.HasSequence<int>("OrderNumberSeq")
            .StartsAt(1001);

        // MenuItem - Category
        modelBuilder.Entity<MenuItem>()
            .HasOne(m => m.Category)
            .WithMany(c => c.MenuItems)
            .HasForeignKey(m => m.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // Order - OrderItem
        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.Order)
            .WithMany(o => o.OrderItems)
            .HasForeignKey(oi => oi.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        // OrderItem - MenuItem
        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.MenuItem)
            .WithMany()
            .HasForeignKey(oi => oi.MenuItemId)
            .OnDelete(DeleteBehavior.Restrict);

        // Bill decimal properties
        modelBuilder.Entity<Bill>()
            .Property(b => b.Subtotal)
            .HasPrecision(10, 2);

        modelBuilder.Entity<Bill>()
            .Property(b => b.TotalAmount)
            .HasPrecision(10, 2);

        // Unique bill number
        modelBuilder.Entity<Bill>()
            .HasIndex(b => b.BillNumber)
            .IsUnique();

        // One Order - One Bill
        modelBuilder.Entity<Bill>()
            .HasOne(b => b.Order)
            .WithOne(o => o.Bill)
            .HasForeignKey<Bill>(b => b.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Bill>()
            .HasIndex(b => b.OrderId)
            .IsUnique();

        // BillItem decimal properties
        modelBuilder.Entity<BillItem>()
            .Property(bi => bi.UnitPrice)
            .HasPrecision(10, 2);

        modelBuilder.Entity<BillItem>()
            .Property(bi => bi.Subtotal)
            .HasPrecision(10, 2);

        // One Bill - Many BillItems
        modelBuilder.Entity<BillItem>()
            .HasOne(bi => bi.Bill)
            .WithMany(b => b.Items)
            .HasForeignKey(bi => bi.BillId)
            .OnDelete(DeleteBehavior.Cascade);

        // Payment decimal property
        modelBuilder.Entity<Payment>()
            .Property(p => p.Amount)
            .HasPrecision(10, 2);

        // One Bill - One Payment
        modelBuilder.Entity<Payment>()
            .HasOne(p => p.Bill)
            .WithOne(b => b.Payment)
            .HasForeignKey<Payment>(p => p.BillId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Payment>()
            .HasIndex(p => p.BillId)
            .IsUnique();

        // Receipt decimal property
        modelBuilder.Entity<Receipt>()
            .Property(r => r.AmountPaid)
            .HasPrecision(10, 2);

        // Unique receipt number
        modelBuilder.Entity<Receipt>()
            .HasIndex(r => r.ReceiptNumber)
            .IsUnique();

        // One Payment - One Receipt
        modelBuilder.Entity<Receipt>()
            .HasOne(r => r.Payment)
            .WithOne(p => p.Receipt)
            .HasForeignKey<Receipt>(r => r.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Receipt>()
            .HasIndex(r => r.PaymentId)
            .IsUnique();
    }
}
