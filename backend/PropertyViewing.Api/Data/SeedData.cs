using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Data;

/// <summary>Demo seed data shared by the in-memory repositories and Postgres seeding.</summary>
public static class SeedData
{
    public static readonly IReadOnlyList<User> Users =
    [
        new User(Id: "u-demo",  Email: "demo@pb.com",  Password: "demo123",  DisplayName: "Demo User"),
        new User(Id: "u-agent", Email: "agent@pb.com", Password: "agent123", DisplayName: "Agent Smith"),
    ];

    public static readonly IReadOnlyList<Property> Properties =
    [
        new Property("prop-101", "Riverside Apartment",  "12 Riverside Walk, London",   2),
        new Property("prop-102", "Garden Maisonette",    "8 Elm Grove, Manchester",     3),
        new Property("prop-103", "City Centre Studio",   "44 High Street, Leeds",       1),
    ];
}
