namespace GTec.Procurix.Web.Models.Documents;
public sealed class DocumentCenterViewModel
{
    public bool CanViewCompanyDocuments { get; set; }
    public bool CanViewIso { get; set; }
    public int Total { get; set; }
    public int Published { get; set; }
    public int Draft { get; set; }
    public int Archived { get; set; }
    public int Updated30Days { get; set; }
    public int Upcoming { get; set; }
    public IReadOnlyList<DocumentCenterRecentItem> Recent { get; set; } = Array.Empty<DocumentCenterRecentItem>();
}
public sealed class DocumentCenterRecentItem
{
    public int Id { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string? Version { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}
