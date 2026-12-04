using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// ISO 文件審查紀錄，用於管理文件定期審查結果與下次審查日期。
    /// </summary>
    public class IsoDocumentReview
    {
        /// <summary>
        /// ISO 文件審查紀錄識別碼。
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// ISO 文件主檔識別碼。
        /// </summary>
        public int DocumentId { get; set; }

        /// <summary>
        /// ISO 文件版本識別碼。
        /// </summary>
        public int? DocumentVersionId { get; set; }

        /// <summary>
        /// 審查單號。
        /// </summary>
        public string? ReviewNo { get; set; }

        /// <summary>
        /// 審查日期。
        /// </summary>
        public DateTime ReviewDate { get; set; }

        /// <summary>
        /// 審查結果，例如：Maintain、Revise、Obsolete、Replace。
        /// </summary>
        public string ReviewResult { get; set; } = string.Empty;

        /// <summary>
        /// 審查意見。
        /// </summary>
        public string? ReviewComment { get; set; }

        /// <summary>
        /// 下次審查日期。
        /// </summary>
        public DateTime? NextReviewDate { get; set; }

        /// <summary>
        /// 審查員工識別碼。
        /// </summary>
        public int? ReviewedByEmployeeId { get; set; }

        /// <summary>
        /// 審查紀錄狀態，例如：Draft、Completed、Cancelled。
        /// </summary>
        public string Status { get; set; } = "Draft";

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

        public IsoDocumentMaster Document { get; set; } = null!;

        public IsoDocumentVersion? DocumentVersion { get; set; }

        public Employee? ReviewedByEmployee { get; set; }
    }
}
