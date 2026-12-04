using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace GTec.Application.Project.Dtos
{
    public class ProjectMemberEditDto
    {
        public long? Id { get; set; }

        [Display(Name = "專案")]
        [Required(ErrorMessage = "缺少專案資料。")]
        [Range(1, int.MaxValue, ErrorMessage = "缺少專案資料。")]
        public int ProjectId { get; set; }

        [Display(Name = "員工")]
        [Required(ErrorMessage = "請選擇員工。")]
        [Range(1, int.MaxValue, ErrorMessage = "請選擇員工。")]
        public int? EmployeeId { get; set; }

        [Display(Name = "專案角色")]
        [MinLength(1, ErrorMessage = "請至少選擇一個專案角色。")]
        public List<int> MemberRoleIds { get; set; } = new();

        [Display(Name = "主要負責角色")]
        public List<int> PrimaryMemberRoleIds { get; set; } = new();

        [Display(Name = "開始日期")]
        [DataType(DataType.Date)]
        public DateTime? StartDate { get; set; }

        [Display(Name = "結束日期")]
        [DataType(DataType.Date)]
        public DateTime? EndDate { get; set; }

        [Display(Name = "備註")]
        [StringLength(500, ErrorMessage = "備註不可超過 500 字。")]
        public string? Description { get; set; }

        [Display(Name = "排序")]
        [Range(0, int.MaxValue, ErrorMessage = "排序不可小於 0。")]
        public int SortOrder { get; set; }

        [Display(Name = "是否啟用")]
        public bool IsActive { get; set; } = true;
    }
}
