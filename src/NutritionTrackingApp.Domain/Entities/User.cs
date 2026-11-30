using NutritionTrackingApp.Domain.Enums;

namespace NutritionTrackingApp.Domain.Entities;

public class User : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string? PasswordHash { get; set; }
    public string? DisplayName { get; set; }
    public UserRole Role { get; set; } = UserRole.User;
    public string? ExternalProvider { get; set; }
    public string? ExternalSubjectId { get; set; }
    public UserProfile? Profile { get; set; }
}
