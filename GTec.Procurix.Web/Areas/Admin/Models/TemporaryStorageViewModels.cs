namespace GTec.Procurix.Web.Areas.Admin.Models;

public sealed class TemporaryStorageIndexViewModel
{
    public long TotalBytes { get; set; }
    public long ExpiredBytes { get; set; }
    public int TotalFiles { get; set; }
    public int ExpiredFiles { get; set; }
    public int TotalCount { get; set; }
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Keyword { get; set; }
    public string? Lifecycle { get; set; }
    public string? ModuleCode { get; set; }
    public bool? IsExpired { get; set; }
    public DateTime? CreatedFrom { get; set; }
    public DateTime? CreatedTo { get; set; }
    public List<string> ModuleOptions { get; set; } = new();
    public List<TemporaryStorageItemViewModel> Items { get; set; } = new();
}

public sealed class TemporaryStorageItemViewModel
{
    public int Id { get; set; }
    public string FileName { get; set; } = "";
    public string ModuleCode { get; set; } = "";
    public string ReferenceType { get; set; } = "";
    public string ReferenceId { get; set; } = "";
    public string Lifecycle { get; set; } = "";
    public long SizeBytes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public string ObjectName { get; set; } = "";
}
