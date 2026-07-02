using PropertyViewing.Api.Data;
using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Repositories;

/// <summary>PostgreSQL-backed property catalogue.</summary>
public class EfPropertyRepository : IPropertyRepository
{
    private readonly AppDbContext _db;

    public EfPropertyRepository(AppDbContext db) => _db = db;

    public IReadOnlyList<Property> GetAll() =>
        _db.Properties.OrderBy(p => p.Id).ToList();

    public Property? GetById(string id) =>
        _db.Properties.FirstOrDefault(p => p.Id == id);
}
