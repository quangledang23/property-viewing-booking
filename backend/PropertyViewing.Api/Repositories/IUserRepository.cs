using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Repositories;

public interface IUserRepository
{
    /// <summary>Finds a user by email (case-insensitive), or null if none exists.</summary>
    User? FindByEmail(string email);
}
