using System;
using System.Collections.Generic;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// ISO 文件版本資料，用於管理每一版文件的版本號、發布日期、生效日期與檔案。
    /// </summary>
    public class IsoDocumentVersion
    {
        /// <summary>
        /// ISO 文件版本識別碼。
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// ISO 文件主檔識別碼。
        /// </summary>
        public int DocumentId { get; set; }

        /// <summary>
        /// 版本號，例如：1、2、1.1。
        /// </summary>
        public string VersionNo { get; set; } = string.Empty;

        /// <summary>
        /// 發布日期，對應標準文件檔名最後的 yyyyMMdd。
        /// </summary>
        public DateTime PublishDate { get; set; }

        /// <summary>
        /// 生效日期。
        /// </summary>
        public DateTime? EffectiveDate { get; set; }

        /// <summary>
        /// 修訂日期。
        /// </summary>
        public DateTime? RevisionDate { get; set; }

        /// <summary>
        /// 修訂摘要。
        /// </summary>
        public string? ChangeSummary { get; set; }

        /// <summary>
        /// 原始檔案名稱。
        /// </summary>
        public string OriginalFileName { get; set; } = string.Empty;

        /// <summary>
        /// 顯示檔名；通常使用標準命名規則產生。
        /// </summary>
        public string? DisplayFileName { get; set; }

        /// <summary>
        /// 關聯共用檔案主檔識別碼。
        /// </summary>
        public int? FileMasterId { get; set; }

        /// <summary>
        /// 版本狀態，例如：Draft、Reviewing、Approved、Published、Disabled、Obsolete。
        /// </summary>
        public string Status { get; set; } = "Draft";

        /// <summary>
        /// 是否為目前有效版本。
        /// </summary>
        public bool IsCurrent { get; set; }

        /// <summary>
        /// 編製員工識別碼。
        /// </summary>
        public int? PreparedByEmployeeId { get; set; }

        /// <summary>
        /// 審查員工識別碼。
        /// </summary>
        public int? ReviewedByEmployeeId { get; set; }

        /// <summary>
        /// 核准員工識別碼。
        /// </summary>
        public int? ApprovedByEmployeeId { get; set; }

        /// <summary>
        /// 核准時間。
        /// </summary>
        public DateTime? ApprovedAt { get; set; }

        /// <summary>
        /// 發布者員工識別碼。
        /// </summary>
        public int? PublishedByEmployeeId { get; set; }

        /// <summary>
        /// 發布時間。
        /// </summary>
        public DateTime? PublishedAt { get; set; }

        /// <summary>
        /// 備註。
        /// </summary>
        public string? Remark { get; set; }

        /// <summary>
        /// 建立者使用者識別碼。
        /// </summary>
        public string? CreatedById { get; set; }

        /// <summary>
        /// 建立時間。
        /// </summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// 最後更新者使用者識別碼。
        /// </summary>
        public string? UpdatedById { get; set; }

        /// <summary>
        /// 最後更新時間。
        /// </summary>
        public DateTime? UpdatedAt { get; set; }

        /// <summary>
        /// 刪除者使用者識別碼。
        /// </summary>
        public string? DeletedById { get; set; }

        /// <summary>
        /// 刪除時間。
        /// </summary>
        public DateTime? DeletedAt { get; set; }

        public IsoDocumentMaster Document { get; set; } = null!;

        public FileMaster? FileMaster { get; set; }

        public Employee? PreparedByEmployee { get; set; }

        public Employee? ReviewedByEmployee { get; set; }

        public Employee? ApprovedByEmployee { get; set; }

        public Employee? PublishedByEmployee { get; set; }

        public ICollection<IsoDocumentDownloadLog> DownloadLogs { get; set; } = new List<IsoDocumentDownloadLog>();

        public ICollection<IsoDocumentReview> Reviews { get; set; } = new List<IsoDocumentReview>();
    }
}
