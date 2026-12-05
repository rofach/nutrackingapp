using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Moq;
using NutritionTrackingApp.Application.Auth;
using NutritionTrackingApp.Application.DTOs;
using NutritionTrackingApp.Application.DTOs.NutritionGoals;
using NutritionTrackingApp.Application.Options;
using NutritionTrackingApp.Application.Services;
using NutritionTrackingApp.Application.Services.FoodDiary;
using NutritionTrackingApp.Application.Services.NutritionGoals;
using NutritionTrackingApp.Application.Users;
using NutritionTrackingApp.Domain.Common;
using NutritionTrackingApp.Domain.Entities;
using NutritionTrackingApp.Domain.Enums;
using NutritionTrackingApp.Infrastructure.Data;
using NutritionTrackingApp.Infrastructure.Repositories;

namespace NutritionTrackingApp.Tests.Users;

public class UserProfileServiceTests
{
    private static NutritionDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<NutritionDbContext>()
            .UseInMemoryDatabase($"ProfileTests_{Guid.NewGuid():N}")
            .Options;
        return new NutritionDbContext(options);
    }

    private static IDistributedCache CreateCache() =>
        new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));

    [Fact]
    public async Task UpdateCurrentProfileAsync_WithCompleteAnthropometry_CalculatesCaloriesAndMacros()
    {
        await using var context = CreateDbContext();
        var user = new User
        {
            Email = "profile@example.com",
            NormalizedEmail = "PROFILE@EXAMPLE.COM",
            Profile = new UserProfile()
        };
        user.Profile.UserId = user.Id;
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(c => c.IsAuthenticated).Returns(true);
        currentUser.SetupGet(c => c.UserId).Returns(user.Id);

        var goalService = new NutritionGoalService(new CalculateNutritionGoalDtoValidator());
        var profileService = new UserProfileService(
            new UserRepository(context),
            currentUser.Object,
            goalService,
            CreateCache(),
            new UpdateUserProfileDtoValidator(),
            new UpdateDietaryRestrictionsDtoValidator());

        var result = await profileService.UpdateCurrentProfileAsync(new UpdateUserProfileDto(
            "Roman",
            25,
            Gender.Male,
            180,
            80,
            ActivityLevel.ModeratelyActive,
            NutritionGoal.Maintenance,
            new[] { DietaryRestriction.LactoseFree }));

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsDefaultCalorieTarget);
        Assert.True(result.Value.DailyCalorieTarget > 2000);
        Assert.NotNull(result.Value.ProteinGrams);
        Assert.Contains(DietaryRestriction.LactoseFree, result.Value.DietaryRestrictions);
    }

    [Fact]
    public async Task UpdateCurrentProfileAsync_WithoutAnthropometry_KeepsDefault2000Calories()
    {
        await using var context = CreateDbContext();
        var user = new User
        {
            Email = "skip@example.com",
            NormalizedEmail = "SKIP@EXAMPLE.COM",
            Profile = new UserProfile()
        };
        user.Profile.UserId = user.Id;
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(c => c.IsAuthenticated).Returns(true);
        currentUser.SetupGet(c => c.UserId).Returns(user.Id);

        var profileService = new UserProfileService(
            new UserRepository(context),
            currentUser.Object,
            new NutritionGoalService(new CalculateNutritionGoalDtoValidator()),
            CreateCache(),
            new UpdateUserProfileDtoValidator(),
            new UpdateDietaryRestrictionsDtoValidator());

        var result = await profileService.UpdateCurrentProfileAsync(new UpdateUserProfileDto(
            "Skip Biometrics",
            null,
            null,
            null,
            null,
            null,
            null,
            new[] { DietaryRestriction.Vegan }));

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsDefaultCalorieTarget);
        Assert.Equal(2000, result.Value.DailyCalorieTarget);
    }

    [Theory]
    [InlineData(AnthropometryConstants.MinHeightCm, AnthropometryConstants.MinWeightKg)]
    [InlineData(AnthropometryConstants.MinHeightCm, AnthropometryConstants.MaxWeightKg)]
    [InlineData(AnthropometryConstants.MaxHeightCm, AnthropometryConstants.MinWeightKg)]
    [InlineData(AnthropometryConstants.MaxHeightCm, AnthropometryConstants.MaxWeightKg)]
    public async Task UpdateCurrentProfileAsync_AndCalculateGoalsAsync_AcceptAlignedHeightAndWeightBoundaries(
        double heightCm,
        double weightKg)
    {
        await using var context = CreateDbContext();
        var user = new User
        {
            Email = "bounds@example.com",
            NormalizedEmail = "BOUNDS@EXAMPLE.COM",
            Profile = new UserProfile()
        };
        user.Profile.UserId = user.Id;
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(c => c.IsAuthenticated).Returns(true);
        currentUser.SetupGet(c => c.UserId).Returns(user.Id);

        var goalService = new NutritionGoalService(new CalculateNutritionGoalDtoValidator());
        var profileService = new UserProfileService(
            new UserRepository(context),
            currentUser.Object,
            goalService,
            CreateCache(),
            new UpdateUserProfileDtoValidator(),
            new UpdateDietaryRestrictionsDtoValidator());

        var calcResult = await goalService.CalculateGoalsAsync(new CalculateNutritionGoalDto(
            Gender.Male,
            30,
            weightKg,
            heightCm,
            ActivityLevel.ModeratelyActive,
            NutritionGoal.Maintenance));

        var profileResult = await profileService.UpdateCurrentProfileAsync(new UpdateUserProfileDto(
            "Boundary User",
            30,
            Gender.Male,
            heightCm,
            weightKg,
            ActivityLevel.ModeratelyActive,
            NutritionGoal.Maintenance,
            Array.Empty<DietaryRestriction>()));

        Assert.True(calcResult.IsSuccess);
        Assert.True(profileResult.IsSuccess);
        Assert.False(profileResult.Value.IsDefaultCalorieTarget);
        Assert.Equal(calcResult.Value.TargetCalories, profileResult.Value.DailyCalorieTarget);
        Assert.Equal(calcResult.Value.ProteinGrams, profileResult.Value.ProteinGrams);
        Assert.Equal(calcResult.Value.FatGrams, profileResult.Value.FatGrams);
        Assert.Equal(calcResult.Value.CarbsGrams, profileResult.Value.CarbsGrams);
    }

    [Theory]
    [InlineData(49.9, 70.0)]
    [InlineData(260.1, 70.0)]
    [InlineData(270.0, 70.0)]
    [InlineData(175.0, 19.9)]
    [InlineData(175.0, 400.1)]
    public async Task UpdateCurrentProfileAsync_AndCalculateGoalsAsync_RejectOutOfRangeHeightAndWeightConsistently(
        double heightCm,
        double weightKg)
    {
        await using var context = CreateDbContext();
        var user = new User
        {
            Email = "outofrange@example.com",
            NormalizedEmail = "OUTOFRANGE@EXAMPLE.COM",
            Profile = new UserProfile()
        };
        user.Profile.UserId = user.Id;
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(c => c.IsAuthenticated).Returns(true);
        currentUser.SetupGet(c => c.UserId).Returns(user.Id);

        var goalService = new NutritionGoalService(new CalculateNutritionGoalDtoValidator());
        var profileService = new UserProfileService(
            new UserRepository(context),
            currentUser.Object,
            goalService,
            CreateCache(),
            new UpdateUserProfileDtoValidator(),
            new UpdateDietaryRestrictionsDtoValidator());

        var calcResult = await goalService.CalculateGoalsAsync(new CalculateNutritionGoalDto(
            Gender.Male,
            30,
            weightKg,
            heightCm,
            ActivityLevel.ModeratelyActive,
            NutritionGoal.Maintenance));

        var profileResult = await profileService.UpdateCurrentProfileAsync(new UpdateUserProfileDto(
            "Out Of Range User",
            30,
            Gender.Male,
            heightCm,
            weightKg,
            ActivityLevel.ModeratelyActive,
            NutritionGoal.Maintenance,
            Array.Empty<DietaryRestriction>()));

        Assert.True(calcResult.IsFailure);
        Assert.Equal(ErrorType.Validation, calcResult.Error.Type);
        Assert.True(profileResult.IsFailure);
        Assert.Equal(ErrorType.Validation, profileResult.Error.Type);
    }

    [Fact]
    public async Task ProductService_WithUserDietaryRestrictions_MarksAndFiltersRestrictedProducts()
    {
        await using var context = CreateDbContext();
        await DataSeeder.SeedAsync(context);

        var userId = Guid.NewGuid();
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.SetupGet(c => c.IsAuthenticated).Returns(true);
        currentUser.SetupGet(c => c.UserId).Returns(userId);
        currentUser.SetupGet(c => c.Role).Returns(UserRole.User);

        var profileService = new Mock<IUserProfileService>();
        profileService
            .Setup(p => p.GetActiveRestrictionsAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { DietaryRestriction.LactoseFree });

        var productService = new ProductService(
            new ProductRepository(context),
            new CreateProductDtoValidator(),
            new SearchProductsQueryDtoValidator(),
            new ImportExternalProductDtoValidator(),
            null,
            new ExternalFoodApiOptions(),
            currentUser.Object,
            profileService.Object);

        var markedResult = await productService.GetProductsAsync(null, excludeRestricted: false);
        Assert.True(markedResult.IsSuccess);
        var yogurt = Assert.Single(markedResult.Value, p => p.Name == "Greek Yogurt");
        Assert.True(yogurt.IsRestricted);
        Assert.Contains(DietaryRestriction.LactoseFree, yogurt.MatchedRestrictions!);

        var filteredResult = await productService.GetProductsAsync(null, excludeRestricted: true);
        Assert.True(filteredResult.IsSuccess);
        Assert.DoesNotContain(filteredResult.Value, p => p.Name == "Greek Yogurt");
        Assert.Contains(filteredResult.Value, p => p.Name == "Chicken Breast");
    }

    [Fact]
    public async Task FoodDiaryService_DeleteEntryOwnedByAnotherUser_ReturnsForbidden()
    {
        await using var context = CreateDbContext();
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();

        var entry = new FoodDiaryEntry
        {
            UserId = ownerId,
            ProductId = Guid.NewGuid(),
            ProductName = "Oatmeal",
            Date = DateOnly.FromDateTime(DateTime.UtcNow),
            MealType = MealType.Breakfast,
            WeightGrams = 100,
            Calories = 389
        };
        context.FoodDiaryEntries.Add(entry);
        await context.SaveChangesAsync();

        var otherUser = new Mock<ICurrentUserService>();
        otherUser.SetupGet(c => c.IsAuthenticated).Returns(true);
        otherUser.SetupGet(c => c.UserId).Returns(otherUserId);

        var service = new FoodDiaryService(
            new FoodDiaryRepository(context),
            new ProductRepository(context),
            new CreateFoodDiaryEntryDtoValidator(),
            otherUser.Object);

        var result = await service.DeleteEntryAsync(entry.Id);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
        Assert.NotNull(await context.FoodDiaryEntries.FindAsync(entry.Id));
    }
}
