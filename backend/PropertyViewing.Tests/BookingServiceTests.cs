using Microsoft.Extensions.Options;
using PropertyViewing.Api.Repositories;
using PropertyViewing.Api.Services;

namespace PropertyViewing.Tests;

/// <summary>
/// Business-rule tests for the booking service: 30-minute alignment,
/// business-hours boundaries, double-booking, and the per-user booking cap.
/// </summary>
public class BookingServiceTests
{
    private const string PropertyId = "prop-1";
    private const string UserId = "u-demo";

    // "Now" is pinned before the test slots (see At) so every booked slot counts
    // as an upcoming booking for the per-user cap, regardless of the wall clock.
    private static readonly TimeProvider Clock =
        new FixedClock(new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero));

    // maxActive defaults high so the existing rule tests are unaffected by the cap.
    private static BookingService CreateService(int maxActive = 100, TimeProvider? clock = null) =>
        new(
            new InMemoryViewingRepository(),
            Options.Create(new BookingOptions { MaxActiveBookingsPerUser = maxActive }),
            clock ?? Clock);

    // A fixed date keeps the tests deterministic; only the time-of-day matters
    // for the alignment / business-hours rules.
    private static DateTime At(int hour, int minute) =>
        new(2026, 7, 6, hour, minute, 0, DateTimeKind.Utc);

    /// <summary>Test double for <see cref="TimeProvider"/> returning a fixed instant.</summary>
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Book_AlignedSlotWithinHours_Succeeds()
    {
        var service = CreateService();

        var result = service.Book(PropertyId, At(10, 0), UserId);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Booking);
        Assert.Equal(At(10, 30), result.Booking!.EndTime); // 30-minute slot
        Assert.Equal(UserId, result.Booking.UserId);
    }

    [Theory]
    [InlineData(10, 15)] // quarter past
    [InlineData(10, 45)] // quarter to
    [InlineData(11, 1)]  // one minute past
    public void Book_UnalignedStart_IsRejected(int hour, int minute)
    {
        var service = CreateService();

        var result = service.Book(PropertyId, At(hour, minute), UserId);

        Assert.False(result.Succeeded);
        Assert.Equal(BookingErrorType.NotAlignedToBoundary, result.Error);
    }

    [Fact]
    public void Book_WithSeconds_IsRejectedAsUnaligned()
    {
        var service = CreateService();

        var result = service.Book(PropertyId, new DateTime(2026, 7, 6, 10, 0, 30, DateTimeKind.Utc), UserId);

        Assert.False(result.Succeeded);
        Assert.Equal(BookingErrorType.NotAlignedToBoundary, result.Error);
    }

    [Fact]
    public void Book_At0900_Succeeds() // opening boundary is inclusive
    {
        var service = CreateService();

        var result = service.Book(PropertyId, At(9, 0), UserId);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Book_At1930_Succeeds() // last bookable slot (ends 20:00)
    {
        var service = CreateService();

        var result = service.Book(PropertyId, At(19, 30), UserId);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Book_At2000_IsRejectedAsOutsideHours() // would end at 20:30
    {
        var service = CreateService();

        var result = service.Book(PropertyId, At(20, 0), UserId);

        Assert.False(result.Succeeded);
        Assert.Equal(BookingErrorType.OutsideBusinessHours, result.Error);
    }

    [Fact]
    public void Book_At0830_IsRejectedAsOutsideHours() // before opening
    {
        var service = CreateService();

        var result = service.Book(PropertyId, At(8, 30), UserId);

        Assert.False(result.Succeeded);
        Assert.Equal(BookingErrorType.OutsideBusinessHours, result.Error);
    }

    [Fact]
    public void Book_SameSlotTwice_SecondIsRejectedAsConflict()
    {
        var service = CreateService();

        var first = service.Book(PropertyId, At(14, 0), UserId);
        var second = service.Book(PropertyId, At(14, 0), UserId);

        Assert.True(first.Succeeded);
        Assert.False(second.Succeeded);
        Assert.Equal(BookingErrorType.SlotAlreadyBooked, second.Error);
    }

    [Fact]
    public void Book_SameSlotDifferentProperties_BothSucceed()
    {
        var service = CreateService();

        var a = service.Book("prop-a", At(14, 0), UserId);
        var b = service.Book("prop-b", At(14, 0), UserId);

        Assert.True(a.Succeeded);
        Assert.True(b.Succeeded); // double-booking is scoped per property
    }

    [Fact]
    public void Search_ExcludesBookedSlotFromAvailability()
    {
        var service = CreateService();
        service.Book(PropertyId, At(10, 0), UserId);

        var response = service.Search(PropertyId, At(0, 0), At(0, 0));

        var tenAm = response.Slots.Single(s => s.StartTime == At(10, 0));
        var tenThirty = response.Slots.Single(s => s.StartTime == At(10, 30));
        Assert.False(tenAm.IsAvailable);   // booked
        Assert.True(tenThirty.IsAvailable); // still free
    }

    [Fact]
    public void Book_SlotInThePast_IsRejected()
    {
        // Clock is set to after the test slot (07-06), so the slot is in the past.
        var lateClock = new FixedClock(new DateTimeOffset(2026, 7, 8, 0, 0, 0, TimeSpan.Zero));
        var service = CreateService(clock: lateClock);

        var result = service.Book(PropertyId, At(10, 0), UserId);

        Assert.False(result.Succeeded);
        Assert.Equal(BookingErrorType.SlotInThePast, result.Error);
    }

    [Fact]
    public void Cancel_OwnBooking_FreesTheSlot()
    {
        var service = CreateService();
        var booking = service.Book(PropertyId, At(10, 0), UserId).Booking!;

        var outcome = service.Cancel(booking.Id, UserId);

        Assert.Equal(CancelOutcome.Cancelled, outcome);
        Assert.Empty(service.GetMyBookings(UserId));
        var slot = service.Search(PropertyId, At(0, 0), At(0, 0)).Slots.Single(s => s.StartTime == At(10, 0));
        Assert.True(slot.IsAvailable); // bookable again
    }

    [Fact]
    public void Cancel_UnknownBooking_ReturnsNotFound()
    {
        var service = CreateService();

        Assert.Equal(CancelOutcome.NotFound, service.Cancel(Guid.NewGuid(), UserId));
    }

    [Fact]
    public void Cancel_OtherUsersBooking_IsRejectedAndKept()
    {
        var service = CreateService();
        var booking = service.Book(PropertyId, At(10, 0), "user-a").Booking!;

        var outcome = service.Cancel(booking.Id, "user-b");

        Assert.Equal(CancelOutcome.NotOwner, outcome);
        Assert.Single(service.GetMyBookings("user-a")); // still there
    }

    [Fact]
    public void GetMyBookings_ReturnsOnlyTheUsersBookings()
    {
        var service = CreateService();
        service.Book(PropertyId, At(9, 0), UserId);
        service.Book(PropertyId, At(9, 30), UserId);
        service.Book(PropertyId, At(10, 0), "someone-else");

        var mine = service.GetMyBookings(UserId);

        Assert.Equal(2, mine.Count);
        Assert.All(mine, b => Assert.Equal(UserId, b.UserId));
    }

    [Fact]
    public void Book_BeyondActiveLimit_IsRejected()
    {
        var service = CreateService(maxActive: 2);

        Assert.True(service.Book(PropertyId, At(9, 0), UserId).Succeeded);
        Assert.True(service.Book(PropertyId, At(9, 30), UserId).Succeeded);

        var third = service.Book(PropertyId, At(10, 0), UserId);

        Assert.False(third.Succeeded);
        Assert.Equal(BookingErrorType.TooManyActiveBookings, third.Error);
    }

    [Fact]
    public void Book_ActiveLimit_IsPerUser()
    {
        var service = CreateService(maxActive: 1);

        Assert.True(service.Book(PropertyId, At(9, 0), "user-a").Succeeded);
        Assert.False(service.Book(PropertyId, At(9, 30), "user-a").Succeeded); // user-a at cap

        Assert.True(service.Book(PropertyId, At(9, 30), "user-b").Succeeded);  // user-b unaffected
    }

    [Fact]
    public void Book_ActiveLimit_CanBeDisabledWithZero()
    {
        var service = CreateService(maxActive: 0);

        for (var hour = 9; hour < 15; hour++)
            Assert.True(service.Book(PropertyId, At(hour, 0), UserId).Succeeded);
    }

    [Fact]
    public void Search_ProducesEveryBusinessHourSlotForOneDay()
    {
        var service = CreateService();

        var response = service.Search(PropertyId, At(0, 0), At(0, 0));

        // 09:00 through 19:30 inclusive, every 30 minutes = 22 slots.
        Assert.Equal(22, response.Slots.Count);
        Assert.Equal(At(9, 0), response.Slots.First().StartTime);
        Assert.Equal(At(19, 30), response.Slots.Last().StartTime);
    }
}
