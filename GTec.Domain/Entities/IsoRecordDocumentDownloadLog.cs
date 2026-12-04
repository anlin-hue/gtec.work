using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// ISO 記錄文件下載紀錄，記錄下載到版本層級。
    /// </summary>
    public class IsoRecordDocumentDownloadLog
    {
        public int Id { get; set; }
        public int RecordDocumentId { get; set; }
        public int? RecordDocumentVersionId { get; set; }
        public int? FileMasterId { get; set; }
        public string? DownloadedById { get; set; }
        public DateTime DownloadedAt { get; set; }
        public string? DownloadFileName { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
        public string? Remark { get; set; }

        public IsoRecordDocument RecordDocument { get; set; } = null!;
        public IsoRecordDocumentVersion? RecordDocumentVersion { get; set; }
        public FileMaster? FileMaster { get; set; }
    }
}
