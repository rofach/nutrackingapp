using System.Text;
using System.Text.RegularExpressions;
using NutritionTrackingApp.Application.Options;

namespace NutritionTrackingApp.Infrastructure.ExternalApis;

internal static partial class OpenFoodFactsQueryBuilder
{
    private const string SearchFields =
        "code,product_name,product_name_uk,product_name_en,lang,lc,languages,countries,origins,brands,categories,nutriments,allergens,traces,labels,ingredients_analysis,ingredients_text,ingredients_text_uk,ingredients_text_en,image_front_url,image_front_small_url,image_url";

    private static readonly HashSet<string> LuceneOperators = new(StringComparer.Ordinal)
    {
        "AND", "OR", "NOT", "TO"
    };

    [GeneratedRegex(@"[+\-&|!(){}\[\]^""~*?:\\/]+", RegexOptions.Compiled)]
    private static partial Regex LuceneSpecialCharsRegex();

    public static string SanitizeSearchTerms(string rawQuery)
    {
        if (string.IsNullOrWhiteSpace(rawQuery))
            return string.Empty;

        var cleaned = LuceneSpecialCharsRegex().Replace(rawQuery, " ");
        var tokens = cleaned
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(token => LuceneOperators.Contains(token) ? token.ToLowerInvariant() : token)
            .ToArray();

        return tokens.Length == 0 ? string.Empty : string.Join(' ', tokens);
    }

    public static string BuildLuceneQuery(string sanitizedTerms, OpenFoodFactsOptions options)
    {
        var termGroup = sanitizedTerms.Contains(' ')
            ? $"({sanitizedTerms})"
            : sanitizedTerms;

        var boostClauses = new List<string> { termGroup };

        var priorityCountries = NormalizeTags(options.PriorityCountries);
        if (priorityCountries.Count > 0)
        {
            var countriesExpr = BuildOrExpression(priorityCountries);
            boostClauses.Add($"({termGroup} AND countries:{countriesExpr}^10)");
        }

        var europeanCountries = NormalizeTags(options.EuropeanCountries);
        if (europeanCountries.Count > 0)
        {
            var euExpr = BuildOrExpression(europeanCountries);
            boostClauses.Add($"({termGroup} AND countries:{euExpr}^4)");
        }

        var sb = new StringBuilder();
        sb.Append('(');
        sb.Append(string.Join(" OR ", boostClauses));
        sb.Append(')');

        foreach (var prefix in NormalizePrefixes(options.ExcludedBarcodePrefixes))
        {
            sb.Append($" -code:{prefix}*");
        }

        foreach (var country in NormalizeTags(options.ExcludedCountries))
        {
            sb.Append($" -countries:\"{country}\" -origins:\"{country}\"");
        }

        if (options.FilterRussianLanguage)
        {
            sb.Append(" -lang:ru -(languages:\"en:russian\" AND -languages:\"en:ukrainian\")");
        }

        return sb.ToString();
    }

    public static string BuildSearchUrl(string rawQuery, OpenFoodFactsOptions options)
    {
        var sanitized = SanitizeSearchTerms(rawQuery);
        if (string.IsNullOrEmpty(sanitized))
            return string.Empty;

        var luceneQuery = BuildLuceneQuery(sanitized, options);
        var pageSize = Math.Clamp(options.FetchPageSize, 1, 100);

        var sb = new StringBuilder("search?q=");
        sb.Append(Uri.EscapeDataString(luceneQuery));

        var langs = options.SearchLanguages
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

        if (langs.Count == 0)
            langs = ["uk", "en"];

        foreach (var lang in langs)
        {
            sb.Append("&langs=");
            sb.Append(Uri.EscapeDataString(lang));
        }

        sb.Append($"&page_size={pageSize}&fields={SearchFields}");
        return sb.ToString();
    }

    private static string BuildOrExpression(IReadOnlyList<string> tags)
    {
        if (tags.Count == 1)
            return $"\"{tags[0]}\"";

        return "(" + string.Join(" OR ", tags.Select(t => $"\"{t}\"")) + ")";
    }

    private static List<string> NormalizeTags(IEnumerable<string>? tags) =>
        tags?
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Trim().ToLowerInvariant().Replace("\"", string.Empty))
            .Distinct()
            .ToList() ?? [];

    private static List<string> NormalizePrefixes(IEnumerable<string>? prefixes) =>
        prefixes?
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => new string(p.Trim().Where(char.IsDigit).ToArray()))
            .Where(p => p.Length > 0)
            .Distinct()
            .ToList() ?? [];
}
