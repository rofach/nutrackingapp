using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Moq;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Application.Users;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Infrastructure.Auth;
using NutritionTrackingApp.Infrastructure.Data;
using NutritionTrackingApp.Infrastructure.Repositories;

namespace NutritionTrackingApp.Tests.Auth;

public class AuthServiceTests
{
    private static NutritionDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<NutritionDbContext>()
            .UseInMemoryDatabase($"AuthTests_{Guid.NewGuid():N}")
            .Options;
        return new NutritionDbContext(options);
    }

    private static IDistributedCache CreateCache() =>
        new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));

    private static AuthOptions CreateAuthOptions() => new()
    {
        Jwt = new JwtOptions
        {
            SecretKey = "SUPER_SECRET_TEST_KEY_AT_LEAST_32_CHARS_LONG!",
            Issuer = "NutritionTrackingApp",
            Audience = "NutritionTrackingApp.Client",
            ExpirationMinutes = 60
        },
        Google = new GoogleAuthOptions
        {
            ClientId = "test-google-client-id.apps.googleusercontent.com"
        }
    };

    private static AuthService CreateService(
        NutritionDbContext context,
        IDistributedCache cache,
        Mock<IAuthProvider>? authProviderMock = null,
        Mock<ICurrentUserService>? currentUserMock = null)
    {
        var repo = new UserRepository(context);
        var hasher = new PasswordHasher();
        var jwt = new JwtTokenService(CreateAuthOptions());
        authProviderMock ??= new Mock<IAuthProvider>();
        currentUserMock ??= new Mock<ICurrentUserService>();

        return new AuthService(
            repo,
            hasher,
            jwt,
            authProviderMock.Object,
            currentUserMock.Object,
            cache,
            new RegisterRequestDtoValidator(),
            new LoginRequestDtoValidator(),
            new GoogleLoginRequestDtoValidator(),
            new ChangePasswordRequestDtoValidator());
    }

    [Fact]
    public async Task RegisterAsync_ValidRequest_CreatesUserDefaultProfileAndJwt()
    {
        await using var context = CreateDbContext();
        var cache = CreateCache();
        var service = CreateService(context, cache);

        var result = await service.RegisterAsync(new RegisterRequestDto("Alex@Example.com", "Password1", "Alex"));

        Assert.True(result.IsSuccess);
        Assert.Equal("Alex@Example.com", result.Value.User.Email);
        Assert.Equal("Alex", result.Value.User.DisplayName);
        Assert.Equal(UserRole.User, result.Value.User.Role);
        Assert.False(string.IsNullOrWhiteSpace(result.Value.AccessToken));

        var handler = new JwtSecurityTokenHandler();
        var jwt = handler.ReadJwtToken(result.Value.AccessToken);
        Assert.Equal(result.Value.User.Id.ToString(), jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal(nameof(UserRole.User), jwt.Claims.First(c => c.Type == ClaimTypes.Role).Value);

        var savedUser = await context.Users.Include(u => u.Profile).SingleAsync();
        Assert.NotNull(savedUser.Profile);
        Assert.Equal(UserProfile.DefaultDailyCalorieTarget, savedUser.Profile!.DailyCalorieTarget);
        Assert.True(savedUser.Profile.IsDefaultCalorieTarget);
        Assert.NotNull(await cache.GetStringAsync(UserCacheKeys.Session(savedUser.Id)));
        Assert.NotNull(await cache.GetStringAsync(UserCacheKeys.Profile(savedUser.Id)));
    }

    [Fact]
    public async Task RegisterAsync_DuplicateEmail_ReturnsConflict()
    {
        await using var context = CreateDbContext();
        var service = CreateService(context, CreateCache());

        await service.RegisterAsync(new RegisterRequestDto("dup@example.com", "Password1"));
        var second = await service.RegisterAsync(new RegisterRequestDto("DUP@example.com", "Password1"));

        Assert.True(second.IsFailure);
        Assert.Equal(ErrorType.Conflict, second.Error.Type);
    }

    [Fact]
    public async Task LoginAsync_ValidAndInvalidCredentials_ReturnsExpectedResults()
    {
        await using var context = CreateDbContext();
        var service = CreateService(context, CreateCache());

        await service.RegisterAsync(new RegisterRequestDto("user@example.com", "Password1"));

        var ok = await service.LoginAsync(new LoginRequestDto("user@example.com", "Password1"));
        Assert.True(ok.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(ok.Value.AccessToken));

        var badPassword = await service.LoginAsync(new LoginRequestDto("user@example.com", "WrongPass1"));
        Assert.True(badPassword.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, badPassword.Error.Type);

        var unknownUser = await service.LoginAsync(new LoginRequestDto("missing@example.com", "Password1"));
        Assert.True(unknownUser.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, unknownUser.Error.Type);
    }

    [Fact]
    public async Task GoogleLoginAsync_FirstTimeUser_AutoCreatesUserAndProfile()
    {
        await using var context = CreateDbContext();
        var providerMock = new Mock<IAuthProvider>();
        providerMock
            .Setup(p => p.ValidateIdTokenAsync("valid-google-token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ExternalUserInfo("Google", "google-sub-123", "google.user@gmail.com", "Google User")));

        var service = CreateService(context, CreateCache(), providerMock);

        var firstLogin = await service.GoogleLoginAsync(new GoogleLoginRequestDto("valid-google-token"));
        Assert.True(firstLogin.IsSuccess);
        Assert.Equal("google.user@gmail.com", firstLogin.Value.User.Email);

        var secondLogin = await service.GoogleLoginAsync(new GoogleLoginRequestDto("valid-google-token"));
        Assert.True(secondLogin.IsSuccess);
        Assert.Equal(firstLogin.Value.User.Id, secondLogin.Value.User.Id);
        Assert.Equal(1, await context.Users.CountAsync());
    }

    [Fact]
    public async Task GoogleLoginAsync_InvalidToken_ReturnsUnauthorized()
    {
        await using var context = CreateDbContext();
        var providerMock = new Mock<IAuthProvider>();
        providerMock
            .Setup(p => p.ValidateIdTokenAsync("bad-token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ExternalUserInfo>(Error.Unauthorized("Auth.InvalidGoogleToken", "Invalid token")));

        var service = CreateService(context, CreateCache(), providerMock);

        var result = await service.GoogleLoginAsync(new GoogleLoginRequestDto("bad-token"));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    [Fact]
    public async Task ChangePasswordAsync_UpdatesPasswordAndRejectsWrongCurrentPassword()
    {
        await using var context = CreateDbContext();
        var currentUser = new Mock<ICurrentUserService>();
        var service = CreateService(context, CreateCache(), currentUserMock: currentUser);

        var registered = await service.RegisterAsync(new RegisterRequestDto("pw@example.com", "Password1"));
        currentUser.SetupGet(c => c.IsAuthenticated).Returns(true);
        currentUser.SetupGet(c => c.UserId).Returns(registered.Value.User.Id);

        var wrongCurrent = await service.ChangePasswordAsync(new ChangePasswordRequestDto("WrongPass1", "NewPass22"));
        Assert.True(wrongCurrent.IsFailure);
        Assert.Equal(ErrorType.Validation, wrongCurrent.Error.Type);

        var changed = await service.ChangePasswordAsync(new ChangePasswordRequestDto("Password1", "NewPass22"));
        Assert.True(changed.IsSuccess);

        var loginWithNew = await service.LoginAsync(new LoginRequestDto("pw@example.com", "NewPass22"));
        Assert.True(loginWithNew.IsSuccess);
    }

    [Fact]
    public async Task DeleteAccountAsync_RemovesUserProfileDiaryCustomProductsAndCache()
    {
        await using var context = CreateDbContext();
        var cache = CreateCache();
        var currentUser = new Mock<ICurrentUserService>();
        var service = CreateService(context, cache, currentUserMock: currentUser);

        var registered = await service.RegisterAsync(new RegisterRequestDto("gdpr@example.com", "Password1"));
        var userId = registered.Value.User.Id;

        context.Products.Add(new Product { Name = "Custom Snack", CreatedByUserId = userId, Calories = 100 });
        context.FoodDiaryEntries.Add(new FoodDiaryEntry
        {
            UserId = userId,
            ProductId = Guid.NewGuid(),
            ProductName = "Custom Snack",
            Date = DateOnly.FromDateTime(DateTime.UtcNow),
            MealType = MealType.Snack,
            WeightGrams = 100,
            Calories = 100
        });
        await context.SaveChangesAsync();

        currentUser.SetupGet(c => c.IsAuthenticated).Returns(true);
        currentUser.SetupGet(c => c.UserId).Returns(userId);

        var deleteResult = await service.DeleteAccountAsync();

        Assert.True(deleteResult.IsSuccess);
        Assert.Empty(await context.Users.ToListAsync());
        Assert.Empty(await context.UserProfiles.ToListAsync());
        Assert.Empty(await context.FoodDiaryEntries.ToListAsync());
        Assert.Empty(await context.Products.Where(p => p.CreatedByUserId == userId).ToListAsync());
        Assert.Null(await cache.GetStringAsync(UserCacheKeys.Profile(userId)));
        Assert.Null(await cache.GetStringAsync(UserCacheKeys.Session(userId)));
    }
}
