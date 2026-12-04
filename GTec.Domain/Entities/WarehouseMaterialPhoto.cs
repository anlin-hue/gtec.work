namespace GTec.Domain.Entities;

public sealed class WarehouseMaterialPhoto
{
    public long Id { get; set; }
    public int WarehouseId { get; set; }
    public int ProductSkuId { get; set; }
    public int FileMasterId { get; set; }
    public FileMaster FileMaster { get; set; } = null!;
    public bool IsPrimary { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
