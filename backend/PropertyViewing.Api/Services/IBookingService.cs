using PropertyViewing.Api.Dtos;

namespace PropertyViewing.Api.Services;

public interface IBookingService
{
    /// <summary>
    /// Books a 30-minute viewing for the given user after enforcing all slot
    /// business rules (alignment, business hours, no double-booking).
    /// </summary>
    BookingResult Book(string propertyId, DateTime startTime, string userId);

    /// <summary>
    /// Returns every 30-minute slot within business hours for the property over
    /// the date range, each flagged as available or already booked.
    /// </summary>
    SearchResponse Search(string propertyId, DateTime from, DateTime to);

    /// <summary>Cancels a booking the user owns.</summary>
    CancelOutcome Cancel(Guid bookingId, string userId);

    /// <summary>Returns the user's own bookings, earliest first.</summary>
    IReadOnlyList<BookingResponse> GetMyBookings(string userId);
}
