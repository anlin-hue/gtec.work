using GTec.Application.Documents;
using GTec.Application.Documents.Dtos;
using Microsoft.Extensions.Localization;

namespace GTec.Procurix.Web.Localization;

public static class InternalDocumentDisplay
{
    public static string Type(string? code, IStringLocalizer<SharedResource> text)
    {
        var key = "Documents.Type." + code;
        var value = text[key];
        return value.ResourceNotFound ? InternalDocumentConstants.GetDocumentTypeText(code) : value.Value;
    }

    public static string Option(InternalDocumentCategoryOptionDto category, IStringLocalizer<SharedResource> text)
        => string.IsNullOrWhiteSpace(category.CategoryCode)
            ? Category(category.DocumentType, category.CategoryCode, category.CategoryName, text)
            : $"{category.CategoryCode} {Category(category.DocumentType, category.CategoryCode, category.CategoryName, text)}";

    public static string Root(InternalDocumentRootNavigationDto? root, IStringLocalizer<SharedResource> text)
        => Category(root?.DocumentType, root?.CategoryCode, root?.CategoryName, text);

    public static string Category(string? type, string? code, string? name, IStringLocalizer<SharedResource> text)
        => (type == InternalDocumentConstants.Sop && code == "SOP_ROOT" && name == "標準作業程序") || (type == InternalDocumentConstants.SopSupport && code == "SOP_SUPPORT_ROOT" && name == "SOP 配套文件")
            ? Type(type, text) : name ?? string.Empty;
}
