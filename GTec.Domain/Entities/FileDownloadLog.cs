using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 檔案存取紀錄，用於記錄下載等檔案存取行為。
    /// </summary>
    public class FileDownloadLog
    {
        public int Id { get; set; }

        public int FileMasterId { get; set; }

        /// <summary>
        /// 存取類型，例如：DOWNLOAD。
        /// </summary>
        public string AccessType { get; set; } = "DOWNLOAD";

        /// <summary>
        /// 存取當下的 Storage ObjectName 快照。
        /// </summary>
        public string? ObjectName { get; set; }

        /// <summary>
        /// 存取當下的原始檔名快照。
        /// </summary>
        public string? OriginalFileName { get; set; }

        public string? UserId { get; set; }

        public DateTime DownloadedAt { get; set; }

        public string? IpAddress { get; set; }

        public string? UserAgent { get; set; }

        public bool IsSuccess { get; set; }

        public string? FailureReason { get; set; }

        public FileMaster FileMaster { get; set; } = null!;
    }
}
