using System;
using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectListFilterDto
    {
        [Display(Name = "專案編號")]
        public string? ProjectNo { get; set; }

        [Display(Name = "關鍵字")]
        public string? Keyword { get; set; }

        [Display(Name = "年度")]
        public string? Year { get; set; }

        [Display(Name = "專案狀態")]
        public int? ProjectStatusID { get; set; }

        [Display(Name = "案件階段")]
        public string? ProjectStageCode { get; set; }

        [Display(Name = "案件類型")]
        public string? ProjectKindCode { get; set; }

        [Display(Name = "業主")]
        public long? OwnerID { get; set; }

        [Display(Name = "客戶")]
        public long? OrdererID { get; set; }

        [Display(Name = "投標日")]
        public DateTime? BidDate { get; set; }

        [Display(Name = "投標截止日")]
        public DateTime? BidDueDate { get; set; }

        [Display(Name = "開標日")]
        public DateTime? BidOpeningDate { get; set; }

        [Display(Name = "得標日")]
        public DateTime? AwardDate { get; set; }

        [Display(Name = "得標日 / 接案日起")]
        public DateTime? AwardDateFrom { get; set; }

        [Display(Name = "得標日 / 接案日迄")]
        public DateTime? AwardDateTo { get; set; }

        [Display(Name = "實際開工日起")]
        public DateTime? StartDateFrom { get; set; }

        [Display(Name = "實際開工日迄")]
        public DateTime? StartDateTo { get; set; }

        [Display(Name = "預計完工日起")]
        public DateTime? EndDateFrom { get; set; }

        [Display(Name = "預計完工日迄")]
        public DateTime? EndDateTo { get; set; }

        [Display(Name = "目前進度起")]
        public decimal? ProgressPercentFrom { get; set; }

        [Display(Name = "目前進度迄")]
        public decimal? ProgressPercentTo { get; set; }

        [Display(Name = "是否啟用")]
        public bool? IsActive { get; set; }

        public string? SortField { get; set; } = "ProjectNo";
        public string? SortDirection { get; set; } = "desc";
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
