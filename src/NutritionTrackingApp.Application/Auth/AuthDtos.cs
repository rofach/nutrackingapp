using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Application.Auth;

public record RegisterRequestDto(
    string Email,
    string Password,
    string? DisplayName = null
);

public record LoginRequestDto(
    string Email,
    string Password
);

public record GoogleLoginRequestDto(
    string IdToken
);

public record ChangePasswordRequestDto(
    string CurrentPassword,
    string NewPassword
);

public record AuthUserDto(
    Guid Id,
    string Email,
    string? DisplayName,
    UserRole Role
);

public record AuthResponseDto(
    string AccessToken,
    DateTime ExpiresAtUtc,
    AuthUserDto User
);
