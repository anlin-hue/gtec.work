using System;
using System.Collections.Generic;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// ISO 文件主檔，用於管理標準文件、流程文件、標準表單與外來文件的基本資料。
    /// </summary>
    public class IsoDocumentMaster
    {
        /// <summary>
        /// ISO 文件主檔識別碼。
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// 文件代碼，例如：GTec-2-G02-03。
        /// </summary>
        public string DocumentCode { get; set; } = string.Empty;

        /// <summary>
        /// 文件中文名稱，例如：員工甄選表。
        /// </summary>
        public string DocumentName { get; set; } = string.Empty;

        /// <summary>
        /// 文件英文名稱。
        /// </summary>
        public string? DocumentNameEn { get; set; }

        /// <summary>
        /// 文件類型，例如：Manual、Procedure、Standard、Form、External。
        /// </summary>
        public string DocumentType { get; set; } = string.Empty;

        /// <summary>
        /// ISO 文件分類識別碼。
        /// </summary>
        public int CategoryId { get; set; }

        /// <summary>
        /// 文件階層，例如：1=管理手冊，2=流程文件/標準表單，3=作業標準，4=外來文件。
        /// </summary>
        public int DocumentLevel { get; set; }

        /// <summary>
        /// 流程代碼，例如：G02、G03、C01。
        /// </summary>
        public string? ProcessCode { get; set; }

        /// <summary>
        /// 表單序號，例如：03、06；非表單文件可為 null。
        /// </summary>
        public string? FormNo { get; set; }

        /// <summary>
        /// 上層辦法／文件識別碼；僅標準表單使用，無上層文件時可為 null。
        /// </summary>
        public int? ParentDocumentId { get; set; }

        /// <summary>
        /// 文件保管部門識別碼。
        /// </summary>
        public int? OwnerDepartmentId { get; set; }

        /// <summary>
        /// 文件負責員工識別碼。
        /// </summary>
        public int? OwnerEmployeeId { get; set; }

        /// <summary>
        /// 目前有效版本識別碼。
        /// </summary>
        public int? CurrentVersionId { get; set; }

        /// <summary>
        /// 目前版本號，例如：1、2、1.1。
        /// </summary>
        public string? CurrentVersionNo { get; set; }

        /// <summary>
        /// 目前版本發布日期。
        /// </summary>
        public DateTime? CurrentPublishDate { get; set; }

        /// <summary>
        /// 目前版本生效日期。
        /// </summary>
        public DateTime? CurrentEffectiveDate { get; set; }

        /// <summary>
        /// 文件狀態，例如：Draft、Reviewing、Approved、Published、Disabled、Obsolete。
        /// </summary>
        public string Status { get; set; } = "Draft";

        /// <summary>
        /// 是否為標準表單。
        /// </summary>
        public bool IsForm { get; set; }

        /// <summary>
        /// 是否允許下載。
        /// </summary>
        public bool IsDownloadable { get; set; } = true;

        /// <summary>
        /// 是否為受控文件。
        /// </summary>
        public bool IsControlled { get; set; } = true;

        /// <summary>
        /// 是否需要定期審查。
        /// </summary>
        public bool NeedReview { get; set; } = true;

        /// <summary>
        /// 審查週期，單位為月。
        /// </summary>
        public int? ReviewCycleMonths { get; set; }

        /// <summary>
        /// 最近一次審查日期。
        /// </summary>
        public DateTime? LastReviewDate { get; set; }

        /// <summary>
        /// 下一次審查日期。
        /// </summary>
        public DateTime? NextReviewDate { get; set; }

        /// <summary>
        /// 文件說明。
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

        public IsoDocumentCategory Category { get; set; } = null!;

        public IsoDocumentMaster? ParentDocument { get; set; }

        public ICollection<IsoDocumentMaster> ChildForms { get; set; } = new List<IsoDocumentMaster>();

        public Department? OwnerDepartment { get; set; }

        public Employee? OwnerEmployee { get; set; }

        public IsoDocumentVersion? CurrentVersion { get; set; }

        public ICollection<IsoDocumentVersion> Versions { get; set; } = new List<IsoDocumentVersion>();

        public ICollection<IsoDocumentDownloadLog> DownloadLogs { get; set; } = new List<IsoDocumentDownloadLog>();

        public ICollection<IsoDocumentReview> Reviews { get; set; } = new List<IsoDocumentReview>();
    }
}
