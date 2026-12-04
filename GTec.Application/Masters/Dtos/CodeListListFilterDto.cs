using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Masters.Dtos
{
    public class CodeListListFilterDto
    {
        [Display(Name = "關鍵字")]
        public string? Keyword { get; set; }

        [Display(Name = "代碼類型")]
        public string? CodeType { get; set; }

        [Display(Name = "代碼群組")]
        public string? CodeGroup { get; set; }

        [Display(Name = "是否啟用")]
        public bool? IsActive { get; set; }

        public string? SortField { get; set; }

        public string? SortDirection { get; set; } = "asc";

        public int PageIndex { get; set; } = 1;

        public int PageSize { get; set; } = 20;
    }
}
