using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 部門主檔。
    /// </summary>
    public class Department
    {
        public int Id { get; set; }

        /// <summary>
        /// 所屬公司 Id。
        /// </summary>
        public int CompanyId { get; set; }

        /// <summary>
        /// 部門代碼。
        /// </summary>
        public string DepartmentCode { get; set; } = string.Empty;

        /// <summary>
        /// 部門中文名稱。
        /// </summary>
        public string DepartmentName { get; set; } = string.Empty;

        /// <summary>
        /// 部門英文名稱。
        /// </summary>
        public string? DepartmentNameEn { get; set; }

        /// <summary>
        /// 上層部門 Id。
        /// </summary>
        public int? ParentDepartmentId { get; set; }

        /// <summary>
        /// 部門主管員工 Id。
        /// </summary>
        public long? ManagerEmployeeId { get; set; }

        /// <summary>
        /// 成本中心代碼。
        /// </summary>
        public string? CostCenterCode { get; set; }

        /// <summary>
        /// 部門電話。
        /// </summary>
        public string? Phone { get; set; }

        /// <summary>
        /// 部門電子郵件。
        /// </summary>
        public string? Email { get; set; }

        /// <summary>
        /// 備註說明。
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// 顯示排序。
        /// </summary>
        public int SortOrder { get; set; } = 0;

        /// <summary>
        /// 是否啟用。
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// 建立者。
        /// </summary>
        public long? CreatedBy { get; set; }

        /// <summary>
        /// 建立時間。
        /// </summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// 最後修改者。
        /// </summary>
        public long? UpdatedBy { get; set; }

        /// <summary>
        /// 最後修改時間。
        /// </summary>
        public DateTime? UpdatedAt { get; set; }
    }
}
