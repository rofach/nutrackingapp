using System.Text.RegularExpressions;
using NutritionTrackingApp.Application.Options;

namespace NutritionTrackingApp.Infrastructure.ExternalApis;

internal static partial class OpenFoodFactsProductFilter
{
    private const string UkraineCountryTag = "en:ukraine";
    private const string UkraineBarcodePrefix = "482";
    private const string RussianLanguageTag = "en:russian";
    private const string UkrainianLanguageTag = "en:ukrainian";

    private static readonly string[] EuropeanBarcodePrefixes =
    [
        "30", "31", "32", "33", "34", "35", "36", "37",
        "40", "41", "42", "43", "44",
        "50", "520", "521", "531", "535", "539", "54", "560", "569", "57", "590", "594", "599",
        "64", "70", "73", "76",
        "80", "81", "82", "83", "84", "858", "859", "860", "87",
        "90", "91"
    ];

    [GeneratedRegex(@"[ыъэёЫЪЭЁ]", RegexOptions.Compiled)]
    private static partial Regex RussianSpecificLettersRegex();

    [GeneratedRegex(@"[іїєґІЇЄҐ]", RegexOptions.Compiled)]
    private static partial Regex UkrainianSpecificLettersRegex();

    [GeneratedRegex(@"\p{IsCyrillic}", RegexOptions.Compiled)]
    private static partial Regex CyrillicRegex();

    public static IReadOnlyList<OpenFoodFactsProductItem> FilterAndRank(
        IEnumerable<OpenFoodFactsProductItem> items,
        OpenFoodFactsOptions options)
    {
        var maxResults = Math.Clamp(options.MaxResults, 1, 100);

        return items
            .Select((item, index) => (Item: item, Index: index))
            .Where(x => IsAllowed(x.Item, options))
            .OrderBy(x => GetPriorityTier(x.Item, options))
            .ThenBy(x => HasNutriments(x.Item) ? 0 : 1)
            .ThenBy(x => x.Index)
            .Take(maxResults)
            .Select(x => x.Item)
            .ToList();
    }

    public static bool IsAllowed(OpenFoodFactsProductItem item, OpenFoodFactsOptions options)
    {
        if (string.IsNullOrWhiteSpace(item.Code))
            return false;

        var code = item.Code.Trim();
        if (HasExcludedBarcodePrefix(code, options.ExcludedBarcodePrefixes))
            return false;

        if (HasExcludedCountry(item.Countries, options.ExcludedCountries) ||
            HasExcludedCountry(item.Origins, options.ExcludedCountries))
        {
            return false;
        }

        var resolvedName = ResolveProductName(item, options.FilterRussianLanguage);
        if (string.IsNullOrWhiteSpace(resolvedName))
            return false;

        if (!options.FilterRussianLanguage)
            return true;

        if (IsRussianCode(item.Lang) || IsRussianCode(item.Lc))
            return false;

        var hasRussianLangTag = ContainsTag(item.Languages, RussianLanguageTag);
        var hasUkrainianLangTag = ContainsTag(item.Languages, UkrainianLanguageTag);
        var hasValidUkrainianName = HasValidUkrainianName(item);

        if (hasRussianLangTag && !hasUkrainianLangTag && !hasValidUkrainianName)
            return false;

        if (ContainsRussianSpecificLetters(resolvedName))
            return false;

        var hasUkrainianContext = HasUkrainianContext(item, code, resolvedName, hasValidUkrainianName);
        if (ContainsCyrillic(resolvedName) && !hasUkrainianContext)
            return false;

        if (!hasUkrainianContext && item.GetBrandValues().Any(ContainsRussianSpecificLetters))
            return false;

        return true;
    }

    public static string? ResolveProductName(OpenFoodFactsProductItem item, bool filterRussianLanguage = true)
    {
        if (!string.IsNullOrWhiteSpace(item.ProductNameUk))
        {
            var uk = item.ProductNameUk.Trim();
            if (!filterRussianLanguage || !ContainsRussianSpecificLetters(uk))
                return uk;
        }

        if (!string.IsNullOrWhiteSpace(item.ProductNameEn))
        {
            var en = item.ProductNameEn.Trim();
            if (!filterRussianLanguage || (!ContainsRussianSpecificLetters(en) && !ContainsCyrillic(en)))
                return en;
        }

        return item.ProductName?.Trim();
    }

