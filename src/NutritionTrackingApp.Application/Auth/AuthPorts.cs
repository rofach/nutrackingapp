using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.Auth;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    UserRole? Role { get; }
    bool IsAuthenticated { get; }
}

public record ExternalUserInfo(
    string Provider,
    string SubjectId,
    string Email,
    string? DisplayName
);

public interface IAuthProvider
{
    Task<Result<ExternalUserInfo>> ValidateIdTokenAsync(string idToken, CancellationToken cancellationToken = default);
}

public record GeneratedToken(string AccessToken, DateTime ExpiresAtUtc);

public interface IJwtTokenService
{
    GeneratedToken GenerateToken(User user);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}
