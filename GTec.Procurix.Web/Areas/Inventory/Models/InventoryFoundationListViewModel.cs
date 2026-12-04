using GTec.Domain.Entities;

namespace GTec.Procurix.Web.Areas.Inventory.Models;

public sealed class InventoryFoundationListViewModel : WarehouseManagementListState
{
    public IReadOnlyList<Warehouse> FilterWarehouses { get; set; } = Array.Empty<Warehouse>();
    public IReadOnlyList<Warehouse> Warehouses { get; set; } = Array.Empty<Warehouse>();
    public IReadOnlyList<InventoryFoundationLocationRow> Locations { get; set; } = Array.Empty<InventoryFoundationLocationRow>();
}

public sealed record InventoryFoundationLocationRow(int Id, string WarehouseCode, string LocationCode,
    string LocationName, string LocationType, string? ParentCode, bool IsActive);
