using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.Masters.Models;

public class OfficeExtensionEditViewModel
{
    public int? Id { get; set; }

    [Display(Name = "辦公室")]
    [Required]
    public int OfficeId { get; set; }

    public string? OfficeDisplayName { get; set; }

    [Display(Name = "分機")]
    [Required]
    [StringLength(20)]
    public string ExtensionNo { get; set; } = string.Empty;

    [Display(Name = "員工")]
    public int? EmployeeId { get; set; }

    public string? EmployeeDisplayName { get; set; }
    public string? DepartmentName { get; set; }
    public string? JobTitle { get; set; }

    [Display(Name = "顯示名稱")]
    [StringLength(100)]
    public string? DisplayName { get; set; }

    [Display(Name = "座位標示")]
    [StringLength(100)]
    public string? SeatLabel { get; set; }

    [Display(Name = "座位列")]
    [Range(1, 99)]
    public int? SeatRow { get; set; }

    [Display(Name = "座位欄")]
    [Range(1, 99)]
    public int? SeatColumn { get; set; }

    [Display(Name = "排序")]
    [Range(0, int.MaxValue)]
    public int SortOrder { get; set; }

    [Display(Name = "備註")]
    [StringLength(300)]
    public string? Description { get; set; }

    [Display(Name = "啟用")]
    public bool IsActive { get; set; } = true;

    public long? CreatedBy { get; set; }
    public DateTime? CreatedAt { get; set; }
    public long? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class OfficeExtensionListFilterViewModel
{
    public string? Keyword { get; set; }
    public int? OfficeId { get; set; }
    public bool? IsActive { get; set; }
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class OfficeExtensionListItemViewModel
{
    public int Id { get; set; }
    public int OfficeId { get; set; }
    public string OfficeCode { get; set; } = string.Empty;
    public string OfficeName { get; set; } = string.Empty;
    public string? LocationName { get; set; }
    public string ExtensionNo { get; set; } = string.Empty;
    public int? EmployeeId { get; set; }
    public string? EmployeeNo { get; set; }
    public string? EmployeeName { get; set; }
    public string? DepartmentName { get; set; }
    public string? JobTitle { get; set; }
    public string? DisplayName { get; set; }
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public int? SeatRow { get; set; }
    public int? SeatColumn { get; set; }
    public string? SeatLabel { get; set; }
    public bool IsActive { get; set; }
}

public class OfficeDirectoryViewModel
{
    public int Id { get; set; }
    public string OfficeCode { get; set; } = string.Empty;
    public string OfficeName { get; set; } = string.Empty;
    public string? LocationName { get; set; }
    public string? Phone { get; set; }
    public string? Fax { get; set; }
    public string? Address { get; set; }
}
