namespace GTec.Domain.Entities;

/// <summary>Fixed hierarchy: Warehouse → Zone → Rack → Level. Containers are WarehouseBin.</summary>
public class WarehouseLocation
{
    public int Id { get; set; }
    public int WarehouseId { get; set; }
    public int? ParentLocationId { get; set; }
    public string LocationType { get; set; } = "Zone";
    public string SegmentCode { get; set; } = null!;
    public string LocationCode { get; set; } = null!;
    public string LocationName { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}
