using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Repositories;

public interface IViewingRepository
{
    /// <summary>
    /// Persists a booking, returning false if the slot is already taken. The
    /// check-and-add is atomic, so concurrent requests can't both succeed.
    /// </summary>
    bool TryAdd(Booking booking);

    /// <summary>Returns bookings for a property whose start time falls in [fromUtc, toUtc).</summary>
    IReadOnlyList<Booking> GetForProperty(string propertyId, DateTime fromUtc, DateTime toUtc);

    /// <summary>Counts a user's upcoming bookings (StartTime at or after <paramref name="fromUtc"/>).</summary>
    int CountActiveForUser(string userId, DateTime fromUtc);
}
