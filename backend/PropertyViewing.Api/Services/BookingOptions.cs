namespace PropertyViewing.Api.Services;

/// <summary>Tunable booking rules, bound from the "Booking" config section.</summary>
public class BookingOptions
{
    public const string SectionName = "Booking";

    /// <summary>Max upcoming bookings a user may hold at once (0 disables the cap).</summary>
    public int MaxActiveBookingsPerUser { get; set; } = 5;
}
