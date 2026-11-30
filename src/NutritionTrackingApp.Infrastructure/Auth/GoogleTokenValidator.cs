using Google.Apis.Auth;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Domain.Common;

namespace NutritionTrackingApp.Infrastructure.Auth;

public class GoogleTokenValidator : IAuthProvider
{
    public const string ProviderName = "Google";

    private readonly AuthOptions _authOptions;

    public GoogleTokenValidator(AuthOptions authOptions)
    {
        _authOptions = authOptions;
    }

    public async Task<Result<ExternalUserInfo>> ValidateIdTokenAsync(
        string idToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_authOptions.Google.ClientId))
        {
            return Result.Failure<ExternalUserInfo>(
                Error.ServiceUnavailable("Auth.GoogleNotConfigured", "Google OAuth ClientId is not configured."));
        }

        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = new[] { _authOptions.Google.ClientId }
            };

            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);
            if (string.IsNullOrWhiteSpace(payload.Email) || string.IsNullOrWhiteSpace(payload.Subject))
            {
                return Result.Failure<ExternalUserInfo>(
                    Error.Unauthorized("Auth.InvalidGoogleToken", "Google ID token is missing required user claims."));
            }

            return Result.Success(new ExternalUserInfo(
                ProviderName,
                payload.Subject,
                payload.Email,
                payload.Name));
        }
        catch (InvalidJwtException)
        {
            return Result.Failure<ExternalUserInfo>(
                Error.Unauthorized("Auth.InvalidGoogleToken", "Google ID token is invalid or expired."));
        }
    }
}
