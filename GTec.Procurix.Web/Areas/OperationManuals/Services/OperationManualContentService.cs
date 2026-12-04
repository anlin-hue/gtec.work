using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using GTec.Procurix.Web.Areas.OperationManuals.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace GTec.Procurix.Web.Areas.OperationManuals.Services;

public sealed partial class OperationManualContentService : IOperationManualContentService
{
    private static readonly IReadOnlyDictionary<string, ManualDefinition> Definitions =
        new Dictionary<string, ManualDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["basic"] = new("系統基本操作", "登入、導覽、搜尋、資料選擇、表單與共通介面操作方式。", "ki-filled ki-setting-2"),
            ["projects"] = new("專案管理", "專案、成員、進度、預算、合約及相關作業的操作方式。", "ki-filled ki-briefcase"),
            ["documents"] = new("公司文件中心", "公司文件的查詢、新增、閱讀、版本與存取範圍操作方式。", "ki-filled ki-files"),
            ["iso"] = new("ISO 文件管理", "ISO 標準文件、表單、紀錄文件、版本與權限操作方式。", "ki-filled ki-document"),
            ["assets"] = new("資產管理", "電腦資產、總務資產、異動、借用、維修、報廢及盤點操作方式。", "ki-filled ki-devices")
        };

    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<OperationManualContentService> _logger;

    public OperationManualContentService(
        IWebHostEnvironment environment,
        ILogger<OperationManualContentService> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    public async Task<OperationManualViewModel> LoadAsync(
        string systemKey,
        CancellationToken cancellationToken = default)
    {
        if (!Definitions.TryGetValue(systemKey, out var definition))
        {
            throw new KeyNotFoundException($"找不到操作文件系統：{systemKey}");
        }

        var markdownPath = OperationManualPathResolver.GetMarkdownPath(_environment, systemKey);

        if (!File.Exists(markdownPath))
        {
            _logger.LogError("Operation manual markdown file was not found. Path: {Path}", markdownPath);
            throw new FileNotFoundException("找不到操作文件內容。", markdownPath);
        }

        var markdown = await File.ReadAllTextAsync(markdownPath, cancellationToken);
        var renderResult = Render(markdown, systemKey);

        return new OperationManualViewModel
        {
            SystemKey = systemKey,
            Title = definition.Title,
            Description = definition.Description,
            IconClass = definition.IconClass,
            HtmlContent = renderResult.Html,
            TocItems = renderResult.TocItems,
            LastUpdatedAt = File.GetLastWriteTime(markdownPath)
        };
    }

    private RenderResult Render(string markdown, string systemKey)
    {
        var normalized = markdown.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var lines = normalized.Split('\n');
        var html = new StringBuilder();
        var tocItems = new List<OperationManualTocItem>();
        var paragraph = new List<string>();
        var listItems = new List<string>();
        var listType = string.Empty;
        var sectionOpen = false;
        var codeOpen = false;
        var codeLines = new List<string>();
        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void EnsureSection()
        {
            if (sectionOpen)
            {
                return;
            }

            html.AppendLine("<section class=\"kt-card operation-manual-section\">");
            html.AppendLine("<div class=\"kt-card-content p-7\">");
            sectionOpen = true;
        }

        void FlushParagraph()
        {
            if (paragraph.Count == 0)
            {
                return;
            }

            EnsureSection();
            html.Append("<p>");
            html.Append(RenderInline(string.Join(" ", paragraph)));
            html.AppendLine("</p>");
            paragraph.Clear();
        }

        void FlushList()
        {
            if (listItems.Count == 0)
            {
                return;
            }

            EnsureSection();
            var tag = listType == "ol" ? "ol" : "ul";
            html.Append('<').Append(tag).AppendLine(">");
            foreach (var item in listItems)
            {
                html.Append("<li>").Append(RenderInline(item)).AppendLine("</li>");
            }
            html.Append("</").Append(tag).AppendLine(">");
            listItems.Clear();
            listType = string.Empty;
        }

        void FlushBlocks()
        {
            FlushParagraph();
            FlushList();
        }

        void CloseSection()
        {
            FlushBlocks();
            if (!sectionOpen)
            {
                return;
            }

            html.AppendLine("</div>");
            html.AppendLine("</section>");
            sectionOpen = false;
        }

        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var trimmed = line.Trim();

            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                FlushBlocks();
                if (!codeOpen)
                {
                    codeOpen = true;
                    codeLines.Clear();
                }
                else
                {
                    EnsureSection();
                    html.Append("<pre><code>")
                        .Append(WebUtility.HtmlEncode(string.Join("\n", codeLines)))
                        .AppendLine("</code></pre>");
                    codeOpen = false;
                    codeLines.Clear();
                }
                continue;
            }

            if (codeOpen)
            {
                codeLines.Add(line);
                continue;
            }

            if (string.IsNullOrWhiteSpace(trimmed))
            {
                FlushBlocks();
                continue;
            }

            var headingMatch = HeadingRegex().Match(trimmed);
            if (headingMatch.Success)
            {
                FlushBlocks();
                var level = headingMatch.Groups[1].Value.Length;
                var title = headingMatch.Groups[2].Value.Trim();
                var explicitId = headingMatch.Groups[3].Success ? headingMatch.Groups[3].Value : string.Empty;
                var id = CreateUniqueId(string.IsNullOrWhiteSpace(explicitId) ? title : explicitId, usedIds);

                if (level == 1)
                {
                    continue;
                }

                tocItems.Add(new OperationManualTocItem
                {
                    Id = id,
                    Title = title,
                    Level = Math.Min(level, 3)
                });

                if (level == 2)
                {
                    CloseSection();
                    html.Append("<section id=\"").Append(WebUtility.HtmlEncode(id))
                        .AppendLine("\" class=\"kt-card operation-manual-section scroll-mt-28\">");
                    html.AppendLine("<div class=\"kt-card-header py-7 px-7 flex-wrap gap-2\">");
                    html.AppendLine("<div class=\"kt-card-heading flex flex-col gap-1.5\">");
                    html.Append("<h2 class=\"kt-card-title\">")
                        .Append(RenderInline(title))
                        .AppendLine("</h2>");
                    html.AppendLine("</div></div>");
                    html.AppendLine("<div class=\"kt-card-content p-7\">");
                    sectionOpen = true;
                }
                else
                {
                    EnsureSection();
                    html.Append("<h3 id=\"").Append(WebUtility.HtmlEncode(id))
                        .Append("\" class=\"operation-manual-subheading scroll-mt-28\">")
                        .Append(RenderInline(title))
                        .AppendLine("</h3>");
                }
                continue;
            }

            var screenshotMatch = ScreenshotRegex().Match(trimmed);
            if (screenshotMatch.Success)
            {
                FlushBlocks();
                EnsureSection();
                html.AppendLine(RenderScreenshot(
                    systemKey,
                    screenshotMatch.Groups[1].Value,
                    screenshotMatch.Groups[2].Value));
                continue;
            }

            if (trimmed.StartsWith("> ", StringComparison.Ordinal))
            {
                FlushBlocks();
                EnsureSection();
                html.Append("<blockquote>")
                    .Append(RenderInline(trimmed[2..]))
                    .AppendLine("</blockquote>");
                continue;
            }

            var unorderedMatch = UnorderedListRegex().Match(trimmed);
            if (unorderedMatch.Success)
            {
                FlushParagraph();
                if (listItems.Count > 0 && listType != "ul")
                {
                    FlushList();
                }
                listType = "ul";
                listItems.Add(unorderedMatch.Groups[1].Value);
                continue;
            }

            var orderedMatch = OrderedListRegex().Match(trimmed);
            if (orderedMatch.Success)
            {
                FlushParagraph();
                if (listItems.Count > 0 && listType != "ol")
                {
                    FlushList();
                }
                listType = "ol";
                listItems.Add(orderedMatch.Groups[1].Value);
                continue;
            }

            if (trimmed == "---")
            {
                FlushBlocks();
                EnsureSection();
                html.AppendLine("<hr />");
                continue;
            }

            paragraph.Add(trimmed);
        }

        if (codeOpen)
        {
            EnsureSection();
            html.Append("<pre><code>")
                .Append(WebUtility.HtmlEncode(string.Join("\n", codeLines)))
                .AppendLine("</code></pre>");
        }

        CloseSection();

        return new RenderResult(html.ToString(), tocItems);
    }

    private string RenderScreenshot(string systemKey, string fileName, string caption)
    {
        var safeFileName = FileNameRegex().Replace(fileName, string.Empty);
        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            return string.Empty;
        }

        var imageUrl = $"/images/operation-manuals/{systemKey}/{safeFileName}.webp";
        var webRootPath = _environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
        var physicalPath = Path.Combine(
            webRootPath,
            "images",
            "operation-manuals",
            systemKey,
            safeFileName + ".webp");
        var encodedCaption = WebUtility.HtmlEncode(caption);
        var encodedFileName = WebUtility.HtmlEncode(safeFileName + ".webp");

        if (File.Exists(physicalPath))
        {
            return $"""
                <figure class="operation-manual-screenshot">
                    <button type="button" class="operation-manual-image-button" data-operation-manual-image="{imageUrl}" aria-label="開啟原始操作畫面：{encodedCaption}">
                        <img src="{imageUrl}" alt="{encodedCaption}" width="1920" height="1080" loading="lazy" />
                    </button>
                    <figcaption>{encodedCaption}</figcaption>
                </figure>
                """;
        }

        return $"""
            <figure class="operation-manual-screenshot operation-manual-placeholder">
                <div class="operation-manual-placeholder-frame" role="img" aria-label="待補操作畫面：{encodedCaption}">
                    <i class="ki-filled ki-picture text-4xl text-primary"></i>
                    <div class="text-base font-semibold text-mono">待補操作畫面（1920 × 1080）</div>
                    <div class="text-sm text-secondary-foreground">{encodedFileName}</div>
                    <div class="text-sm text-foreground">{encodedCaption}</div>
                </div>
                <figcaption>{encodedCaption}</figcaption>
            </figure>
            """;
    }

    private static string RenderInline(string value)
    {
        var encoded = WebUtility.HtmlEncode(value);

        encoded = InlineCodeRegex().Replace(encoded, "<code>$1</code>");
        encoded = BoldRegex().Replace(encoded, "<strong>$1</strong>");
        encoded = LinkRegex().Replace(encoded, match =>
        {
            var label = match.Groups[1].Value;
            var url = WebUtility.HtmlDecode(match.Groups[2].Value);
            if (!IsSafeUrl(url))
            {
                return label;
            }

            var target = url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                         url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                ? " target=\"_blank\" rel=\"noopener\""
                : string.Empty;

            return $"<a href=\"{WebUtility.HtmlEncode(url)}\"{target}>{label}</a>";
        });

        return encoded;
    }

    private static bool IsSafeUrl(string url) =>
        url.StartsWith("/", StringComparison.Ordinal) ||
        url.StartsWith("#", StringComparison.Ordinal) ||
        url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
        url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);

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

    private sealed record ManualDefinition(string Title, string Description, string IconClass);
    private sealed record RenderResult(string Html, IReadOnlyList<OperationManualTocItem> TocItems);

    [GeneratedRegex(@"^(#{1,3})\s+(.+?)(?:\s+\{#([A-Za-z0-9_-]+)\})?\s*$")]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^\{\{screenshot:([A-Za-z0-9_-]+)\|(.+?)\}\}$")]
    private static partial Regex ScreenshotRegex();

    [GeneratedRegex(@"^[-*]\s+(.+)$")]
    private static partial Regex UnorderedListRegex();

    [GeneratedRegex(@"^\d+\.\s+(.+)$")]
    private static partial Regex OrderedListRegex();

    [GeneratedRegex(@"`([^`]+)`")]
    private static partial Regex InlineCodeRegex();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex BoldRegex();

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)]+)\)")]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"[^A-Za-z0-9_-]")]
    private static partial Regex FileNameRegex();
}
