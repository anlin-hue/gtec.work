using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.Portal.Models
{
    public static class HomeQuickLinkTypes
    {
        public const string Url = "URL";
        public const string File = "FILE";
    }

    public class HomeQuickLinkListFilterViewModel
    {
        public string? Keyword { get; set; }
        public string? DisplayArea { get; set; }
        public bool? IsActive { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class HomeQuickLinkListItemViewModel
    {
        public int Id { get; set; }
        public string LinkCode { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string DisplayArea { get; set; } = string.Empty;
        public string LinkType { get; set; } = string.Empty;
        public string? Url { get; set; }
        public int? FileMasterId { get; set; }
        public string? FileDisplayName { get; set; }
        public string? ObjectName { get; set; }
        public string IconClass { get; set; } = string.Empty;
        public string IconToneClass { get; set; } = string.Empty;
        public bool OpenInNewTab { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
        public int DownloadCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class HomeQuickLinkEditViewModel
    {
        public int Id { get; set; }

        [Display(Name = "連結代碼")]
        [Required(ErrorMessage = "請輸入連結代碼。")]
        [StringLength(50, ErrorMessage = "連結代碼不可超過 50 個字。")]
        [RegularExpression(@"^[A-Za-z0-9_]+$", ErrorMessage = "連結代碼僅允許英文字母、數字與底線；儲存時會轉成大寫。")]
        public string LinkCode { get; set; } = string.Empty;

        [Display(Name = "標題")]
        [Required(ErrorMessage = "請輸入標題。")]
        [StringLength(100, ErrorMessage = "標題不可超過 100 個字。")]
        public string Title { get; set; } = string.Empty;

        [Display(Name = "副標")]
        [StringLength(200, ErrorMessage = "副標不可超過 200 個字。")]
        public string? Subtitle { get; set; }

        [Display(Name = "顯示位置")]
        [Required(ErrorMessage = "請輸入顯示位置。")]
        [StringLength(50, ErrorMessage = "顯示位置不可超過 50 個字。")]
        public string DisplayArea { get; set; } = "HOME_RIGHT";

        [Display(Name = "連結類型")]
        [Required(ErrorMessage = "請選擇連結類型。")]
        [RegularExpression("URL|FILE", ErrorMessage = "連結類型必須為 URL 或 FILE。")]
        public string LinkType { get; set; } = HomeQuickLinkTypes.Url;

        [Display(Name = "URL")]
        [StringLength(1000, ErrorMessage = "URL 不可超過 1000 個字。")]
        public string? Url { get; set; }

        [Display(Name = "上傳檔案")]
        public IFormFile? UploadFile { get; set; }

        public int? FileMasterId { get; set; }

        public string? CurrentFileName { get; set; }

        public string? CurrentObjectName { get; set; }

        [Display(Name = "Icon Class")]
        [Required(ErrorMessage = "請輸入 Icon Class。")]
        [StringLength(100, ErrorMessage = "Icon Class 不可超過 100 個字。")]
        public string IconClass { get; set; } = "ki-filled ki-document";

        [Display(Name = "Icon 顏色 Class")]
        [Required(ErrorMessage = "請輸入 Icon 顏色 Class。")]
        [StringLength(50, ErrorMessage = "Icon 顏色 Class 不可超過 50 個字。")]
        public string IconToneClass { get; set; } = "text-primary";

        [Display(Name = "說明")]
        [StringLength(1000, ErrorMessage = "說明不可超過 1000 個字。")]
        public string? Description { get; set; }

        [Display(Name = "另開新視窗")]
        public bool OpenInNewTab { get; set; }

        [Display(Name = "排序")]
        [Range(0, 9999, ErrorMessage = "排序必須介於 0 到 9999。")]
        public int SortOrder { get; set; }

        [Display(Name = "啟用")]
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class HomeQuickLinkDetailsViewModel : HomeQuickLinkListItemViewModel
    {
        public string? Description { get; set; }
        public string? ContentType { get; set; }
        public string? FileSizeText { get; set; }
        public DateTime? FileCreatedAt { get; set; }
        public string? UpdatedById { get; set; }
    }
}
