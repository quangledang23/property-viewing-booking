using System.Collections.Concurrent;
using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Repositories;

/// <summary>
/// Thread-safe in-memory booking store keyed by (propertyId, startTime), so
/// <c>TryAdd</c> prevents double-booking atomically without explicit locking.
/// </summary>
public class InMemoryViewingRepository : IViewingRepository
{
    private readonly ConcurrentDictionary<(string PropertyId, DateTime StartTime), Booking> _bookings = new();

    public bool TryAdd(Booking booking) =>
        _bookings.TryAdd((booking.PropertyId, booking.StartTime), booking);

    public IReadOnlyList<Booking> GetForProperty(string propertyId, DateTime fromUtc, DateTime toUtc) =>
        _bookings.Values
            .Where(b => b.PropertyId == propertyId && b.StartTime >= fromUtc && b.StartTime < toUtc)
            .ToList();

    public int CountActiveForUser(string userId, DateTime fromUtc) =>
        _bookings.Values.Count(b => b.UserId == userId && b.StartTime >= fromUtc);

    public Booking? GetById(Guid id) =>
        _bookings.Values.FirstOrDefault(b => b.Id == id);

    public bool Remove(Booking booking) =>
        _bookings.TryRemove((booking.PropertyId, booking.StartTime), out _);

    public IReadOnlyList<Booking> GetForUser(string userId) =>
        _bookings.Values.Where(b => b.UserId == userId).ToList();
}
