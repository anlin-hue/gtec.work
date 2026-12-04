namespace GTec.Procurix.Web.Models;

public sealed class ExternalAttachmentShareViewModel
{
    public string Token { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public long FileSizeBytes { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsPdf { get; set; }
    public bool IsLineInAppBrowser { get; set; }
    public string DisplayFileSize => FileSizeBytes < 1024
        ? $"{FileSizeBytes} B"
        : FileSizeBytes < 1024 * 1024
            ? $"{FileSizeBytes / 1024D:0.#} KB"
            : $"{FileSizeBytes / 1024D / 1024D:0.#} MB";
}
