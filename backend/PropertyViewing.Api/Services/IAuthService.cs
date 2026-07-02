using PropertyViewing.Api.Dtos;

namespace PropertyViewing.Api.Services;

public interface IAuthService
{
    /// <summary>
    /// Validates the credentials and, if they match a seeded user, returns a
    /// login response containing a signed JWT. Returns null on bad credentials.
    /// </summary>
    LoginResponse? Login(LoginRequest request);
}
