using System.Globalization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Inventory.Lookup;

public static class StockLookupNavigation
{
    private const string ItemPrefix = "/Inventory/StockLookup/Item/";

    public static string? ItemReturnUrl(IUrlHelper url, string? candidate)
    {
        if (string.IsNullOrEmpty(candidate) || !url.IsLocalUrl(candidate)
            || !candidate.StartsWith(ItemPrefix, StringComparison.OrdinalIgnoreCase))
            return null;

        var path = candidate.AsSpan(ItemPrefix.Length);
        var end = path.IndexOfAny('?', '#');
        if (end >= 0) path = path[..end];
        return int.TryParse(path, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
            ? candidate : null;
    }
}
