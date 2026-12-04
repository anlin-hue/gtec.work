using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 員工主檔。
    /// 由 Google Workspace 同步或由後台維護，供專案、簽核、承辦與人員選單使用。
    /// </summary>
    public class Employee
    {
        public int Id { get; set; }

        /// <summary>
        /// 員工編號。
        /// </summary>
        public string? EmployeeNo { get; set; }

        /// <summary>
        /// 員工顯示名稱。
        /// </summary>
        public string DisplayName { get; set; } = string.Empty;

        /// <summary>
        /// 員工電子郵件，通常對應 Google Workspace 帳號。
        /// </summary>
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// 部門代號。
        /// </summary>
        public string? DepartmentId { get; set; }

        /// <summary>
        /// 職稱。
        /// </summary>
        public string? JobTitle { get; set; }

        /// <summary>
        /// 手機或分機。
        /// </summary>
        public string? Mobile { get; set; }

        /// <summary>
        /// Google Workspace 使用者唯一識別碼。
        /// </summary>
        public string? GwsUserId { get; set; }

        /// <summary>
        /// Google Workspace 組織單位路徑。
        /// </summary>
        public string? GwsOrgUnitPath { get; set; }

        /// <summary>
        /// 最近一次 Google Workspace 同步時間。
        /// </summary>
        public DateTime? LastSyncedAt { get; set; }

        /// <summary>
        /// 是否在職 / 是否啟用於人員主檔。
        /// </summary>
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
