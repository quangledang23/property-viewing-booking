namespace PropertyViewing.Api.Domain;

/// <summary>Viewing-slot business rules, shared by the service and the tests.</summary>
public static class SlotRules
{
    /// <summary>Every viewing slot is exactly this long.</summary>
    public static readonly TimeSpan SlotDuration = TimeSpan.FromMinutes(30);

    /// <summary>Earliest time a slot may start (inclusive).</summary>
    public static readonly TimeSpan OpeningTime = TimeSpan.FromHours(9);   // 09:00

    /// <summary>End of the booking window; no slot may run past this.</summary>
    public static readonly TimeSpan ClosingTime = TimeSpan.FromHours(20);  // 20:00

    /// <summary>The latest time a slot may start (19:30, so it ends at 20:00).</summary>
    public static readonly TimeSpan LastSlotStart = ClosingTime - SlotDuration; // 19:30

    /// <summary>A start time is aligned if it lands exactly on a :00 or :30 boundary.</summary>
    public static bool IsAlignedToBoundary(DateTime startTime) =>
        startTime.Minute is 0 or 30 &&
        startTime.Second == 0 &&
        startTime.Millisecond == 0;

    /// <summary>A start time is within business hours if it sits between 09:00 and 19:30 inclusive.</summary>
    public static bool IsWithinBusinessHours(DateTime startTime)
    {
        var timeOfDay = startTime.TimeOfDay;
        return timeOfDay >= OpeningTime && timeOfDay <= LastSlotStart;
    }
}
