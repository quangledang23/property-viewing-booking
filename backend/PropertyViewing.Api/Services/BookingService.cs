using Microsoft.Extensions.Options;
using PropertyViewing.Api.Domain;
using PropertyViewing.Api.Dtos;
using PropertyViewing.Api.Models;
using PropertyViewing.Api.Repositories;

namespace PropertyViewing.Api.Services;

public class BookingService : IBookingService
{
    /// <summary>Caps the search range to avoid oversized responses.</summary>
    private const int MaxSearchDays = 31;

    private readonly IViewingRepository _repository;
    private readonly TimeProvider _clock;
    private readonly int _maxActivePerUser;

    public BookingService(
        IViewingRepository repository,
        IOptions<BookingOptions> options,
        TimeProvider clock)
    {
        _repository = repository;
        _clock = clock;
        _maxActivePerUser = options.Value.MaxActiveBookingsPerUser;
    }

    public BookingResult Book(string propertyId, DateTime startTime, string userId)
    {
        if (string.IsNullOrWhiteSpace(propertyId))
            return BookingResult.Failure(BookingErrorType.InvalidRequest, "propertyId is required.");

        var start = NormalizeToUtc(startTime);

        // Rule 1: slots must start exactly on a :00 or :30 boundary.
        if (!SlotRules.IsAlignedToBoundary(start))
            return BookingResult.Failure(
                BookingErrorType.NotAlignedToBoundary,
                "Start time must align to a 30-minute boundary (:00 or :30) with no seconds.");

        // Rule 2: slots must sit inside business hours (09:00–20:00, last start 19:30).
        if (!SlotRules.IsWithinBusinessHours(start))
            return BookingResult.Failure(
                BookingErrorType.OutsideBusinessHours,
                "Slots may only start between 09:00 and 19:30 so they finish by 20:00.");

        var nowUtc = _clock.GetUtcNow().UtcDateTime;

        // Rule 3: no booking a slot that has already started.
        if (start < nowUtc)
            return BookingResult.Failure(
                BookingErrorType.SlotInThePast,
                "That slot is in the past. Please pick a future time.");

        // Rule 4: per-user cap on upcoming bookings (past ones don't count).
        if (_maxActivePerUser > 0 &&
            _repository.CountActiveForUser(userId, nowUtc) >= _maxActivePerUser)
            return BookingResult.Failure(
                BookingErrorType.TooManyActiveBookings,
                $"You already have {_maxActivePerUser} upcoming viewings. " +
                "Please attend or cancel one before booking another.");

        var booking = new Booking(
            Id: Guid.NewGuid(),
            PropertyId: propertyId,
            StartTime: start,
            EndTime: start + SlotRules.SlotDuration,
            UserId: userId,
            CreatedAtUtc: nowUtc);

        // Rule 5: no double-booking. TryAdd is atomic, so concurrent requests
        // for the same slot can't both succeed.
        if (!_repository.TryAdd(booking))
            return BookingResult.Failure(
                BookingErrorType.SlotAlreadyBooked,
                "That slot has already been booked for this property.");

        return BookingResult.Success(booking);
    }

    public CancelOutcome Cancel(Guid bookingId, string userId)
    {
        var booking = _repository.GetById(bookingId);
        if (booking is null)
            return CancelOutcome.NotFound;
        if (booking.UserId != userId)
            return CancelOutcome.NotOwner; // you can only cancel your own bookings

        _repository.Remove(booking);
        return CancelOutcome.Cancelled;
    }

    public IReadOnlyList<BookingResponse> GetMyBookings(string userId) =>
        _repository.GetForUser(userId)
            .OrderBy(b => b.StartTime)
            .Select(b => new BookingResponse(b.Id, b.PropertyId, b.StartTime, b.EndTime, b.UserId))
            .ToList();

    public SearchResponse Search(string propertyId, DateTime from, DateTime to)
    {
        var fromDate = NormalizeToUtc(from).Date;
        var toDate = NormalizeToUtc(to).Date;

        if (toDate < fromDate)
            (fromDate, toDate) = (toDate, fromDate); // tolerate a reversed range

        if ((toDate - fromDate).TotalDays > MaxSearchDays)
            toDate = fromDate.AddDays(MaxSearchDays);

        // Load bookings once, then check availability against the set.
        var booked = _repository
            .GetForProperty(propertyId, fromDate, toDate.AddDays(1))
            .Select(b => b.StartTime)
            .ToHashSet();

        var slots = new List<SlotDto>();
        for (var day = fromDate; day <= toDate; day = day.AddDays(1))
        {
            for (var t = SlotRules.OpeningTime; t <= SlotRules.LastSlotStart; t += SlotRules.SlotDuration)
            {
                var start = DateTime.SpecifyKind(day + t, DateTimeKind.Utc);
                slots.Add(new SlotDto(start, start + SlotRules.SlotDuration, !booked.Contains(start)));
            }
        }

        return new SearchResponse(propertyId, fromDate, toDate, slots);
    }

    /// <summary>
    /// Treats incoming times as UTC wall-clock with no timezone shift, so the
    /// time the client sends is the slot it gets and search/booking stay aligned.
    /// </summary>
    private static DateTime NormalizeToUtc(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
