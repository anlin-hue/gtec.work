using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// ISO 記錄文件預設授權設定，可依 ISO 文件分類或來源標準表單設定預設權限。
    /// </summary>
    public class IsoRecordDocumentDefaultPermission
    {
        public int Id { get; set; }

        /// <summary>
        /// ISO 文件分類識別碼；用於整個分類的預設權限。
        /// </summary>
        public int? CategoryId { get; set; }

        /// <summary>
        /// 來源標準表單識別碼；用於特定標準表單產生之記錄文件的預設權限。
        /// </summary>
        public int? SourceDocumentId { get; set; }

        /// <summary>
        /// 授權對象類型：User、Role、Department。
        /// </summary>
        public string PermissionTargetType { get; set; } = "Department";

        /// <summary>
        /// 授權對象識別碼。User / Role 對應 ASP.NET Identity 字串 Id；Department 對應部門 Id 字串。
        /// </summary>
        public string PermissionTargetId { get; set; } = string.Empty;

        public bool CanView { get; set; } = true;
        public bool CanDownload { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanVoid { get; set; }
        public bool CanManagePermission { get; set; }

        /// <summary>
        /// 權限判斷優先順序；數字越小越優先。
        /// </summary>
        public int Priority { get; set; } = 100;

        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;

        public string? CreatedById { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedById { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? DeletedById { get; set; }
        public DateTime? DeletedAt { get; set; }

        public IsoDocumentCategory? Category { get; set; }
        public IsoDocumentMaster? SourceDocument { get; set; }
    }
}
