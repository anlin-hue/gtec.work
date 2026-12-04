using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace GTec.Procurix.Web.Areas.Admin.Models
{
    public class SystemSettingListFilterViewModel
    {
        public string? Keyword { get; set; }
        public string? SettingGroup { get; set; }
        public bool? IsEditable { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public string? SortField { get; set; }
        public string? SortDirection { get; set; }
    }

    public class SystemSettingListItemViewModel
    {
        public int Id { get; set; }
        public string SettingGroup { get; set; } = string.Empty;
        public string SettingKey { get; set; } = string.Empty;
        public string SettingName { get; set; } = string.Empty;
        public string? SettingValue { get; set; }
        public string ValueType { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsEncrypted { get; set; }
        public bool IsSystem { get; set; }
        public bool IsEditable { get; set; }
        public int SortOrder { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class SystemSettingDetailsViewModel : SystemSettingListItemViewModel
    {
        public string? UpdatedById { get; set; }
    }

    public class SystemSettingEditViewModel
    {
        public int Id { get; set; }

        [Display(Name = "參數群組")]
        public string SettingGroup { get; set; } = string.Empty;

        [Display(Name = "參數代碼")]
        public string SettingKey { get; set; } = string.Empty;

        [Display(Name = "參數名稱")]
        public string SettingName { get; set; } = string.Empty;

        [Display(Name = "參數值")]
        public string? SettingValue { get; set; }

        [Display(Name = "值型別")]
        public string ValueType { get; set; } = "String";

        [Display(Name = "說明")]
        public string? Description { get; set; }

        [Display(Name = "加密儲存")]
        public bool IsEncrypted { get; set; }

        [Display(Name = "系統參數")]
        public bool IsSystem { get; set; }

        [Display(Name = "允許編輯")]
        public bool IsEditable { get; set; }

        [Range(0, 9999, ErrorMessage = "排序必須介於 0 到 9999。")]
        [Display(Name = "排序")]
        public int SortOrder { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public List<SelectListItem> ValueTypeOptions { get; set; } = new();
    }
}
