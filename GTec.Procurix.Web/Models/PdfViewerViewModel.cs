namespace GTec.Procurix.Web.Models;

public sealed class PdfViewerViewModel
{
    public required string Token { get; init; }
    public required string FileName { get; init; }
    public required string ContentUrl { get; init; }
    public required string DownloadUrl { get; init; }
}
