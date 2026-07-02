using Microsoft.EntityFrameworkCore;
using Npgsql;
using PropertyViewing.Api.Data;
using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Repositories;

/// <summary>PostgreSQL-backed booking store.</summary>
public class EfViewingRepository : IViewingRepository
{
    private readonly AppDbContext _db;

    public EfViewingRepository(AppDbContext db) => _db = db;

    public bool TryAdd(Booking booking)
    {
        _db.Bookings.Add(booking);
        try
        {
            _db.SaveChanges();
            return true;
        }
        // 23505 = unique_violation: the slot is taken. Other errors bubble up.
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            _db.Entry(booking).State = EntityState.Detached;
            return false;
        }
    }

    public IReadOnlyList<Booking> GetForProperty(string propertyId, DateTime fromUtc, DateTime toUtc) =>
        _db.Bookings
            .Where(b => b.PropertyId == propertyId && b.StartTime >= fromUtc && b.StartTime < toUtc)
            .ToList();

    public int CountActiveForUser(string userId, DateTime fromUtc) =>
        _db.Bookings.Count(b => b.UserId == userId && b.StartTime >= fromUtc);

    public Booking? GetById(Guid id) =>
        _db.Bookings.FirstOrDefault(b => b.Id == id);

    public bool Remove(Booking booking)
    {
        _db.Bookings.Remove(booking);
        return _db.SaveChanges() > 0;
    }

    public IReadOnlyList<Booking> GetForUser(string userId) =>
        _db.Bookings.Where(b => b.UserId == userId).OrderBy(b => b.StartTime).ToList();
}
