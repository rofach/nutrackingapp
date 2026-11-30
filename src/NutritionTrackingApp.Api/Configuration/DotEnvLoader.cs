using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Memory;

namespace NutritionTrackingApp.Api.Configuration;

public static class DotEnvLoader
{
    private const string DotEnvFileName = ".env";

    public static void AddDotEnvFile(IConfigurationBuilder configuration, string startDirectory)
    {
        var envFilePath = FindDotEnvFile(startDirectory);
        if (envFilePath is null)
        {
            return;
        }

        var entries = Parse(File.ReadAllLines(envFilePath));
        if (entries.Count == 0)
        {
            return;
        }

        var source = new MemoryConfigurationSource { InitialData = entries };
        var envVarSourceIndex = FindLastEnvironmentVariablesSourceIndex(configuration.Sources);

        if (envVarSourceIndex >= 0)
        {
            configuration.Sources.Insert(envVarSourceIndex, source);
        }
        else
        {
            configuration.Add(source);
        }
    }

    public static string? FindDotEnvFile(string startDirectory)
    {
        if (string.IsNullOrWhiteSpace(startDirectory))
        {
            return null;
        }

        var current = new DirectoryInfo(startDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, DotEnvFileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return null;
    }

    public static Dictionary<string, string?> Parse(IEnumerable<string> lines)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("export ", StringComparison.Ordinal))
            {
                line = line["export ".Length..].TrimStart();
            }

            var separatorIndex = line.IndexOf('=');
            if (separatorIndex <= 0)
            {
                continue;
            }

            var key = line[..separatorIndex].Trim();
            if (string.IsNullOrEmpty(key))
            {
                continue;
            }

            var value = Unquote(line[(separatorIndex + 1)..].Trim());
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            var normalizedKey = key.Replace("__", ConfigurationPath.KeyDelimiter, StringComparison.Ordinal);
            result[normalizedKey] = value;
        }

        return result;
    }

    private static string Unquote(string value)
    {
        if (value.Length < 2)
        {
            return value;
        }

        if (value[0] == '"' && value[^1] == '"')
        {
            return value[1..^1]
                .Replace("\\\"", "\"", StringComparison.Ordinal)
                .Replace("\\\\", "\\", StringComparison.Ordinal)
                .Replace("\\n", "\n", StringComparison.Ordinal);
        }

        if (value[0] == '\'' && value[^1] == '\'')
        {
            return value[1..^1];
        }

        return value;
    }

    private static int FindLastEnvironmentVariablesSourceIndex(IList<IConfigurationSource> sources)
    {
        for (var i = sources.Count - 1; i >= 0; i--)
        {
            if (sources[i] is EnvironmentVariablesConfigurationSource)
            {
                return i;
            }
        }

        return -1;
    }
}
