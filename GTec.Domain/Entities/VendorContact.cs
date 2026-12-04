using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 廠商聯絡人。
    /// </summary>
    public class VendorContact
    {
        public int Id { get; set; }

        /// <summary>
        /// 所屬廠商 Id。
        /// </summary>
        public int VendorId { get; set; }

        /// <summary>
        /// 聯絡人姓名。
        /// </summary>
        public string ContactName { get; set; } = string.Empty;

        /// <summary>
        /// 聯絡人英文姓名。
        /// </summary>
        public string? ContactNameEn { get; set; }

        /// <summary>
        /// 聯絡人部門。
        /// </summary>
        public string? DepartmentName { get; set; }

        /// <summary>
        /// 聯絡人職稱。
        /// </summary>
        public string? JobTitle { get; set; }

        /// <summary>
        /// 窗口類型，例如業務窗口、財務窗口、工程窗口。
        /// </summary>
        public string? RoleName { get; set; }

        /// <summary>
        /// 聯絡電話。
        /// </summary>
        public string? Phone { get; set; }

        /// <summary>
        /// 電話分機。
        /// </summary>
        public string? PhoneExtension { get; set; }

        /// <summary>
        /// 手機。
        /// </summary>
        public string? Mobile { get; set; }

        /// <summary>
        /// 傳真。
        /// </summary>
        public string? Fax { get; set; }

        /// <summary>
        /// 電子郵件。
        /// </summary>
        public string? Email { get; set; }

        /// <summary>
        /// 是否主要聯絡人。
        /// </summary>
        public bool IsPrimary { get; set; } = false;

        /// <summary>
        /// 是否啟用。
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// 備註。
        /// </summary>
        public string? Remark { get; set; }

        /// <summary>
        /// 顯示排序。
        /// </summary>
        public int SortOrder { get; set; } = 0;

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public Vendor? Vendor { get; set; }
    }
}
