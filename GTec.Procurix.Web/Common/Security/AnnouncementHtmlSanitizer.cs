using Ganss.Xss;
using System.Net;
using System.Text.RegularExpressions;

namespace GTec.Procurix.Web.Common.Security;

public static class AnnouncementHtmlSanitizer
{
    private static readonly Regex HtmlTagRegex = new(@"<\s*[a-zA-Z][^>]*>", RegexOptions.Compiled);

    private static readonly string[] AllowedTags =
    {
        "p", "br", "strong", "b", "em", "i", "u", "s",
        "h2", "h3", "h4", "blockquote",
        "ul", "ol", "li",
        "a",
        "table", "thead", "tbody", "tfoot", "tr", "th", "td"
    };

    private static readonly string[] AllowedAttributes =
    {
        "href", "target", "rel", "title",
        "colspan", "rowspan", "scope",
        "class", "style"
    };

    private static readonly string[] AllowedCssProperties =
    {
        "text-align", "font-weight", "font-style", "text-decoration",
        "padding-left", "margin-left", "list-style-type"
    };

    public static string SanitizeForStorage(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        return CreateSanitizer().Sanitize(html.Trim());
    }

    public static string SanitizeForDisplay(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        var normalized = content.Trim();
        if (!HtmlTagRegex.IsMatch(normalized))
        {
            return $"<p>{WebUtility.HtmlEncode(normalized).Replace("\r\n", "<br />").Replace("\n", "<br />")}</p>";
        }

        return CreateSanitizer().Sanitize(normalized);
    }

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer();

        sanitizer.AllowedTags.Clear();
        foreach (var tag in AllowedTags)
        {
            sanitizer.AllowedTags.Add(tag);
        }

        sanitizer.AllowedAttributes.Clear();
        foreach (var attribute in AllowedAttributes)
        {
            sanitizer.AllowedAttributes.Add(attribute);
        }

        sanitizer.AllowedCssProperties.Clear();
        foreach (var property in AllowedCssProperties)
        {
            sanitizer.AllowedCssProperties.Add(property);
        }

        sanitizer.AllowedSchemes.Clear();
        sanitizer.AllowedSchemes.Add("http");
        sanitizer.AllowedSchemes.Add("https");
        sanitizer.AllowedSchemes.Add("mailto");

        return sanitizer;
    }
}
