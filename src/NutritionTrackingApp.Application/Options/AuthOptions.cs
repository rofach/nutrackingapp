namespace NutritionTrackingApp.Application.Options;

public static class AuthPolicies
{
    public const string ModeratorOnly = "ModeratorOnly";
    public const string AdminOnly = "AdminOnly";
}

public class AuthOptions
{
    public const string SectionName = "Auth";

    public JwtOptions Jwt { get; set; } = new();
    public GoogleAuthOptions Google { get; set; } = new();
    public string AdminEmails { get; set; } = string.Empty;

    public bool IsAdminEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(AdminEmails))
            return false;

        var normalized = email.Trim();
        return AdminEmails
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(configured => string.Equals(configured, normalized, StringComparison.OrdinalIgnoreCase));
    }
}

public class JwtOptions
{
    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "NutritionTrackingApp";
    public string Audience { get; set; } = "NutritionTrackingApp.Client";
    public int ExpirationMinutes { get; set; } = 60;
}

public class GoogleAuthOptions
{
    public string ClientId { get; set; } = string.Empty;
}
