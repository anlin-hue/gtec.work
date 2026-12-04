using System;
using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectContractListFilterDto
    {
        [Display(Name = "關鍵字")]
        public string? Keyword { get; set; }

        [Display(Name = "專案")]
        public int? ProjectId { get; set; }

        [Display(Name = "合約類型")]
        public string? ContractTypeCode { get; set; }

        [Display(Name = "合約狀態")]
        public string? ContractStatusCode { get; set; }

        [Display(Name = "廠商 / 業主")]
        public int? VendorId { get; set; }

        [Display(Name = "簽約日起")]
        public DateTime? SignedDateFrom { get; set; }

        [Display(Name = "簽約日迄")]
        public DateTime? SignedDateTo { get; set; }

        [Display(Name = "是否啟用")]
        public bool? IsActive { get; set; }

        public string? SortField { get; set; }
        public string? SortDirection { get; set; } = "desc";
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
