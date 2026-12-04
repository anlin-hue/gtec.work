using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class HomeAnnouncementConfiguration : IEntityTypeConfiguration<HomeAnnouncement>
    {
        public void Configure(EntityTypeBuilder<HomeAnnouncement> builder)
        {
            builder.ToTable("HomeAnnouncement", "cfg", tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_HomeAnnouncement_AnnouncementCode_NotEmpty", "LEN(LTRIM(RTRIM([AnnouncementCode]))) > 0");
                tableBuilder.HasCheckConstraint("CK_HomeAnnouncement_Title_NotEmpty", "LEN(LTRIM(RTRIM([Title]))) > 0");
                tableBuilder.HasCheckConstraint("CK_HomeAnnouncement_CategoryCode_NotEmpty", "LEN(LTRIM(RTRIM([CategoryCode]))) > 0");
                tableBuilder.HasCheckConstraint("CK_HomeAnnouncement_HeroSortOrder_Range", "[HeroSortOrder] >= 0 AND [HeroSortOrder] <= 9999");
                tableBuilder.HasCheckConstraint("CK_HomeAnnouncement_NoticeSortOrder_Range", "[NoticeSortOrder] >= 0 AND [NoticeSortOrder] <= 9999");
                tableBuilder.HasCheckConstraint("CK_HomeAnnouncement_PinnedSortOrder_Range", "[PinnedSortOrder] >= 0 AND [PinnedSortOrder] <= 9999");
            });

            builder.HasKey(x => x.Id);

            builder.Property(x => x.AnnouncementCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.CategoryCode).IsRequired().HasMaxLength(50).HasDefaultValue("GENERAL");
            builder.Property(x => x.Title).IsRequired().HasMaxLength(200).HasDefaultValue("");
            builder.Property(x => x.Subtitle).HasMaxLength(300);
            builder.Property(x => x.Summary).IsRequired().HasMaxLength(500).HasDefaultValue("");
            builder.Property(x => x.Content).IsRequired();
            builder.Property(x => x.Point1).HasMaxLength(200);
            builder.Property(x => x.Point2).HasMaxLength(200);
            builder.Property(x => x.Point3).HasMaxLength(200);
            builder.Property(x => x.Point4).HasMaxLength(200);
            builder.Property(x => x.ImagePath).HasMaxLength(500);
            builder.Property(x => x.ImageDarkPath).HasMaxLength(500);
            builder.Property(x => x.IconClass).IsRequired().HasMaxLength(100).HasDefaultValue("ki-filled ki-notification-on");
            builder.Property(x => x.IconToneClass).IsRequired().HasMaxLength(100).HasDefaultValue("text-primary");
            builder.Property(x => x.BadgeText).IsRequired().HasMaxLength(50).HasDefaultValue("一般");
            builder.Property(x => x.BadgeClass).IsRequired().HasMaxLength(100).HasDefaultValue("kt-badge-secondary kt-badge-outline");
            builder.Property(x => x.LinkText).HasMaxLength(100);
            builder.Property(x => x.LinkUrl).HasMaxLength(500);
            builder.Property(x => x.OpenInNewTab).HasDefaultValue(false);

            builder.Property(x => x.DisplayInHeroSlider).HasDefaultValue(false);
            builder.Property(x => x.HeroSortOrder).HasDefaultValue(0);

            builder.Property(x => x.DisplayInNoticeBoard).HasDefaultValue(false);
            builder.Property(x => x.IsPinned).HasDefaultValue(false);
            builder.Property(x => x.PinnedSortOrder).HasDefaultValue(0);
            builder.Property(x => x.NoticeSortOrder).HasDefaultValue(0);

            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.IsPublished).HasDefaultValue(true);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasMaxLength(450);

            builder.HasIndex(x => x.AnnouncementCode).IsUnique();
            builder.HasIndex(x => new { x.IsActive, x.IsPublished, x.DisplayInHeroSlider, x.HeroSortOrder });
            builder.HasIndex(x => new { x.IsActive, x.IsPublished, x.DisplayInNoticeBoard, x.IsPinned, x.PinnedSortOrder });
            builder.HasIndex(x => new { x.CategoryCode, x.PublishedAt });

            builder.HasData(DefaultHomeAnnouncements.Items);
        }
    }

    internal static class DefaultHomeAnnouncements
    {
        private static readonly DateTime SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime SeedPublishedAt = new(2026, 5, 15, 0, 0, 0, DateTimeKind.Utc);

        public static readonly HomeAnnouncement[] Items = new[]
        {
            new HomeAnnouncement
            {
                Id = 1,
                AnnouncementCode = "SECURITY_NOTICE",
                CategoryCode = "SECURITY",
                Title = "落實 Google Workspace 使用安全",
                Subtitle = "吉大工程雲端辦公資安宣告",
                Summary = "吉大工程以 Google Workspace 作為雲端辦公平台，請務必妥善保護個人帳號與公司文件。",
                Content = "吉大工程以 Google Workspace 作為雲端辦公平台，請務必妥善保護個人帳號與公司文件。除定期修改密碼外，也請確認帳號安全設定、雙重驗證狀態、文件分享權限與郵件連結來源，避免帳號遭冒用、資料遭未授權存取或造成資訊外洩。",
                Point1 = "定期修改密碼",
                Point2 = "不共用帳號密碼",
                Point3 = "妥善設定分享權限",
                Point4 = "警覺釣魚郵件連結",
                ImagePath = "assets/media/illustrations/5.svg",
                ImageDarkPath = "assets/media/illustrations/5-dark.svg",
                IconClass = "ki-filled ki-notification-on",
                IconToneClass = "text-primary",
                BadgeText = "資安公告",
                BadgeClass = "kt-badge-primary kt-badge-outline",
                LinkText = "查看公告內容",
                LinkUrl = "javascript:void(0);",
                OpenInNewTab = false,
                DisplayInHeroSlider = true,
                HeroSortOrder = 10,
                DisplayInNoticeBoard = true,
                IsPinned = true,
                PinnedSortOrder = 10,
                NoticeSortOrder = 10,
                IsActive = true,
                IsPublished = true,
                PublishedAt = SeedPublishedAt,
                CreatedAt = SeedCreatedAt
            }
        };
    }
}
