using System;
using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectProgressEditDto
    {
        public int? Id { get; set; }

        [Display(Name = "專案")]
        [Required(ErrorMessage = "缺少專案資料。")]
        [Range(1, int.MaxValue, ErrorMessage = "缺少專案資料。")]
        public int ProjectId { get; set; }

        [Display(Name = "進度類型")]
        [Required(ErrorMessage = "請選擇進度類型。")]
        [StringLength(50, ErrorMessage = "進度類型代碼不可超過 50 字。")]
        public string? ProgressTypeCode { get; set; }

        [Display(Name = "進度項目")]
        [Required(ErrorMessage = "請輸入進度項目。")]
        [StringLength(200, ErrorMessage = "進度項目不可超過 200 字。")]
        public string Title { get; set; } = string.Empty;

        [Display(Name = "負責人")]
        public int? ResponsibleEmployeeId { get; set; }

        [Display(Name = "進度狀態")]
        [Required(ErrorMessage = "請選擇進度狀態。")]
        [StringLength(50, ErrorMessage = "進度狀態代碼不可超過 50 字。")]
        public string? ProgressStatusCode { get; set; }

        [Display(Name = "權重 %")]
        [Range(0, 100, ErrorMessage = "權重必須介於 0 到 100。")]
        public decimal WeightPercent { get; set; }

        [Display(Name = "完成率 %")]
        [Range(0, 100, ErrorMessage = "完成率必須介於 0 到 100。")]
        public decimal ProgressPercent { get; set; }

        [Display(Name = "預計開始日")]
        [DataType(DataType.Date)]
        public DateTime? PlannedStartDate { get; set; }

        [Display(Name = "預計完成日")]
        [DataType(DataType.Date)]
        public DateTime? PlannedEndDate { get; set; }

        [Display(Name = "實際開始日")]
        [DataType(DataType.Date)]
        public DateTime? ActualStartDate { get; set; }

        [Display(Name = "實際完成日")]
        [DataType(DataType.Date)]
        public DateTime? ActualEndDate { get; set; }

        [Display(Name = "備註")]
        [StringLength(1000, ErrorMessage = "備註不可超過 1000 字。")]
        public string? Description { get; set; }

        [Display(Name = "排序")]
        [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。")]
        public int SortOrder { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
    }
}
