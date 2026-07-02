using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PropertyViewing.Api.Dtos;
using PropertyViewing.Api.Repositories;

namespace PropertyViewing.Api.Services;

public class AuthService : IAuthService
{
    private readonly IUserRepository _users;
    private readonly JwtOptions _jwt;

    public AuthService(IUserRepository users, IOptions<JwtOptions> jwt)
    {
        _users = users;
        _jwt = jwt.Value;
    }

    public LoginResponse? Login(LoginRequest request)
    {
        var user = _users.FindByEmail(request.Email);

        // Same result for unknown user and wrong password (no account enumeration).
        if (user is null || user.Password != request.Password)
            return null;

        var token = CreateToken(user.Id, user.Email, user.DisplayName);
        return new LoginResponse(token, user.Id, user.Email, user.DisplayName);
    }

    private string CreateToken(string userId, string email, string displayName)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        // User id in sub / NameIdentifier is the source of truth for "who is booking".
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId),
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(JwtRegisteredClaimNames.Email, email),
            new Claim("name", displayName),
        };

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwt.ExpiryMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
