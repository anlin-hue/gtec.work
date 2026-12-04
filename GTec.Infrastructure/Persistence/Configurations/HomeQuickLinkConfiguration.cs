using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class HomeQuickLinkConfiguration : IEntityTypeConfiguration<HomeQuickLink>
    {
        public void Configure(EntityTypeBuilder<HomeQuickLink> builder)
        {
            builder.ToTable("HomeQuickLink", "cfg", tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_HomeQuickLink_LinkCode_NotEmpty", "LEN(LTRIM(RTRIM([LinkCode]))) > 0");
                tableBuilder.HasCheckConstraint("CK_HomeQuickLink_Title_NotEmpty", "LEN(LTRIM(RTRIM([Title]))) > 0");
                tableBuilder.HasCheckConstraint("CK_HomeQuickLink_LinkType", "[LinkType] IN (N'URL', N'FILE')");
                tableBuilder.HasCheckConstraint("CK_HomeQuickLink_SortOrder_Range", "[SortOrder] >= 0 AND [SortOrder] <= 9999");
            });

            builder.HasKey(x => x.Id);

            builder.Property(x => x.LinkCode)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.Title)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.Subtitle)
                .HasMaxLength(200);

            builder.Property(x => x.DisplayArea)
                .IsRequired()
                .HasMaxLength(50)
                .HasDefaultValue("HOME_RIGHT");

            builder.Property(x => x.LinkType)
                .IsRequired()
                .HasMaxLength(20)
                .HasDefaultValue("URL");

            builder.Property(x => x.Url)
                .HasMaxLength(1000);

            builder.Property(x => x.FileMasterId)
                .IsRequired(false);

            builder.Property(x => x.IconClass)
                .IsRequired()
                .HasMaxLength(100)
                .HasDefaultValue("ki-filled ki-document");

            builder.Property(x => x.IconToneClass)
                .IsRequired()
                .HasMaxLength(50)
                .HasDefaultValue("text-primary");

            builder.Property(x => x.Description)
                .HasMaxLength(1000);

            builder.Property(x => x.OpenInNewTab)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.SortOrder)
                .IsRequired()
                .HasDefaultValue(0);

            builder.Property(x => x.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedAt)
                .IsRequired(false);

            builder.Property(x => x.UpdatedById)
                .HasMaxLength(450);

            builder.HasOne(x => x.FileMaster)
                .WithMany()
                .HasForeignKey(x => x.FileMasterId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasIndex(x => x.LinkCode)
                .IsUnique();

            builder.HasIndex(x => new { x.DisplayArea, x.IsActive, x.SortOrder });

            builder.HasIndex(x => x.FileMasterId);

            builder.HasData(DefaultHomeQuickLinks.Items);
        }
    }

    internal static class DefaultHomeQuickLinks
    {
        private static readonly DateTime SeedCreatedAt = new(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc);

        public static readonly HomeQuickLink[] Items = new[]
        {
            new HomeQuickLink
            {
                Id = 1,
                LinkCode = "COMPANY_PROFILE",
                Title = "公司簡介",
                Subtitle = "發布日期：2026/05/15",
                DisplayArea = "HOME_RIGHT",
                LinkType = "FILE",
                Url = null,
                FileMasterId = null,
                IconClass = "ki-filled ki-document",
                IconToneClass = "text-primary",
                Description = "首頁右側快速下載：公司簡介。",
                OpenInNewTab = false,
                SortOrder = 10,
                IsActive = true,
                CreatedAt = SeedCreatedAt
            },
            new HomeQuickLink
            {
                Id = 2,
                LinkCode = "COMPANY_LOGO",
                Title = "公司 Logo",
                Subtitle = "發布日期：2026/05/15",
                DisplayArea = "HOME_RIGHT",
                LinkType = "FILE",
                Url = null,
                FileMasterId = null,
                IconClass = "ki-filled ki-picture",
                IconToneClass = "text-gray-700",
                Description = "首頁右側快速下載：公司 Logo。",
                OpenInNewTab = false,
                SortOrder = 20,
                IsActive = true,
                CreatedAt = SeedCreatedAt
            },
            new HomeQuickLink
            {
                Id = 3,
                LinkCode = "ORG_CHART",
                Title = "組織表",
                Subtitle = "發布日期：2026/05/15",
                DisplayArea = "HOME_RIGHT",
                LinkType = "FILE",
                Url = null,
                FileMasterId = null,
                IconClass = "ki-filled ki-people",
                IconToneClass = "text-success",
                Description = "首頁右側快速下載：組織表。",
                OpenInNewTab = false,
                SortOrder = 30,
                IsActive = true,
                CreatedAt = SeedCreatedAt
            },
            new HomeQuickLink
            {
                Id = 4,
                LinkCode = "PROJECT_PORTFOLIO",
                Title = "工程實績",
                Subtitle = "發布日期：2026/05/16",
                DisplayArea = "HOME_RIGHT",
                LinkType = "FILE",
                Url = null,
                FileMasterId = null,
                IconClass = "ki-filled ki-abstract-26",
                IconToneClass = "text-info",
                Description = "首頁右側快速下載：工程實績。",
                OpenInNewTab = false,
                SortOrder = 40,
                IsActive = true,
                CreatedAt = SeedCreatedAt
            },
            new HomeQuickLink
            {
                Id = 5,
                LinkCode = "PROFESSIONAL_LICENSE",
                Title = "專業證照",
                Subtitle = "發布日期：2026/05/16",
                DisplayArea = "HOME_RIGHT",
                LinkType = "FILE",
                Url = null,
                FileMasterId = null,
                IconClass = "ki-filled ki-award",
                IconToneClass = "text-warning",
                Description = "首頁右側快速下載：專業證照。",
                OpenInNewTab = false,
                SortOrder = 50,
                IsActive = true,
                CreatedAt = SeedCreatedAt
            },
            new HomeQuickLink
            {
                Id = 6,
                LinkCode = "PROJECT_MANAGEMENT",
                Title = "專案管理",
                Subtitle = "Projects",
                DisplayArea = "HOME_RIGHT",
                LinkType = "URL",
                Url = "/Project/Projects/Index",
                FileMasterId = null,
                IconClass = "ki-filled ki-briefcase",
                IconToneClass = "text-primary",
                Description = "首頁右側快速連結：專案管理。",
                OpenInNewTab = false,
                SortOrder = 60,
                IsActive = true,
                CreatedAt = SeedCreatedAt
            },
            new HomeQuickLink
            {
                Id = 7,
                LinkCode = "TESTING",
                Title = "功能測試",
                Subtitle = "Testing",
                DisplayArea = "HOME_RIGHT",
                LinkType = "URL",
                Url = "/test",
                FileMasterId = null,
                IconClass = "ki-filled ki-flask",
                IconToneClass = "text-warning",
                Description = "首頁右側快速連結：功能測試。",
                OpenInNewTab = false,
                SortOrder = 70,
                IsActive = true,
                CreatedAt = SeedCreatedAt
            }
        };
    }
}
