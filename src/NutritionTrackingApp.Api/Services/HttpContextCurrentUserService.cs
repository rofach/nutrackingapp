using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Api.Services;

public class HttpContextCurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextCurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public bool IsAuthenticated =>
        _httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true;

    public Guid? UserId
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user is null)
                return null;

            var value = user.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);

            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public UserRole? Role
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user is null)
                return null;

            var value = user.FindFirstValue(ClaimTypes.Role)
                        ?? user.FindFirstValue("role");

            return Enum.TryParse<UserRole>(value, true, out var role) ? role : null;
        }
    }
}
