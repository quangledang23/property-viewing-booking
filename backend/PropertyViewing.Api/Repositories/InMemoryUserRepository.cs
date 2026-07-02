using PropertyViewing.Api.Data;
using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Repositories;

/// <summary>In-memory user store seeded from <see cref="SeedData"/>.</summary>
public class InMemoryUserRepository : IUserRepository
{
    private readonly IReadOnlyList<User> _users = SeedData.Users;

    public User? FindByEmail(string email) =>
        _users.FirstOrDefault(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase));
}
