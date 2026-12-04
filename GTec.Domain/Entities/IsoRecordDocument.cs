using System;
using System.Collections.Generic;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// ISO 記錄文件主檔，用於管理已歸檔之 ISO 表單記錄與品質記錄。
    /// </summary>
    public class IsoRecordDocument
    {
        public int Id { get; set; }
        public string RecordNo { get; set; } = string.Empty;
        public string RecordTitle { get; set; } = string.Empty;
        public int SourceDocumentId { get; set; }
        public int? SourceDocumentVersionId { get; set; }
        public string FormCode { get; set; } = string.Empty;
        public string FormName { get; set; } = string.Empty;
        public int OwnerDepartmentId { get; set; }
        public int? ProjectId { get; set; }
        public int? EmployeeId { get; set; }
        public string ReferenceType { get; set; } = "General";
        public string ReferenceNo { get; set; } = string.Empty;
        public DateTime RecordDate { get; set; }
        public int SequenceNo { get; set; } = 1;
        public int? CurrentVersionId { get; set; }
        public string? CurrentVersionNo { get; set; }
        public int? RetentionYears { get; set; }
        public DateTime? RetentionUntil { get; set; }
        public string AccessLevel { get; set; } = "Department";
        public bool IsConfidential { get; set; }
        public string Status { get; set; } = "Archived";
        public string? Remark { get; set; }
        public bool IsActive { get; set; } = true;
        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }

        public IsoDocumentMaster SourceDocument { get; set; } = null!;
        public IsoDocumentVersion? SourceDocumentVersion { get; set; }
        public Department OwnerDepartment { get; set; } = null!;
        public Project? Project { get; set; }
        public Employee? Employee { get; set; }
        public IsoRecordDocumentVersion? CurrentVersion { get; set; }
        public ICollection<IsoRecordDocumentVersion> Versions { get; set; } = new List<IsoRecordDocumentVersion>();
        public ICollection<IsoRecordDocumentPermission> Permissions { get; set; } = new List<IsoRecordDocumentPermission>();
        public ICollection<IsoRecordDocumentDownloadLog> DownloadLogs { get; set; } = new List<IsoRecordDocumentDownloadLog>();
    }
}
