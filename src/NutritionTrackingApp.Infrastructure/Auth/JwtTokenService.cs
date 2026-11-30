using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Domain.Entities;

namespace NutritionTrackingApp.Infrastructure.Auth;

public class JwtTokenService : IJwtTokenService
{
    private readonly AuthOptions _authOptions;

    public JwtTokenService(AuthOptions authOptions)
    {
        _authOptions = authOptions;
    }

    public GeneratedToken GenerateToken(User user)
    {
        var jwt = _authOptions.Jwt;
        if (string.IsNullOrWhiteSpace(jwt.SecretKey) || jwt.SecretKey.Length < 32)
            throw new InvalidOperationException("Auth:Jwt:SecretKey must be configured with at least 32 characters.");

        var expiresAtUtc = DateTime.UtcNow.AddMinutes(jwt.ExpirationMinutes > 0 ? jwt.ExpirationMinutes : 60);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("role", user.Role.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: jwt.Issuer,
            audience: jwt.Audience,
            claims: claims,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        var encoded = new JwtSecurityTokenHandler().WriteToken(token);
        return new GeneratedToken(encoded, expiresAtUtc);
    }
}