    public static int GetPriorityTier(OpenFoodFactsProductItem item, OpenFoodFactsOptions options)
    {
        var code = item.Code?.Trim() ?? string.Empty;

        if (MatchesCountryList(item.Countries, options.PriorityCountries) ||
            code.StartsWith(UkraineBarcodePrefix, StringComparison.Ordinal) ||
            IsUkrainianCode(item.Lang) ||
            HasValidUkrainianName(item))
        {
            return 0;
        }

        if (MatchesCountryList(item.Countries, options.EuropeanCountries) ||
            IsEuropeanBarcode(code))
        {
            return 1;
        }

        return 2;
    }

    private static bool HasNutriments(OpenFoodFactsProductItem item)
    {
        var n = item.Nutriments;
        if (n is null)
            return false;

        return (n.EnergyKcal100g.HasValue && n.EnergyKcal100g.Value > 0) ||
               (n.Proteins100g.HasValue && n.Proteins100g.Value > 0) ||
               (n.Fat100g.HasValue && n.Fat100g.Value > 0) ||
               (n.Carbohydrates100g.HasValue && n.Carbohydrates100g.Value > 0);
    }

    private static bool HasUkrainianContext(
        OpenFoodFactsProductItem item,
        string code,
        string resolvedName,
        bool hasValidUkrainianName)
    {
        return hasValidUkrainianName ||
               IsUkrainianCode(item.Lang) ||
               IsUkrainianCode(item.Lc) ||
               ContainsTag(item.Countries, UkraineCountryTag) ||
               code.StartsWith(UkraineBarcodePrefix, StringComparison.Ordinal) ||
               ContainsUkrainianSpecificLetters(resolvedName);
    }

    private static bool HasValidUkrainianName(OpenFoodFactsProductItem item) =>
        !string.IsNullOrWhiteSpace(item.ProductNameUk) &&
        !ContainsRussianSpecificLetters(item.ProductNameUk);

    private static bool HasExcludedBarcodePrefix(string code, IEnumerable<string>? excludedPrefixes)
    {
        if (excludedPrefixes is null)
            return false;

        foreach (var rawPrefix in excludedPrefixes)
        {
            var prefix = rawPrefix?.Trim();
            if (!string.IsNullOrEmpty(prefix) && code.StartsWith(prefix, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool HasExcludedCountry(IEnumerable<string>? itemCountries, IEnumerable<string>? excludedCountries) =>
        MatchesCountryList(itemCountries, excludedCountries);

    private static bool MatchesCountryList(IEnumerable<string>? itemCountries, IEnumerable<string>? targetCountries)
    {
        if (itemCountries is null || targetCountries is null)
            return false;

        var targetSet = new HashSet<string>(
            targetCountries.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()),
            StringComparer.OrdinalIgnoreCase);

        if (targetSet.Count == 0)
            return false;

        return itemCountries.Any(c => !string.IsNullOrWhiteSpace(c) && targetSet.Contains(c.Trim()));
    }

    private static bool ContainsTag(IEnumerable<string>? tags, string targetTag) =>
        tags is not null && tags.Any(t => string.Equals(t?.Trim(), targetTag, StringComparison.OrdinalIgnoreCase));

    private static bool IsEuropeanBarcode(string code) =>
        !string.IsNullOrEmpty(code) &&
        EuropeanBarcodePrefixes.Any(prefix => code.StartsWith(prefix, StringComparison.Ordinal));

    private static bool IsRussianCode(string? lang) =>
        string.Equals(lang?.Trim(), "ru", StringComparison.OrdinalIgnoreCase);

    private static bool IsUkrainianCode(string? lang) =>
        string.Equals(lang?.Trim(), "uk", StringComparison.OrdinalIgnoreCase);

    private static bool ContainsRussianSpecificLetters(string text) =>
        RussianSpecificLettersRegex().IsMatch(text);

    private static bool ContainsUkrainianSpecificLetters(string text) =>
        UkrainianSpecificLettersRegex().IsMatch(text);

    private static bool ContainsCyrillic(string text) =>
        CyrillicRegex().IsMatch(text);
}
