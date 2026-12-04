namespace GTec.Domain.Entities
{
    public class HomeAnnouncement
    {
        public int Id { get; set; }

        public string AnnouncementCode { get; set; } = null!;

        // Shared announcement content.
        public string CategoryCode { get; set; } = "GENERAL";
        public string Title { get; set; } = null!;
        public string? Subtitle { get; set; }
        public string Summary { get; set; } = null!;
        public string Content { get; set; } = null!;
        public string? Point1 { get; set; }
        public string? Point2 { get; set; }
        public string? Point3 { get; set; }
        public string? Point4 { get; set; }
        public string? ImagePath { get; set; }
        public string? ImageDarkPath { get; set; }
        public string IconClass { get; set; } = "ki-filled ki-notification-on";
        public string IconToneClass { get; set; } = "text-primary";
        public string BadgeText { get; set; } = "一般";
        public string BadgeClass { get; set; } = "kt-badge-secondary kt-badge-outline";
        public string? LinkText { get; set; }
        public string? LinkUrl { get; set; }
        public bool OpenInNewTab { get; set; }

        // Home hero slider controls.
        public bool DisplayInHeroSlider { get; set; }
        public int HeroSortOrder { get; set; }
        public DateTime? HeroStartAt { get; set; }
        public DateTime? HeroEndAt { get; set; }

        // Home notice board controls.
        public bool DisplayInNoticeBoard { get; set; }
        public bool IsPinned { get; set; }
        public int PinnedSortOrder { get; set; }
        public DateTime? PinnedUntil { get; set; }
        public int NoticeSortOrder { get; set; }
        public DateTime? NoticeStartAt { get; set; }
        public DateTime? NoticeEndAt { get; set; }

        // Publishing controls.
        public bool IsActive { get; set; } = true;
        public bool IsPublished { get; set; } = true;
        public DateTime? PublishedAt { get; set; }
        public DateTime? PublishStartAt { get; set; }
        public DateTime? PublishEndAt { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedById { get; set; }
    }
}
