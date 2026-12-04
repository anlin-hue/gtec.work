using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 公司主檔。
    /// </summary>
    public class Company
    {
        public int Id { get; set; }

        /// <summary>
        /// 公司代碼，例如：GTEC。
        /// </summary>
        public string CompanyCode { get; set; } = string.Empty;

        /// <summary>
        /// 公司中文名稱。
        /// </summary>
        public string CompanyName { get; set; } = string.Empty;

        /// <summary>
        /// 公司英文名稱。
        /// </summary>
        public string? CompanyNameEn { get; set; }

        /// <summary>
        /// 統一編號。
        /// </summary>
        public string? TaxId { get; set; }

        /// <summary>
        /// 公司電話。
        /// </summary>
        public string? Phone { get; set; }

        /// <summary>
        /// 傳真號碼。
        /// </summary>
        public string? Fax { get; set; }

        /// <summary>
        /// 公司電子郵件。
        /// </summary>
        public string? Email { get; set; }

        /// <summary>
        /// 公司網站。
        /// </summary>
        public string? Website { get; set; }

        /// <summary>
        /// 公司地址。
        /// </summary>
        public string? Address { get; set; }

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
