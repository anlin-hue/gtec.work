namespace GTec.Procurix.Web.Areas.Pwa.Models;

public sealed class PwaAttachmentInfoViewModel
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long FileSizeBytes { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool CanPreview { get; set; }
    public string PreviewKind { get; set; } = "none";
    public string DownloadUrl { get; set; } = string.Empty;
    public string PreviewUrl { get; set; } = string.Empty;
    public string OpenUrl { get; set; } = string.Empty;
    public string DisplayFileSize => FileSizeBytes < 1024
        ? $"{FileSizeBytes} B"
        : FileSizeBytes < 1024 * 1024
            ? $"{FileSizeBytes / 1024D:0.#} KB"
            : $"{FileSizeBytes / 1024D / 1024D:0.#} MB";
}


public sealed class CreateExternalAttachmentShareResponse
{
    public string FileName { get; set; } = string.Empty;
    public string ShareUrl { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}
