using System.Text.Json;
using FluentValidation;
using Microsoft.Extensions.Caching.Distributed;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Application.Users;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Domain.Interfaces;

namespace NutritionTrackingApp.Application.Auth;

public interface IAuthService
{
    Task<Result<AuthResponseDto>> RegisterAsync(RegisterRequestDto dto, CancellationToken cancellationToken = default);
    Task<Result<AuthResponseDto>> LoginAsync(LoginRequestDto dto, CancellationToken cancellationToken = default);
    Task<Result<AuthResponseDto>> GoogleLoginAsync(GoogleLoginRequestDto dto, CancellationToken cancellationToken = default);
    Task<Result> ChangePasswordAsync(ChangePasswordRequestDto dto, CancellationToken cancellationToken = default);
    Task<Result> DeleteAccountAsync(CancellationToken cancellationToken = default);
}

public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IAuthProvider _authProvider;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDistributedCache _cache;
    private readonly IValidator<RegisterRequestDto> _registerValidator;
    private readonly IValidator<LoginRequestDto> _loginValidator;
    private readonly IValidator<GoogleLoginRequestDto> _googleValidator;
    private readonly IValidator<ChangePasswordRequestDto> _changePasswordValidator;
    private readonly AuthOptions _authOptions;

    public AuthService(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IJwtTokenService jwtTokenService,
        IAuthProvider authProvider,
        ICurrentUserService currentUserService,
        IDistributedCache cache,
        IValidator<RegisterRequestDto> registerValidator,
        IValidator<LoginRequestDto> loginValidator,
        IValidator<GoogleLoginRequestDto> googleValidator,
        IValidator<ChangePasswordRequestDto> changePasswordValidator,
        AuthOptions? authOptions = null)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _authProvider = authProvider;
        _currentUserService = currentUserService;
        _cache = cache;
        _registerValidator = registerValidator;
        _loginValidator = loginValidator;
        _googleValidator = googleValidator;
        _changePasswordValidator = changePasswordValidator;
        _authOptions = authOptions ?? new AuthOptions();
    }

    public async Task<Result<AuthResponseDto>> RegisterAsync(
        RegisterRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        if (dto is null)
            return Result.Failure<AuthResponseDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _registerValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<AuthResponseDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var trimmedEmail = dto.Email.Trim();
        var normalizedEmail = trimmedEmail.ToUpperInvariant();

        var existing = await _userRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        if (existing is not null)
            return Result.Failure<AuthResponseDto>(Error.Conflict("Auth.EmailAlreadyExists", "A user with this email already exists."));

        var user = new User
        {
            Email = trimmedEmail,
            NormalizedEmail = normalizedEmail,
            PasswordHash = _passwordHasher.Hash(dto.Password),
            DisplayName = string.IsNullOrWhiteSpace(dto.DisplayName) ? null : dto.DisplayName.Trim(),
            Role = UserRole.User
        };

        user.Profile = new UserProfile
        {
            UserId = user.Id,
            DailyCalorieTarget = UserProfile.DefaultDailyCalorieTarget,
            IsDefaultCalorieTarget = true
        };

        var created = await _userRepository.AddAsync(user, cancellationToken);
        return Result.Success(await BuildAuthResponseAsync(created, cancellationToken));
    }

    public async Task<Result<AuthResponseDto>> LoginAsync(
        LoginRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        if (dto is null)
            return Result.Failure<AuthResponseDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _loginValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<AuthResponseDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var normalizedEmail = dto.Email.Trim().ToUpperInvariant();
        var user = await _userRepository.GetByEmailAsync(normalizedEmail, cancellationToken);

        if (user is null || string.IsNullOrEmpty(user.PasswordHash) || !_passwordHasher.Verify(dto.Password, user.PasswordHash))
            return Result.Failure<AuthResponseDto>(Error.Unauthorized("Auth.InvalidCredentials", "Invalid email or password."));

        return Result.Success(await BuildAuthResponseAsync(user, cancellationToken));
    }

    public async Task<Result<AuthResponseDto>> GoogleLoginAsync(
        GoogleLoginRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        if (dto is null)
            return Result.Failure<AuthResponseDto>(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _googleValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure<AuthResponseDto>(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var externalResult = await _authProvider.ValidateIdTokenAsync(dto.IdToken, cancellationToken);
        if (externalResult.IsFailure)
            return Result.Failure<AuthResponseDto>(externalResult.Error);

        var externalUser = externalResult.Value;
        var normalizedEmail = externalUser.Email.Trim().ToUpperInvariant();

        var user = await _userRepository.GetByExternalLoginAsync(externalUser.Provider, externalUser.SubjectId, cancellationToken);

        if (user is null)
        {
            user = await _userRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
            if (user is not null)
            {
                user.ExternalProvider = externalUser.Provider;
                user.ExternalSubjectId = externalUser.SubjectId;
                if (string.IsNullOrWhiteSpace(user.DisplayName) && !string.IsNullOrWhiteSpace(externalUser.DisplayName))
                    user.DisplayName = externalUser.DisplayName.Trim();

                user = await _userRepository.UpdateAsync(user, cancellationToken);
            }
            else
            {
                user = new User
                {
                    Email = externalUser.Email.Trim(),
                    NormalizedEmail = normalizedEmail,
                    PasswordHash = null,
                    DisplayName = string.IsNullOrWhiteSpace(externalUser.DisplayName) ? null : externalUser.DisplayName.Trim(),
                    Role = UserRole.User,
                    ExternalProvider = externalUser.Provider,
                    ExternalSubjectId = externalUser.SubjectId
                };

                user.Profile = new UserProfile
                {
                    UserId = user.Id,
                    DailyCalorieTarget = UserProfile.DefaultDailyCalorieTarget,
                    IsDefaultCalorieTarget = true
                };

                user = await _userRepository.AddAsync(user, cancellationToken);
            }
        }

        return Result.Success(await BuildAuthResponseAsync(user, cancellationToken));
    }

    public async Task<Result> ChangePasswordAsync(
        ChangePasswordRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
            return Result.Failure(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        if (dto is null)
            return Result.Failure(Error.Validation("Body", "Request body cannot be null."));

        var validationResult = await _changePasswordValidator.ValidateAsync(dto, cancellationToken);
        if (!validationResult.IsValid)
        {
            var firstError = validationResult.Errors[0];
            return Result.Failure(Error.Validation(firstError.PropertyName, firstError.ErrorMessage));
        }

        var user = await _userRepository.GetByIdAsync(_currentUserService.UserId.Value, cancellationToken);
        if (user is null)
            return Result.Failure(Error.NotFound("User.NotFound", "User was not found."));

        if (string.IsNullOrEmpty(user.PasswordHash))
            return Result.Failure(Error.Validation("Auth.ExternalAccountOnly", "Password cannot be changed for an external OAuth-only account."));

        if (!_passwordHasher.Verify(dto.CurrentPassword, user.PasswordHash))
            return Result.Failure(Error.Validation("Auth.InvalidCurrentPassword", "Current password is incorrect."));

        user.PasswordHash = _passwordHasher.Hash(dto.NewPassword);
        await _userRepository.UpdateAsync(user, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> DeleteAccountAsync(CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.IsAuthenticated || !_currentUserService.UserId.HasValue)
            return Result.Failure(Error.Unauthorized("Auth.Unauthorized", "Authentication is required."));

        var userId = _currentUserService.UserId.Value;
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
            return Result.Failure(Error.NotFound("User.NotFound", "User was not found."));

        await _userRepository.DeleteAccountDataAsync(userId, cancellationToken);
        await _cache.RemoveAsync(UserCacheKeys.Profile(userId), cancellationToken);
        await _cache.RemoveAsync(UserCacheKeys.Session(userId), cancellationToken);

        return Result.Success();
    }

    private async Task<AuthResponseDto> BuildAuthResponseAsync(User user, CancellationToken cancellationToken)
    {
        if (user.Role != UserRole.Admin && _authOptions.IsAdminEmail(user.Email))
        {
            user.Role = UserRole.Admin;
            user = await _userRepository.UpdateAsync(user, cancellationToken);
        }

        var token = _jwtTokenService.GenerateToken(user);
        var ttl = token.ExpiresAtUtc - DateTime.UtcNow;
        if (ttl <= TimeSpan.Zero)
            ttl = TimeSpan.FromMinutes(30);

        var sessionPayload = JsonSerializer.Serialize(new AuthUserDto(user.Id, user.Email, user.DisplayName, user.Role));
        await _cache.SetStringAsync(
            UserCacheKeys.Session(user.Id),
            sessionPayload,
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl },
            cancellationToken);

        var profileDto = UserProfileService.MapToDto(user);
        await _cache.SetStringAsync(
            UserCacheKeys.Profile(user.Id),
            JsonSerializer.Serialize(profileDto),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30) },
            cancellationToken);

        return new AuthResponseDto(
            token.AccessToken,
            token.ExpiresAtUtc,
            new AuthUserDto(user.Id, user.Email, user.DisplayName, user.Role));
    }
}
