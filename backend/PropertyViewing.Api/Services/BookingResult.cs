using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Services;

/// <summary>The category of a failed booking, used by the controller to pick an HTTP status.</summary>
public enum BookingErrorType
{
    None = 0,
    InvalidRequest,          // -> 400 (e.g. missing property id)
    NotAlignedToBoundary,    // -> 400
    OutsideBusinessHours,    // -> 400
    SlotInThePast,           // -> 400
    SlotAlreadyBooked,       // -> 409
    TooManyActiveBookings,   // -> 409 (per-user upcoming-booking cap reached)
}

/// <summary>Result of cancelling a booking.</summary>
public enum CancelOutcome
{
    Cancelled,   // -> 204
    NotFound,    // -> 404
    NotOwner,    // -> 403 (booking belongs to another user)
}

/// <summary>Outcome of a booking attempt, keeping the service free of HTTP concerns.</summary>
public class BookingResult
{
    public bool Succeeded { get; private init; }
    public BookingErrorType Error { get; private init; }
    public string? ErrorMessage { get; private init; }
    public Booking? Booking { get; private init; }

    public static BookingResult Success(Booking booking) =>
        new() { Succeeded = true, Booking = booking };

    public static BookingResult Failure(BookingErrorType error, string message) =>
        new() { Succeeded = false, Error = error, ErrorMessage = message };
}
