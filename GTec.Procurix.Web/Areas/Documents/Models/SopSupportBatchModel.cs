using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.Documents.Models;

public sealed class SopSupportBatchModel
{
    [Required]
    public int? ParentId { get; set; }
    [Required]
    public int? ApplicableVersionId { get; set; }
    public string? ParentToken { get; set; }
    public string? ReturnUrl { get; set; }
    public List<IFormFile> Files { get; set; } = new();
}
