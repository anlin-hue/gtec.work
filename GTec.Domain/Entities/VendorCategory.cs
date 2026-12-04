using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 廠商類別關聯。
    /// </summary>
    public class VendorCategory
    {
        public int Id { get; set; }

        /// <summary>
        /// 所屬廠商 Id。
        /// </summary>
        public int VendorId { get; set; }

        /// <summary>
        /// 類別代碼 Id，對應 cmn.CodeList(CodeType = VENDOR_CATEGORY)。
        /// </summary>
        public int CategoryCodeId { get; set; }

        /// <summary>
        /// 是否主要類別。
        /// </summary>
        public bool IsPrimary { get; set; } = false;

        /// <summary>
        /// 備註。
        /// </summary>
        public string? Remark { get; set; }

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

        public Vendor? Vendor { get; set; }
        public CommonCode? CategoryCode { get; set; }
    }
}
