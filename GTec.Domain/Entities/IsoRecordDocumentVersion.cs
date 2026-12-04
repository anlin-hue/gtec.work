using System;
using System.Collections.Generic;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// ISO 記錄文件版本，用於管理記錄文件補正、重傳與檔案版本。
    /// </summary>
    public class IsoRecordDocumentVersion
    {
        public int Id { get; set; }
        public int RecordDocumentId { get; set; }
        public string VersionNo { get; set; } = "1";
        public int? FileMasterId { get; set; }
        public string? OriginalFileName { get; set; }
        public string? DisplayFileName { get; set; }
        public string? ChangeReason { get; set; }
        public string? ChangeSummary { get; set; }
        public bool IsCurrent { get; set; }
        public string Status { get; set; } = "Archived";
        public int? ArchivedByEmployeeId { get; set; }
        public DateTime? ArchivedAt { get; set; }
        public int? ApprovedByEmployeeId { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public string? Remark { get; set; }
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }

        public IsoRecordDocument RecordDocument { get; set; } = null!;
        public FileMaster? FileMaster { get; set; }
        public ICollection<IsoRecordDocumentDownloadLog> DownloadLogs { get; set; } = new List<IsoRecordDocumentDownloadLog>();
    }
}
