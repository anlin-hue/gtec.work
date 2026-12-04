namespace GTec.Application.Localization;

public static class SupportedLanguages
{
    public const string Default = "zh-TW";
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[] { Default, "en-US" });
    public static string? Normalize(string? value) => All.FirstOrDefault(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase));
}
public interface ICurrentCulture { string Name { get; } }
public sealed record LocalizedCodeList(int Id, string CodeType, string Code, string Name, string? Description, int SortOrder, bool IsActive);
public sealed record LocalizedUnit(int Id, string UnitCode, string UnitName, string DisplaySymbol, string? Description);
public interface ILocalizationLookupService
{
    Task<IReadOnlyList<LocalizedCodeList>> CodeListsAsync(IEnumerable<string> codeTypes, CancellationToken ct = default);
    Task<IReadOnlyDictionary<string,string>> UnitDisplayMapAsync(IReadOnlyDictionary<string,string> original,CancellationToken ct = default);
    Task<IReadOnlyDictionary<int, LocalizedUnit>> UnitsAsync(IEnumerable<int> ids, CancellationToken ct = default);
}
// Reuse this per-field fallback for future master translation tables.
public static class TranslationFallback
{
    public static string? Text<T>(IEnumerable<T> translations, string culture, Func<T,string> language, Func<T,string?> text, string? original)
    {
        foreach (var candidate in new[] { culture, SupportedLanguages.Default }.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var value = translations.Where(x => string.Equals(language(x), candidate, StringComparison.OrdinalIgnoreCase))
                .Select(text).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
            if (value is not null) return value;
        }
        return original;
    }
}
