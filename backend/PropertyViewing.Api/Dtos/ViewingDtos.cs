namespace PropertyViewing.Api.Dtos;

/// <summary>Request to book a viewing. No UserId field — the user comes from the JWT.</summary>
public record CreateBookingRequest(string PropertyId, DateTime StartTime);

/// <summary>Summary returned to the client after a successful booking.</summary>
public record BookingResponse(
    Guid Id,
    string PropertyId,
    DateTime StartTime,
    DateTime EndTime,
    string UserId);

/// <summary>A single 30-minute slot in the search grid.</summary>
public record SlotDto(DateTime StartTime, DateTime EndTime, bool IsAvailable);

/// <summary>The full search result for one property over a date range.</summary>
public record SearchResponse(
    string PropertyId,
    DateTime From,
    DateTime To,
    IReadOnlyList<SlotDto> Slots);
