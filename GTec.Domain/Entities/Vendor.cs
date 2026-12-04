using System;
using System.Collections.Generic;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 廠商主檔。
    /// </summary>
    public class Vendor
    {
        public int Id { get; set; }

        /// <summary>
        /// 廠商代碼。
        /// </summary>
        public string? VendorCode { get; set; }

        /// <summary>
        /// 廠商中文名稱。
        /// </summary>
        public string VendorName { get; set; } = string.Empty;

        /// <summary>
        /// 廠商簡稱。
        /// </summary>
        public string ShortName { get; set; } = string.Empty;

        /// <summary>
        /// 廠商英文名稱。
        /// </summary>
        public string? VendorNameEn { get; set; }

        /// <summary>
        /// 統一編號。
        /// </summary>
        public string? TaxIdNumber { get; set; }

        /// <summary>
        /// 分公司名稱。
        /// </summary>
        public string? BranchName { get; set; }

        /// <summary>
        /// 公司網站。
        /// </summary>
        public string? Website { get; set; }

        /// <summary>
        /// 郵遞區號。
        /// </summary>
        public string? PostalCode { get; set; }

        /// <summary>
        /// 通訊地址。
        /// </summary>
        public string? Address { get; set; }

        /// <summary>
        /// 公司電話。
        /// </summary>
        public string? Phone { get; set; }

        /// <summary>
        /// 公司傳真。
        /// </summary>
        public string? Fax { get; set; }

        /// <summary>
        /// 公司聯繫 Email。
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

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public ICollection<VendorContact> Contacts { get; set; } = new List<VendorContact>();

        public ICollection<VendorCategory> Categories { get; set; } = new List<VendorCategory>();
    }
}
