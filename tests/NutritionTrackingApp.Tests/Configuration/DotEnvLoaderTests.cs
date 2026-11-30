using Microsoft.Extensions.Configuration;
using NutritionTrackingApp.Api.Configuration;

namespace NutritionTrackingApp.Tests.Configuration;

public class DotEnvLoaderTests
{
    [Fact]
    public void Parse_ValidLines_NormalizesKeysAndPreservesEqualsInValues()
    {
        var lines = new[]
        {
            "# Comment line",
            "",
            "ConnectionStrings__DefaultConnection=Server=(localdb)\\mssqllocaldb;Database=NutritionTrackingDb;Trusted_Connection=True",
            "export Auth__Jwt__SecretKey=\"MY_SUPER_SECRET_KEY_AT_LEAST_32_CHARS\"",
            "Auth__Google__ClientId='google-client-id-123'",
            "ExternalFoodApis__ProviderMode=OpenFoodFactsOnly",
            "ExternalFoodApis__Spoonacular__ApiKey=",
            "MALFORMED_LINE_WITHOUT_EQUALS"
        };

        var result = DotEnvLoader.Parse(lines);

        Assert.Equal(4, result.Count);
        Assert.Equal(
            "Server=(localdb)\\mssqllocaldb;Database=NutritionTrackingDb;Trusted_Connection=True",
            result["ConnectionStrings:DefaultConnection"]);
        Assert.Equal("MY_SUPER_SECRET_KEY_AT_LEAST_32_CHARS", result["Auth:Jwt:SecretKey"]);
        Assert.Equal("google-client-id-123", result["Auth:Google:ClientId"]);
        Assert.Equal("OpenFoodFactsOnly", result["ExternalFoodApis:ProviderMode"]);
        Assert.False(result.ContainsKey("ExternalFoodApis:Spoonacular:ApiKey"));
    }

    [Fact]
    public void FindDotEnvFile_NestedDirectory_FindsParentDotEnv()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"nta-dotenv-{Guid.NewGuid():N}");
        var nestedDir = Path.Combine(tempRoot, "src", "NutritionTrackingApp.Api");
        Directory.CreateDirectory(nestedDir);

        try
        {
            var expectedPath = Path.Combine(tempRoot, ".env");
            File.WriteAllText(expectedPath, "Auth__Jwt__SecretKey=test-secret");

            var found = DotEnvLoader.FindDotEnvFile(nestedDir);

            Assert.Equal(expectedPath, found);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void AddDotEnvFile_OverridesDefaultsButPreservesEnvironmentVariablesPrecedence()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"nta-dotenv-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        var envVarKey = $"NTA_TEST_ENV_OVERRIDE_{Guid.NewGuid():N}";

        try
        {
            File.WriteAllText(
                Path.Combine(tempRoot, ".env"),
                $"Auth__Jwt__SecretKey=FROM_DOTENV_FILE\n{envVarKey}=FROM_DOTENV_FILE\n");

            Environment.SetEnvironmentVariable(envVarKey, "FROM_OS_ENV");

            var builder = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Auth:Jwt:SecretKey"] = "FROM_APPSETTINGS"
                })
                .AddEnvironmentVariables();

            DotEnvLoader.AddDotEnvFile(builder, tempRoot);

            var config = builder.Build();

            Assert.Equal("FROM_DOTENV_FILE", config["Auth:Jwt:SecretKey"]);
            Assert.Equal("FROM_OS_ENV", config[envVarKey]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(envVarKey, null);
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void AddDotEnvFile_MissingFile_DoesNotThrow()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"nta-dotenv-missing-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            var builder = new ConfigurationBuilder();
            var exception = Record.Exception(() => DotEnvLoader.AddDotEnvFile(builder, tempRoot));
            Assert.Null(exception);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }
}
