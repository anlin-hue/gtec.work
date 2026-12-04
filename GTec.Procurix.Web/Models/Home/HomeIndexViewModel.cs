using GTec.Procurix.Web.Areas.Portal.Models;

namespace GTec.Procurix.Web.Models.Home
{
    public class HomeIndexViewModel
    {
        public string SystemVersion { get; set; } = "Unknown";

        public List<HomeHeroSlideViewModel> HeroSlides { get; set; } = new()
        {
            HomeHeroSlideViewModel.DefaultSecurityNotice()
        };

        public List<HomeNoticeItemViewModel> NoticeBoardItems { get; set; } = new();

        public List<HomeAnnouncementListItemViewModel> LatestAnnouncements { get; set; } = new();

        public List<HomeQuickLinkCardViewModel> QuickLinks { get; set; } = new();
    }

    public class HomeHeroSlideViewModel
    {
        public int? Id { get; set; }
        public string AnnouncementCode { get; set; } = string.Empty;
        public string SmallTitle { get; set; } = string.Empty;
        public string MainTitle { get; set; } = string.Empty;
        public string BodyText { get; set; } = string.Empty;
        public string? Point1 { get; set; }
        public string? Point2 { get; set; }
        public string? Point3 { get; set; }
        public string? Point4 { get; set; }
        public string? LinkText { get; set; }
        public string? LinkUrl { get; set; }
        public bool OpenInNewTab { get; set; }
        public string? ImagePath { get; set; }
        public string? ImageDarkPath { get; set; }

        public IReadOnlyList<string> Points => new[] { Point1, Point2, Point3, Point4 }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .ToList();

        public static HomeHeroSlideViewModel DefaultSecurityNotice()
        {
            return new HomeHeroSlideViewModel
            {
                Id = null,
                AnnouncementCode = "SECURITY_NOTICE",
                SmallTitle = "吉大工程雲端辦公資安宣告",
                MainTitle = "落實 Google Workspace 使用安全",
                BodyText = "吉大工程以 Google Workspace 作為雲端辦公平台，請務必妥善保護個人帳號與公司文件。除定期修改密碼外，也請確認帳號安全設定、雙重驗證狀態、文件分享權限與郵件連結來源，避免帳號遭冒用、資料遭未授權存取或造成資訊外洩。",
                Point1 = "定期修改密碼",
                Point2 = "不共用帳號密碼",
                Point3 = "妥善設定分享權限",
                Point4 = "警覺釣魚郵件連結",
                LinkText = "查看公告內容",
                LinkUrl = "javascript:void(0);",
                ImagePath = "assets/media/illustrations/5.svg",
                ImageDarkPath = "assets/media/illustrations/5-dark.svg"
            };
        }
    }

    public class HomeNoticeItemViewModel
    {
        public int Id { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName => CategoryCode switch
        {
            "SECURITY" => "資安公告",
            "DOCUMENT" => "文件公告",
            "ADMIN" => "行政公告",
            "SYSTEM" => "系統公告",
            "ISO9001" => "ISO 9001",
            _ => "一般公告"
        };
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string IconClass { get; set; } = "ki-filled ki-notification-on";
        public string IconToneClass { get; set; } = "text-primary";
        public string BadgeText { get; set; } = "一般";
        public string BadgeClass { get; set; } = "kt-badge-secondary kt-badge-outline";
        public DateTime? PublishedAt { get; set; }
        public bool HasAttachments { get; set; }
    }

    public class HomeQuickLinkCardViewModel
    {
        public int Id { get; set; }
        public string LinkCode { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Subtitle { get; set; }
        public string LinkType { get; set; } = "URL";
        public string? Url { get; set; }
        public int? FileMasterId { get; set; }
        public string IconClass { get; set; } = "ki-filled ki-document";
        public string IconToneClass { get; set; } = "text-primary";
        public bool OpenInNewTab { get; set; }

        public bool IsDownloadReady => string.Equals(LinkType, "FILE", StringComparison.OrdinalIgnoreCase) && FileMasterId.HasValue;
        public bool IsUrlReady => string.Equals(LinkType, "URL", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(Url);
    }
}
