using GTec.Domain.Inventory;

namespace GTec.Domain.Entities;

/// <summary>Company-wide movable container. Retire instead of deleting; its code is permanent.</summary>
public sealed class WarehouseBin
{
    public int Id { get; set; }
    public string BinCode { get; set; } = null!;
    public string? BinName { get; set; }
    public int? CurrentWarehouseLocationId { get; set; }
    public string Status { get; set; } = InventoryCodes.BinStatuses.Unassigned;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = null!;
    public WarehouseLocation? CurrentWarehouseLocation { get; set; }
}
