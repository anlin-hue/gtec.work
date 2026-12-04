namespace GTec.Domain.Entities;

public sealed class ProductSkuPhoto
{
    public long Id { get; set; }
    public int ProductSkuId { get; set; }
    public int FileMasterId { get; set; }
    public string? PhotoType { get; set; }
    public string? Caption { get; set; }
    public bool IsPrimary { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public ProductSku ProductSku { get; set; } = null!;
    public FileMaster FileMaster { get; set; } = null!;
}
