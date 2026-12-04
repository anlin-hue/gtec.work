using System.ComponentModel.DataAnnotations;

namespace GTec.Application.GeneralAssets.Dtos
{
    public class AssetListFilterDto
    {
        [Display(Name = "關鍵字")]
        public string? Keyword { get; set; }

        [Display(Name = "公司")]
        public int? CompanyId { get; set; }

        [Display(Name = "專案編號")]
        public int? ProjectId { get; set; }

        [Display(Name = "部門")]
        public int? DepartmentId { get; set; }

        [Display(Name = "資產群組")]
        public int? AssetCategoryGroupId { get; set; }

        [Display(Name = "資產類別")]
        public int? AssetCategoryId { get; set; }

        [Display(Name = "資產狀態")]
        public int? AssetStatusId { get; set; }

        [Display(Name = "所在地點")]
        public int? AssetLocationId { get; set; }

        [Display(Name = "使用人")]
        public int? AssignedEmployeeId { get; set; }

        [Display(Name = "是否啟用")]
        public bool? IsActive { get; set; }

        public string? SortField { get; set; }
        public string? SortDirection { get; set; } = "asc";
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }
}
