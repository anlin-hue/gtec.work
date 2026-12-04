namespace GTec.Procurix.Web.Models.Error
{
    public class StandardErrorViewModel
    {
        public int StatusCode { get; set; }

        public string BadgeText { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string Message { get; set; } = string.Empty;

        public string PrimaryActionText { get; set; } = "返回首頁";

        public string PrimaryActionUrl { get; set; } = "/";

        public string SecondaryActionText { get; set; } = "返回上一頁";

        public string? SecondaryActionUrl { get; set; }

        public string IllustrationPath { get; set; } = "/assets/media/illustrations/19.svg";

        public string IllustrationDarkPath { get; set; } = "/assets/media/illustrations/19-dark.svg";

        public string BadgeClass { get; set; } = "kt-badge kt-badge-sm gtec-icon-badge kt-badge-primary kt-badge-outline";

        public string? TraceId { get; set; }

        public string? OriginalPath { get; set; }

        public bool ShowTraceId { get; set; }

        public bool ShowOriginalPath { get; set; } = true;

        public string? TechnicalMessage { get; set; }

        public bool ShowTechnicalMessage { get; set; }
    }
}
