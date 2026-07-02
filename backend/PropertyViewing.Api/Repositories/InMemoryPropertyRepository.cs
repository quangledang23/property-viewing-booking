using PropertyViewing.Api.Data;
using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Repositories;

/// <summary>In-memory property catalogue seeded from <see cref="SeedData"/>.</summary>
public class InMemoryPropertyRepository : IPropertyRepository
{
    private readonly IReadOnlyList<Property> _properties = SeedData.Properties;

    public IReadOnlyList<Property> GetAll() => _properties;

    public Property? GetById(string id) =>
        _properties.FirstOrDefault(p => p.Id == id);
}
