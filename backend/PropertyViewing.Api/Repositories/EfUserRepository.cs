using PropertyViewing.Api.Data;
using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Repositories;

/// <summary>PostgreSQL-backed user store.</summary>
public class EfUserRepository : IUserRepository
{
    private readonly AppDbContext _db;

    public EfUserRepository(AppDbContext db) => _db = db;

    public User? FindByEmail(string email) =>
        _db.Users.FirstOrDefault(u => u.Email.ToLower() == email.ToLower());
}
