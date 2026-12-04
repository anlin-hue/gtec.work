using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Iso.Dtos
{
    public class IsoDocumentEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "文件代碼")]
        [Required(ErrorMessage = "請輸入文件代碼。")]
        [StringLength(80, ErrorMessage = "文件代碼不可超過 80 字。")]
        public string? DocumentCode { get; set; }

        [Display(Name = "文件名稱")]
        [Required(ErrorMessage = "請輸入文件名稱。")]
        [StringLength(200, ErrorMessage = "文件名稱不可超過 200 字。")]
        public string? DocumentName { get; set; }

        [Display(Name = "英文名稱")]
        [StringLength(250, ErrorMessage = "英文名稱不可超過 250 字。")]
        public string? DocumentNameEn { get; set; }

        [Display(Name = "文件類型")]
        [Required(ErrorMessage = "請選擇文件類型。")]
        [StringLength(30, ErrorMessage = "文件類型不可超過 30 字。")]
        public string? DocumentType { get; set; } = "Procedure";

        [Display(Name = "是否為標準表單")]
        public bool IsForm { get; set; }

        [Display(Name = "文件分類")]
        [Required(ErrorMessage = "請選擇文件分類。")]
        public int? CategoryId { get; set; }

        [Display(Name = "文件階層")]
        [Range(1, 9, ErrorMessage = "文件階層必須介於 1 到 9。")]
        public int DocumentLevel { get; set; } = 2;

        [Display(Name = "流程代碼")]
        [StringLength(20, ErrorMessage = "流程代碼不可超過 20 字。")]
        public string? ProcessCode { get; set; }

        [Display(Name = "表單序號")]
        [StringLength(20, ErrorMessage = "表單序號不可超過 20 字。")]
        public string? FormNo { get; set; }

        [Display(Name = "上層辦法／文件")]
        public int? ParentDocumentId { get; set; }

        [Display(Name = "保管部門")]
        public int? OwnerDepartmentId { get; set; }

        [Display(Name = "文件負責人")]
        public int? OwnerEmployeeId { get; set; }

        [Display(Name = "文件狀態")]
        [Required(ErrorMessage = "請選擇文件狀態。")]
        [StringLength(30, ErrorMessage = "文件狀態不可超過 30 字。")]
        public string? Status { get; set; } = "Published";

        [Display(Name = "允許下載")]
        public bool IsDownloadable { get; set; } = true;

        [Display(Name = "受控文件")]
        public bool IsControlled { get; set; } = true;

        [Display(Name = "需定期審查")]
        public bool NeedReview { get; set; } = true;

        [Display(Name = "審查週期（月）")]
        [Range(0, 120, ErrorMessage = "審查週期必須介於 0 到 120 個月。")]
        public int? ReviewCycleMonths { get; set; }

        [Display(Name = "上次審查日期")]
        [DataType(DataType.Date)]
        public DateTime? LastReviewDate { get; set; }

        [Display(Name = "下次審查日期")]
        [DataType(DataType.Date)]
        public DateTime? NextReviewDate { get; set; }

        [Display(Name = "說明")]
        [StringLength(1000, ErrorMessage = "說明不可超過 1000 字。")]
        public string? Description { get; set; }

        [Display(Name = "排序")]
        [Range(0, 999999, ErrorMessage = "排序必須介於 0 到 999999。")]
        public int SortOrder { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
        [Display(Name = "初版版本")]
        [StringLength(20, ErrorMessage = "初版版本不可超過 20 字。")]
        public string? InitialVersionNo { get; set; } = "1";

        [Display(Name = "初版發布日期")]
        [DataType(DataType.Date)]
        public DateTime? InitialPublishDate { get; set; }

        [Display(Name = "初版備註")]
        [StringLength(500, ErrorMessage = "初版備註不可超過 500 字。")]
        public string? InitialVersionRemark { get; set; }

        public int? CurrentVersionId { get; set; }
        public int? CurrentFileMasterId { get; set; }

        public string? CurrentVersionNo { get; set; }

        [DataType(DataType.Date)]
        public DateTime? CurrentPublishDate { get; set; }

        public string? CurrentFileName { get; set; }

        public string? CurrentFileExtension { get; set; }

    }
}
