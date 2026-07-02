namespace PropertyViewing.Api.Models;

/// <summary>
/// A confirmed viewing booking. StartTime/EndTime are treated as UTC wall-clock
/// times (see BookingService for how incoming times are normalized).
/// </summary>
public record Booking(
    Guid Id,
    string PropertyId,
    DateTime StartTime,
    DateTime EndTime,
    string UserId,
    DateTime CreatedAtUtc);
