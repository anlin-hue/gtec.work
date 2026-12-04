using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 檔案主檔，用於記錄系統上傳至 Cloud Storage 或其他儲存服務的檔案基本資料。
    /// </summary>
    public class FileMaster
    {
        /// <summary>
        /// 檔案主檔識別碼。
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// 模組代碼，例如：HOME、PROJECT、ISO9001、PROCUREMENT、MATERIAL。
        /// </summary>
        public string ModuleCode { get; set; } = null!;

        /// <summary>
        /// 關聯資料類型，例如：HOME、PROJECT、ISO_PROCEDURE、PURCHASE_REQUEST、MATERIAL。
        /// </summary>
        public string ReferenceType { get; set; } = null!;

        /// <summary>
        /// 關聯資料識別值，可存放專案編號、程序書代碼、請購單號、物料編號或其他業務主檔識別值。
        /// </summary>
        public string ReferenceId { get; set; } = null!;

        /// <summary>
        /// 檔案分類，例如：downloads、documents、photos、drawings、contracts、records、external。
        /// </summary>
        public string FileCategory { get; set; } = null!;

        /// <summary>
        /// 原始檔案名稱，使用者上傳時的原始檔名。
        /// </summary>
        public string OriginalFileName { get; set; } = null!;

        /// <summary>
        /// 儲存檔案名稱，系統實際儲存在 Storage 中的檔名，通常使用 GUID 避免檔名衝突。
        /// </summary>
        public string StoredFileName { get; set; } = null!;

        /// <summary>
        /// 顯示名稱，前端畫面顯示用名稱；未設定時可使用原始檔案名稱。
        /// </summary>
        public string? DisplayName { get; set; }

        /// <summary>
        /// 副檔名，例如：.pdf、.jpg、.xlsx、.docx。
        /// </summary>
        public string FileExtension { get; set; } = null!;

        /// <summary>
        /// 檔案內容類型，MIME Type，例如：application/pdf、image/jpeg。
        /// </summary>
        public string ContentType { get; set; } = null!;

        /// <summary>
        /// 檔案大小，單位為 Bytes。
        /// </summary>
        public long FileSizeBytes { get; set; }

        /// <summary>
        /// Storage Bucket 名稱，例如：gtec-platform-assets。
        /// </summary>
        public string BucketName { get; set; } = null!;

        /// <summary>
        /// Storage 物件名稱，對應 Cloud Storage 中的完整 Object Name / Path。
        /// </summary>
        public string ObjectName { get; set; } = null!;

        /// <summary>
        /// 檔案校驗碼，可用於記錄 MD5、SHA256 或 Storage 回傳的雜湊值。
        /// </summary>
        public string? Checksum { get; set; }

        /// <summary>
        /// 版本號，用於文件版次管理，例如：V1.0、Rev.A。
        /// </summary>
        public string? VersionNo { get; set; }

        /// <summary>
        /// 檔案說明，可記錄用途、備註或文件摘要。
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// 來源類型，例如：UPLOAD、SYSTEM、IMPORT、EXTERNAL。
        /// </summary>
        public string SourceType { get; set; } = "UPLOAD";

        /// <summary>
        /// 存取範圍，例如：PRIVATE、INTERNAL、PUBLIC、RESTRICTED。
        /// </summary>
        public string AccessScope { get; set; } = "PRIVATE";

        /// <summary>
        /// 是否公開，true 表示檔案可公開存取；false 表示需經系統授權。
        /// </summary>
        public bool IsPublic { get; set; }

        /// <summary>
        /// 是否允許下載，false 時可限制前端下載功能。
        /// </summary>
        public bool IsDownloadable { get; set; } = true;

        /// <summary>
        /// 是否啟用，false 表示檔案已停用或邏輯刪除。
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// 顯示排序；同一模組、關聯資料與分類下可依此排序。
        /// </summary>
        public int SortOrder { get; set; }

        /// <summary>
        /// 下載次數，每次成功下載時累加。
        /// </summary>
        public int DownloadCount { get; set; }

        /// <summary>
        /// 建立者使用者識別碼，對應系統登入使用者 Id。
        /// </summary>
        public string? CreatedById { get; set; }

        /// <summary>
        /// 建立時間，建議使用 UTC 時間。
        /// </summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// 最後更新者使用者識別碼。
        /// </summary>
        public string? UpdatedById { get; set; }

        /// <summary>
        /// 最後更新時間，建議使用 UTC 時間。
        /// </summary>
        public DateTime? UpdatedAt { get; set; }

        /// <summary>
        /// 刪除者使用者識別碼，邏輯刪除時記錄。
        /// </summary>
        public string? DeletedById { get; set; }

        /// <summary>
        /// 刪除時間，邏輯刪除時記錄。
        /// </summary>
        public DateTime? DeletedAt { get; set; }

        /// <summary>暫存生命週期：TEMP / WORKSPACE / FORMAL / DELETED。</summary>
        public string StorageLifecycle { get; set; } = "FORMAL";

        /// <summary>暫存檔預計清除時間。</summary>
        public DateTime? ExpiresAt { get; set; }

        /// <summary>最後使用時間。</summary>
        public DateTime? LastAccessedAt { get; set; }

        /// <summary>轉正式檔時間。</summary>
        public DateTime? PromotedAt { get; set; }
    }
}
