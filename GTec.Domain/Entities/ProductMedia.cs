namespace GTec.Domain.Entities;

public class ProductMedia
{
    public long Id { get; set; }
    public int ProductId { get; set; }
    public int FileMasterId { get; set; }
    public string MediaType { get; set; } = "IMAGE";
    public string? Title { get; set; }
    public string? Description { get; set; }
    public bool IsPrimary { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public string? CreatedById { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedById { get; set; }
    public Guid? CaptureUploadId { get; set; }
    public Product Product { get; set; } = null!;
    public FileMaster FileMaster { get; set; } = null!;
}
