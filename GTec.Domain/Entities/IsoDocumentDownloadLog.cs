using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// ISO 文件下載紀錄，用於記錄使用者下載標準文件或標準表單的行為。
    /// </summary>
    public class IsoDocumentDownloadLog
    {
        /// <summary>
        /// ISO 文件下載紀錄識別碼。
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// ISO 文件主檔識別碼。
        /// </summary>
        public int DocumentId { get; set; }

        /// <summary>
        /// ISO 文件版本識別碼。
        /// </summary>
        public int DocumentVersionId { get; set; }

        /// <summary>
        /// 關聯共用檔案主檔識別碼。
        /// </summary>
        public int? FileMasterId { get; set; }

        /// <summary>
        /// 下載者使用者識別碼。
        /// </summary>
        public string? DownloadedById { get; set; }

        /// <summary>
        /// 下載時間。
        /// </summary>
        public DateTime DownloadedAt { get; set; }

        /// <summary>
        /// 下載時提供給使用者的檔名。
        /// </summary>
        public string? DownloadFileName { get; set; }

        /// <summary>
        /// 使用者 IP 位址。
        /// </summary>
        public string? IpAddress { get; set; }

        /// <summary>
        /// User Agent。
        /// </summary>
        public string? UserAgent { get; set; }

        /// <summary>
        /// 備註。
        /// </summary>
        public string? Remark { get; set; }

        public IsoDocumentMaster Document { get; set; } = null!;

        public IsoDocumentVersion DocumentVersion { get; set; } = null!;

        public FileMaster? FileMaster { get; set; }
    }
}
