namespace NutritionTrackingApp.Application.Users;

public static class UserCacheKeys
{
    public static string Profile(Guid userId) => $"user:profile:{userId:N}";
    public static string Session(Guid userId) => $"user:session:{userId:N}";
}
