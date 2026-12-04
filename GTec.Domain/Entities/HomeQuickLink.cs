using System;

namespace GTec.Domain.Entities
{
    /// <summary>
    /// 首頁快速連結 / 資源下載資訊卡設定。
    /// 可連結外部 URL、系統內部頁面，或綁定 FileMaster 下載 Cloud Storage 檔案。
    /// </summary>
    public class HomeQuickLink
    {
        public int Id { get; set; }

        public string LinkCode { get; set; } = null!;

        public string Title { get; set; } = null!;

        public string? Subtitle { get; set; }

        public string DisplayArea { get; set; } = "HOME_RIGHT";

        public string LinkType { get; set; } = "URL";

        public string? Url { get; set; }

        public int? FileMasterId { get; set; }

        public string IconClass { get; set; } = "ki-filled ki-document";

        public string IconToneClass { get; set; } = "text-primary";

        public string? Description { get; set; }

        public bool OpenInNewTab { get; set; }

        public int SortOrder { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }

        public string? UpdatedById { get; set; }

        public FileMaster? FileMaster { get; set; }
    }
}
