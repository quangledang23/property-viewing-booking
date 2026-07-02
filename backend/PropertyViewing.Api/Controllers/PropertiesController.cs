using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyViewing.Api.Models;
using PropertyViewing.Api.Repositories;

namespace PropertyViewing.Api.Controllers;

[ApiController]
[Route("api/properties")]
public class PropertiesController : ControllerBase
{
    private readonly IPropertyRepository _properties;

    public PropertiesController(IPropertyRepository properties) => _properties = properties;

    /// <summary>Lists the properties available to view. Anonymous.</summary>
    [HttpGet]
    [AllowAnonymous]
    public ActionResult<IReadOnlyList<Property>> GetAll() => Ok(_properties.GetAll());

    /// <summary>Gets a single property by id.</summary>
    [HttpGet("{id}")]
    [AllowAnonymous]
    public ActionResult<Property> GetById(string id)
    {
        var property = _properties.GetById(id);
        return property is null ? NotFound() : Ok(property);
    }
}
