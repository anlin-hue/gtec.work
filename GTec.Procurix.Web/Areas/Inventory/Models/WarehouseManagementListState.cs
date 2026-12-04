using Microsoft.AspNetCore.Http;
namespace GTec.Procurix.Web.Areas.Inventory.Models;

// Presentation state shared by the three existing management routes.
public class WarehouseManagementListState
{
    public string BaseUrl { get; init; } = "/Inventory/Foundation/Index";
    public string? Mode { get; init; }
    public string Keyword { get; init; } = "";
    public int? WarehouseId { get; init; }
    public string? LocationType { get; init; }
    public string? Status { get; init; }
    public string? BinNumber { get; init; }
    public bool HasLocationFilter => Mode == "Location" && (WarehouseId.HasValue || LocationType != null || Status != null);
    public bool IncludeRetired { get; init; }
    public string Sort { get; init; } = "Code";
    public bool Descending { get; init; }
    public int Page { get; set; } = 1;
    public int PageSize { get; init; } = 20;
    public int TotalCount { get; set; }
    public int PageCount => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public string PageUrl(int page, string? sort = null, bool? descending = null, bool clearLocationFilters = false)
    {
        var values = new Dictionary<string, string?> {
            ["q"] = Keyword, ["sort"] = sort ?? Sort,
            ["descending"] = (descending ?? Descending).ToString().ToLowerInvariant(),
            ["page"] = Math.Clamp(page, 1, PageCount).ToString(), ["pageSize"] = PageSize.ToString()
        };
        if (Mode != null) values["mode"] = Mode;
        if (Mode == "Location") {
            values["warehouseId"] = clearLocationFilters ? null : WarehouseId?.ToString();
            values["locationType"] = clearLocationFilters ? null : LocationType;
            values["status"] = clearLocationFilters ? null : Status;
        }
        if (Mode == null) {
            values["retired"] = IncludeRetired.ToString().ToLowerInvariant();
            if (BinNumber != null) values["binNumber"] = BinNumber;
        }
        return BaseUrl + QueryString.Create(values).ToString();
    }
}
public sealed record WarehouseManagementSortHeader(WarehouseManagementListState State, string Key, string Text);
public sealed class WarehouseBinListViewModel : WarehouseManagementListState
{
    public IReadOnlyList<GTec.Application.Inventory.WarehouseBinRow> Items { get; init; } = Array.Empty<GTec.Application.Inventory.WarehouseBinRow>();
}
