using System;
using System.Collections.Generic;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// ISO 文件分類主檔，用於管理 M、A、G、S、P、C 與 G01、C01 等文件分類階層。
    /// </summary>
    public class IsoDocumentCategory
    {
        /// <summary>
        /// ISO 文件分類識別碼。
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// 上層分類識別碼；第一層分類為 null。
        /// </summary>
        public int? ParentCategoryId { get; set; }

        /// <summary>
        /// 分類代碼，例如：M、A、G、S、P、C、G01、C01。
        /// </summary>
        public string CategoryCode { get; set; } = string.Empty;

        /// <summary>
        /// 分類中文名稱。
        /// </summary>
        public string CategoryName { get; set; } = string.Empty;

        /// <summary>
        /// 分類英文名稱。
        /// </summary>
        public string? CategoryNameEn { get; set; }

        /// <summary>
        /// 分類階層，例如：1=文件類別，2=流程分類。
        /// </summary>
        public int CategoryLevel { get; set; }

        /// <summary>
        /// 分類說明。
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// 顯示排序。
        /// </summary>
        public int SortOrder { get; set; }

        /// <summary>
        /// 是否啟用。
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// 建立者使用者識別碼。
        /// </summary>
        public string? CreatedById { get; set; }

        /// <summary>
        /// 建立時間。
        /// </summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// 最後更新者使用者識別碼。
        /// </summary>
        public string? UpdatedById { get; set; }

        /// <summary>
        /// 最後更新時間。
        /// </summary>
        public DateTime? UpdatedAt { get; set; }

        /// <summary>
        /// 刪除者使用者識別碼。
        /// </summary>
        public string? DeletedById { get; set; }

        /// <summary>
        /// 刪除時間。
        /// </summary>
        public DateTime? DeletedAt { get; set; }

        public IsoDocumentCategory? ParentCategory { get; set; }

        public ICollection<IsoDocumentCategory> ChildCategories { get; set; } = new List<IsoDocumentCategory>();

        public ICollection<IsoDocumentMaster> Documents { get; set; } = new List<IsoDocumentMaster>();
    }
}
