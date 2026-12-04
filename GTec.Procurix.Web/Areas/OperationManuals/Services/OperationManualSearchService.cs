using System.Text;
using System.Text.RegularExpressions;
using GTec.Procurix.Web.Areas.OperationManuals.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace GTec.Procurix.Web.Areas.OperationManuals.Services;

public sealed partial class OperationManualSearchService : IOperationManualSearchService
{
    private static readonly IReadOnlyList<ManualDefinition> Definitions =
    [
        new("basic", "系統基本操作", "ki-filled ki-setting-2", 1),
        new("projects", "專案管理", "ki-filled ki-briefcase", 2),
        new("documents", "公司文件中心", "ki-filled ki-files", 3),
        new("iso", "ISO 文件管理", "ki-filled ki-document", 4),
        new("assets", "資產管理", "ki-filled ki-devices", 5)
    ];

    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<OperationManualSearchService> _logger;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private IReadOnlyList<SearchEntry> _entries = Array.Empty<SearchEntry>();
    private IReadOnlyDictionary<string, DateTime> _fileVersions = new Dictionary<string, DateTime>();

    public OperationManualSearchService(
        IWebHostEnvironment environment,
        ILogger<OperationManualSearchService> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    public async Task<OperationManualSearchViewModel> SearchAsync(
        string? query,
        string? systemKey,
        CancellationToken cancellationToken = default)
    {
        var displayQuery = (query ?? string.Empty).Trim();
        if (displayQuery.Length > 100)
        {
            displayQuery = displayQuery[..100];
        }

        var normalizedQuery = NormalizeText(displayQuery);
        var selectedSystem = Definitions.FirstOrDefault(x =>
            string.Equals(x.Key, systemKey, StringComparison.OrdinalIgnoreCase));

        if (string.IsNullOrWhiteSpace(normalizedQuery))
        {
            return new OperationManualSearchViewModel
            {
                Query = string.Empty,
                SelectedSystemKey = selectedSystem?.Key,
                Results = Array.Empty<OperationManualSearchResultItem>(),
                SystemOptions = Definitions.Select(x => new OperationManualSearchSystemOption
                {
                    Key = x.Key,
                    Title = x.Title,
                    IconClass = x.IconClass,
                    ResultCount = 0
                }).ToArray()
            };
        }

        await EnsureIndexAsync(cancellationToken);

        var tokens = normalizedQuery
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var matches = _entries
            .Where(entry => tokens.All(token => entry.SearchText.Contains(token, StringComparison.Ordinal)))
            .Select(entry => new
            {
                Entry = entry,
                Score = CalculateScore(entry, normalizedQuery, tokens)
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Entry.SystemOrder)
            .ThenBy(x => x.Entry.Sequence)
            .ToArray();

        var counts = matches
            .GroupBy(x => x.Entry.SystemKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.Count(), StringComparer.OrdinalIgnoreCase);

        var filtered = matches
            .Where(x => selectedSystem is null ||
                        string.Equals(x.Entry.SystemKey, selectedSystem.Key, StringComparison.OrdinalIgnoreCase))
            .Take(100)
            .Select(x => new OperationManualSearchResultItem
            {
                SystemKey = x.Entry.SystemKey,
                SystemName = x.Entry.SystemName,
                IconClass = x.Entry.IconClass,
                SectionTitle = x.Entry.SectionTitle,
                ParentSectionTitle = x.Entry.ParentSectionTitle,
                Excerpt = BuildExcerpt(x.Entry.PlainText, tokens),
                Url = x.Entry.Url,
                Score = x.Score,
                Sequence = x.Entry.Sequence
            })
            .ToArray();

        return new OperationManualSearchViewModel
        {
            Query = displayQuery,
            SelectedSystemKey = selectedSystem?.Key,
            Results = filtered,
            SystemOptions = Definitions.Select(x => new OperationManualSearchSystemOption
            {
                Key = x.Key,
                Title = x.Title,
                IconClass = x.IconClass,
                ResultCount = counts.GetValueOrDefault(x.Key)
            }).ToArray()
        };
    }

    private async Task EnsureIndexAsync(CancellationToken cancellationToken)
    {
        var currentVersions = GetCurrentFileVersions();
        if (!NeedsRefresh(currentVersions))
        {
            return;
        }

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            currentVersions = GetCurrentFileVersions();
            if (!NeedsRefresh(currentVersions))
            {
                return;
            }

            var entries = new List<SearchEntry>();
            foreach (var definition in Definitions)
            {
                var path = GetMarkdownPath(definition.Key);
                if (!File.Exists(path))
                {
                    _logger.LogWarning("Operation manual search skipped missing markdown file. Path: {Path}", path);
                    continue;
                }

                var markdown = await File.ReadAllTextAsync(path, cancellationToken);
                entries.AddRange(ParseEntries(markdown, definition));
            }

            _entries = entries;
            _fileVersions = currentVersions;
            _logger.LogInformation("Operation manual search index refreshed. EntryCount: {EntryCount}", entries.Count);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private IReadOnlyDictionary<string, DateTime> GetCurrentFileVersions()
    {
        var result = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        foreach (var definition in Definitions)
        {
            var path = GetMarkdownPath(definition.Key);
            result[definition.Key] = File.Exists(path)
                ? File.GetLastWriteTimeUtc(path)
                : DateTime.MinValue;
        }

        return result;
    }

    private bool NeedsRefresh(IReadOnlyDictionary<string, DateTime> currentVersions)
    {
        if (_entries.Count == 0 || _fileVersions.Count != currentVersions.Count)
        {
            return true;
        }

        return currentVersions.Any(item =>
            !_fileVersions.TryGetValue(item.Key, out var previous) || previous != item.Value);
    }

    private string GetMarkdownPath(string systemKey) =>
        OperationManualPathResolver.GetMarkdownPath(_environment, systemKey);

    private static IReadOnlyList<SearchEntry> ParseEntries(string markdown, ManualDefinition definition)
    {
        var normalized = markdown
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .TrimStart('\uFEFF');
        var lines = normalized.Split('\n');
        var results = new List<SearchEntry>();
        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var body = new List<string>();
        var parentTitle = string.Empty;
        var sectionTitle = string.Empty;
        var sectionId = string.Empty;
        var sequence = 0;

        void FlushSection()
        {
            if (string.IsNullOrWhiteSpace(sectionTitle))
            {
                body.Clear();
                return;
            }

            var plainText = CompactWhitespace(string.Join(" ", body));
            var combined = CompactWhitespace($"{definition.Title} {parentTitle} {sectionTitle} {plainText}");

            results.Add(new SearchEntry(
                definition.Key,
                definition.Title,
                definition.IconClass,
                definition.Order,
                sectionTitle,
                string.IsNullOrWhiteSpace(parentTitle) ||
                string.Equals(parentTitle, sectionTitle, StringComparison.Ordinal)
                    ? null
                    : parentTitle,
                plainText,
                NormalizeText(combined),
                $"/operation-manuals/{definition.Key}#{sectionId}",
                sequence++));

            body.Clear();
        }

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            var heading = HeadingRegex().Match(line);
            if (heading.Success)
            {
                var level = heading.Groups[1].Value.Length;
                var title = StripMarkdown(heading.Groups[2].Value);
                var explicitId = heading.Groups[3].Success ? heading.Groups[3].Value : string.Empty;

                if (level == 1)
                {
                    continue;
                }

                FlushSection();
                sectionId = CreateUniqueId(
                    string.IsNullOrWhiteSpace(explicitId) ? title : explicitId,
                    usedIds);

                if (level == 2)
                {
                    parentTitle = title;
                    sectionTitle = title;
                }
                else
                {
                    sectionTitle = title;
                }

                continue;
            }

            var screenshot = ScreenshotRegex().Match(line);
            if (screenshot.Success)
            {
                body.Add(screenshot.Groups[2].Value);
                continue;
            }

            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("```", StringComparison.Ordinal))
            {
                continue;
            }

            body.Add(StripMarkdown(line));
        }

        FlushSection();
        return results;
    }

    private static int CalculateScore(SearchEntry entry, string normalizedQuery, IReadOnlyList<string> tokens)
    {
        var normalizedSection = NormalizeText(entry.SectionTitle);
        var normalizedParent = NormalizeText(entry.ParentSectionTitle ?? string.Empty);
        var normalizedSystem = NormalizeText(entry.SystemName);
        var normalizedBody = NormalizeText(entry.PlainText);
        var score = 0;

        if (string.Equals(normalizedSection, normalizedQuery, StringComparison.Ordinal))
        {
            score += 160;
        }
        else if (normalizedSection.Contains(normalizedQuery, StringComparison.Ordinal))
        {
            score += 100;
        }

        if (normalizedParent.Contains(normalizedQuery, StringComparison.Ordinal))
        {
            score += 60;
        }

        if (normalizedSystem.Contains(normalizedQuery, StringComparison.Ordinal))
        {
            score += 40;
        }

        if (normalizedBody.Contains(normalizedQuery, StringComparison.Ordinal))
        {
            score += 35;
        }

        foreach (var token in tokens)
        {
            if (normalizedSection.Contains(token, StringComparison.Ordinal)) score += 35;
            if (normalizedParent.Contains(token, StringComparison.Ordinal)) score += 20;
            if (normalizedSystem.Contains(token, StringComparison.Ordinal)) score += 12;
            if (normalizedBody.Contains(token, StringComparison.Ordinal)) score += 8;
        }

        return score;
    }

    private static string BuildExcerpt(string plainText, IReadOnlyList<string> tokens)
    {
        var compact = CompactWhitespace(plainText);
        if (string.IsNullOrWhiteSpace(compact))
        {
            return "此章節提供相關操作步驟與注意事項。";
        }

        var normalized = NormalizeText(compact);
        var firstIndex = tokens
            .Select(token => normalized.IndexOf(token, StringComparison.Ordinal))
            .Where(index => index >= 0)
            .DefaultIfEmpty(0)
            .Min();

        var start = Math.Max(0, firstIndex - 45);
        var length = Math.Min(150, compact.Length - start);
        var excerpt = compact.Substring(start, length).Trim();

        if (start > 0) excerpt = "…" + excerpt;
        if (start + length < compact.Length) excerpt += "…";
        return excerpt;
    }

    private static string StripMarkdown(string value)
    {
        var text = LinkRegex().Replace(value, "$1");
        text = ScreenshotRegex().Replace(text, "$2");
        text = Regex.Replace(text, @"^\s*(?:[-*>]|\d+\.)\s*", string.Empty);
        text = Regex.Replace(text, @"[`*_~#]", string.Empty);
        text = Regex.Replace(text, @"\{#[A-Za-z0-9_-]+\}", string.Empty);
        return CompactWhitespace(text);
    }

    private static string NormalizeText(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
        normalized = Regex.Replace(normalized, @"[，、；;／/|]+", " ");
        return CompactWhitespace(normalized);
    }

    private static string CompactWhitespace(string value) =>
        Regex.Replace(value, @"\s+", " ").Trim();

    private static string CreateUniqueId(string source, ISet<string> usedIds)
    {
        var normalized = source.Trim().ToLowerInvariant();
        normalized = Regex.Replace(normalized, @"\s+", "-");
        normalized = Regex.Replace(normalized, @"[^a-z0-9\-\u4e00-\u9fff]", string.Empty);
        normalized = normalized.Trim('-');

        if (string.IsNullOrWhiteSpace(normalized))
        {
            normalized = "section";
        }

        var candidate = normalized;
        var suffix = 2;
        while (!usedIds.Add(candidate))
        {
            candidate = normalized + "-" + suffix;
            suffix++;
        }

        return candidate;
    }

    private sealed record ManualDefinition(
        string Key,
        string Title,
        string IconClass,
        int Order);

    private sealed record SearchEntry(
        string SystemKey,
        string SystemName,
        string IconClass,
        int SystemOrder,
        string SectionTitle,
        string? ParentSectionTitle,
        string PlainText,
        string SearchText,
        string Url,
        int Sequence);

    [GeneratedRegex(@"^(#{1,3})\s+(.+?)(?:\s+\{#([A-Za-z0-9_-]+)\})?\s*$")]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^\{\{screenshot:([A-Za-z0-9_-]+)\|(.+?)\}\}$")]
    private static partial Regex ScreenshotRegex();

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)]+)\)")]
    private static partial Regex LinkRegex();
}
