using Microsoft.EntityFrameworkCore;
using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Data;

/// <summary>EF Core context for the PostgreSQL provider.</summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Property> Properties => Set<Property>();
    public DbSet<Booking> Bookings => Set<Booking>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>(e =>
        {
            e.HasKey(u => u.Id);
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Email).HasMaxLength(256);
        });

        model.Entity<Property>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.Name).HasMaxLength(200);
            e.Property(p => p.Address).HasMaxLength(400);
        });

        model.Entity<Booking>(e =>
        {
            e.HasKey(b => b.Id);
            // Enforces no double-booking at the DB level, across all instances.
            e.HasIndex(b => new { b.PropertyId, b.StartTime }).IsUnique();
        });
    }
}
