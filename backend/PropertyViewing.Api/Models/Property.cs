namespace PropertyViewing.Api.Models;

/// <summary>A property that can be viewed; bookings reference it by Id.</summary>
public record Property(string Id, string Name, string Address, int Bedrooms);
