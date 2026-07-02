using PropertyViewing.Api.Models;

namespace PropertyViewing.Api.Repositories;

public interface IPropertyRepository
{
    IReadOnlyList<Property> GetAll();
    Property? GetById(string id);
}
