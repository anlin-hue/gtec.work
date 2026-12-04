using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace GTec.Procurix.Web.Areas.Portal.Models
{
    public class HomeAnnouncementListFilterViewModel
    {
        public string? Keyword { get; set; }
        public string? CategoryCode { get; set; }
        public bool? DisplayInHeroSlider { get; set; }
        public bool? DisplayInNoticeBoard { get; set; }
        public bool? IsPinned { get; set; }
        public bool? IsPublished { get; set; }
        public bool? IsActive { get; set; }
        public int PageIndex { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class HomeAnnouncementListItemViewModel
    {
        public int Id { get; set; }
        public string AnnouncementCode { get; set; } = string.Empty;
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName => HomeAnnouncementOptions.GetCategoryName(CategoryCode);
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string BadgeText { get; set; } = string.Empty;
        public string BadgeClass { get; set; } = string.Empty;
        public bool DisplayInHeroSlider { get; set; }
        public bool DisplayInNoticeBoard { get; set; }
        public bool IsPinned { get; set; }
        public bool IsActive { get; set; }
        public bool IsPublished { get; set; }
        public int HeroSortOrder { get; set; }
        public int PinnedSortOrder { get; set; }
        public int NoticeSortOrder { get; set; }
        public DateTime? PublishedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public int AttachmentCount { get; set; }
    }

    public class HomeAnnouncementAttachmentViewModel
    {
        public int Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string? DisplayName { get; set; }
        public string FileExtension { get; set; } = string.Empty;
        public long FileSizeBytes { get; set; }
        public int DownloadCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public string DisplayFileName => string.IsNullOrWhiteSpace(DisplayName) ? FileName : DisplayName!;
        public string DisplayFileSize => FileSizeBytes < 1024 ? $"{FileSizeBytes} B" : FileSizeBytes < 1024 * 1024 ? $"{FileSizeBytes / 1024D:0.#} KB" : $"{FileSizeBytes / 1024D / 1024D:0.#} MB";
    }

    public class HomeAnnouncementDetailsViewModel : HomeAnnouncementListItemViewModel
    {
        public string? Subtitle { get; set; }
        public string Content { get; set; } = string.Empty;
        public string? Point1 { get; set; }
        public string? Point2 { get; set; }
        public string? Point3 { get; set; }
        public string? Point4 { get; set; }
        public string? ImagePath { get; set; }
        public string? ImageDarkPath { get; set; }
        public string IconClass { get; set; } = string.Empty;
        public string IconToneClass { get; set; } = string.Empty;
        public string? LinkText { get; set; }
        public string? LinkUrl { get; set; }
        public bool OpenInNewTab { get; set; }
        public DateTime? HeroStartAt { get; set; }
        public DateTime? HeroEndAt { get; set; }
        public DateTime? PinnedUntil { get; set; }
        public DateTime? NoticeStartAt { get; set; }
        public DateTime? NoticeEndAt { get; set; }
        public DateTime? PublishStartAt { get; set; }
        public DateTime? PublishEndAt { get; set; }
        public string? UpdatedById { get; set; }
        public List<HomeAnnouncementAttachmentViewModel> Attachments { get; set; } = new();
    }

    public class HomeAnnouncementEditViewModel
    {
        public bool AutoNumber { get; set; }
        public int Id { get; set; }

        [Required(ErrorMessage = "請輸入公告代碼。")]
        [StringLength(50, ErrorMessage = "公告代碼最多 50 個字。")]
        [RegularExpression(@"^[A-Z0-9_]+$", ErrorMessage = "公告代碼只能使用大寫英文、數字與底線。")]
        [Display(Name = "公告代碼")]
        public string AnnouncementCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "請選擇公告分類。")]
        [StringLength(50, ErrorMessage = "公告分類最多 50 個字。")]
        [Display(Name = "公告分類")]
        public string CategoryCode { get; set; } = "GENERAL";

        [Required(ErrorMessage = "請輸入公告標題。")]
        [StringLength(200, ErrorMessage = "公告標題最多 200 個字。")]
        [Display(Name = "公告標題")]
        public string Title { get; set; } = string.Empty;

        [StringLength(300, ErrorMessage = "副標題最多 300 個字。")]
        [Display(Name = "副標題")]
        public string? Subtitle { get; set; }

        [Required(ErrorMessage = "請輸入公告摘要。")]
        [StringLength(500, ErrorMessage = "公告摘要最多 500 個字。")]
        [Display(Name = "公告摘要")]
        public string Summary { get; set; } = string.Empty;

        [Required(ErrorMessage = "請輸入公告內容。")]
        [Display(Name = "公告內容")]
        public string Content { get; set; } = string.Empty;

        [StringLength(200, ErrorMessage = "重點一最多 200 個字。")]
        [Display(Name = "重點一")]
        public string? Point1 { get; set; }

        [StringLength(200, ErrorMessage = "重點二最多 200 個字。")]
        [Display(Name = "重點二")]
        public string? Point2 { get; set; }

        [StringLength(200, ErrorMessage = "重點三最多 200 個字。")]
        [Display(Name = "重點三")]
        public string? Point3 { get; set; }

        [StringLength(200, ErrorMessage = "重點四最多 200 個字。")]
        [Display(Name = "重點四")]
        public string? Point4 { get; set; }

        [StringLength(500, ErrorMessage = "圖片路徑最多 500 個字。")]
        [Display(Name = "公告圖片路徑")]
        public string? ImagePath { get; set; }

        [StringLength(500, ErrorMessage = "深色圖片路徑最多 500 個字。")]
        [Display(Name = "深色圖片路徑")]
        public string? ImageDarkPath { get; set; }

        [StringLength(100, ErrorMessage = "Icon class 最多 100 個字。")]
        [Display(Name = "Icon Class")]
        public string IconClass { get; set; } = "ki-filled ki-notification-on";

        [StringLength(100, ErrorMessage = "Icon 色系最多 100 個字。")]
        [Display(Name = "Icon 色系")]
        public string IconToneClass { get; set; } = "text-primary";

        [StringLength(50, ErrorMessage = "標籤文字最多 50 個字。")]
        [Display(Name = "公告標籤")]
        public string BadgeText { get; set; } = "一般";

        [StringLength(100, ErrorMessage = "標籤 class 最多 100 個字。")]
        [Display(Name = "標籤 Class")]
        public string BadgeClass { get; set; } = "kt-badge-secondary kt-badge-outline";

        [StringLength(100, ErrorMessage = "連結文字最多 100 個字。")]
        [Display(Name = "連結文字")]
        public string? LinkText { get; set; }

        [StringLength(500, ErrorMessage = "連結網址最多 500 個字。")]
        [Display(Name = "連結網址")]
        public string? LinkUrl { get; set; }

        [Display(Name = "另開視窗")]
        public bool OpenInNewTab { get; set; }

        [Display(Name = "顯示於首頁 Slide")]
        public bool DisplayInHeroSlider { get; set; }

        [Range(0, 9999, ErrorMessage = "Slide 排序必須介於 0 到 9999。")]
        [Display(Name = "Slide 排序")]
        public int HeroSortOrder { get; set; }

        [Display(Name = "Slide 起始時間")]
        public DateTime? HeroStartAt { get; set; }

        [Display(Name = "Slide 結束時間")]
        public DateTime? HeroEndAt { get; set; }

        [Display(Name = "顯示於首頁公告欄")]
        public bool DisplayInNoticeBoard { get; set; }

        [Display(Name = "置頂")]
        public bool IsPinned { get; set; }

        [Range(0, 9999, ErrorMessage = "置頂排序必須介於 0 到 9999。")]
        [Display(Name = "置頂排序")]
        public int PinnedSortOrder { get; set; }

        [Display(Name = "置頂到期日")]
        public DateTime? PinnedUntil { get; set; }

        [Range(0, 9999, ErrorMessage = "公告欄排序必須介於 0 到 9999。")]
        [Display(Name = "公告欄排序")]
        public int NoticeSortOrder { get; set; }

        [Display(Name = "公告欄起始時間")]
        public DateTime? NoticeStartAt { get; set; }

        [Display(Name = "公告欄結束時間")]
        public DateTime? NoticeEndAt { get; set; }

        [Display(Name = "啟用")]
        public bool IsActive { get; set; }

        [Display(Name = "發布")]
        public bool IsPublished { get; set; }

        [Display(Name = "發布日期")]
        public DateTime? PublishedAt { get; set; }

        [Display(Name = "上架時間")]
        public DateTime? PublishStartAt { get; set; }

        [Display(Name = "下架時間")]
        public DateTime? PublishEndAt { get; set; }

        [Display(Name = "公告附件")]
        public List<IFormFile> UploadFiles { get; set; } = new();

        public List<HomeAnnouncementReplacementFileInput> ReplacementFiles { get; set; } = new();

        public List<int> RemoveAttachmentIds { get; set; } = new();

        public List<HomeAnnouncementAttachmentViewModel> ExistingAttachments { get; set; } = new();

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class HomeAnnouncementReplacementFileInput
    {
        public int AttachmentId { get; set; }
        public IFormFile? File { get; set; }
    }

    public static class HomeAnnouncementOptions
    {
        public static IReadOnlyList<(string Value, string Text)> Categories { get; } = new[]
        {
            ("SECURITY", "資安公告"),
            ("DOCUMENT", "文件公告"),
            ("ADMIN", "行政公告"),
            ("SYSTEM", "系統公告"),
            ("ISO9001", "ISO 9001"),
            ("GENERAL", "一般公告")
        };

        public static string GetCategoryName(string? categoryCode)
        {
            return Categories.FirstOrDefault(x => string.Equals(x.Value, categoryCode, StringComparison.OrdinalIgnoreCase)).Text ?? "一般公告";
        }
    }
}
