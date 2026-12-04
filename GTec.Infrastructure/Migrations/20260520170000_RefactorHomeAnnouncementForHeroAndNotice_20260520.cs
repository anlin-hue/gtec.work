using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GTec.Infrastructure.Migrations
{
    public partial class RefactorHomeAnnouncementForHeroAndNotice_20260520 : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF SCHEMA_ID(N'cfg') IS NULL
    EXEC(N'CREATE SCHEMA [cfg]');

IF OBJECT_ID(N'[cfg].[HomeAnnouncement]', N'U') IS NULL
BEGIN
    CREATE TABLE [cfg].[HomeAnnouncement]
    (
        [Id] INT IDENTITY(1,1) NOT NULL CONSTRAINT [PK_HomeAnnouncement] PRIMARY KEY,
        [AnnouncementCode] NVARCHAR(50) NOT NULL,
        [SmallTitle] NVARCHAR(100) NOT NULL,
        [MainTitle] NVARCHAR(200) NOT NULL,
        [BodyText] NVARCHAR(1000) NOT NULL,
        [Point1] NVARCHAR(100) NULL,
        [Point2] NVARCHAR(100) NULL,
        [Point3] NVARCHAR(100) NULL,
        [Point4] NVARCHAR(100) NULL,
        [LinkText] NVARCHAR(100) NULL,
        [LinkUrl] NVARCHAR(500) NULL,
        [ImagePath] NVARCHAR(500) NULL,
        [ImageDarkPath] NVARCHAR(500) NULL,
        [SortOrder] INT NOT NULL CONSTRAINT [DF_HomeAnnouncement_SortOrder] DEFAULT (0),
        [CategoryCode] NVARCHAR(50) NOT NULL CONSTRAINT [DF_HomeAnnouncement_CategoryCode] DEFAULT (N'GENERAL'),
        [Title] NVARCHAR(200) NOT NULL CONSTRAINT [DF_HomeAnnouncement_Title] DEFAULT (N''),
        [Subtitle] NVARCHAR(300) NULL,
        [Summary] NVARCHAR(500) NOT NULL CONSTRAINT [DF_HomeAnnouncement_Summary] DEFAULT (N''),
        [Content] NVARCHAR(MAX) NOT NULL CONSTRAINT [DF_HomeAnnouncement_Content] DEFAULT (N''),
        [IconClass] NVARCHAR(100) NOT NULL CONSTRAINT [DF_HomeAnnouncement_IconClass] DEFAULT (N'ki-filled ki-notification-on'),
        [IconToneClass] NVARCHAR(100) NOT NULL CONSTRAINT [DF_HomeAnnouncement_IconToneClass] DEFAULT (N'text-primary'),
        [BadgeText] NVARCHAR(50) NOT NULL CONSTRAINT [DF_HomeAnnouncement_BadgeText] DEFAULT (N'一般'),
        [BadgeClass] NVARCHAR(100) NOT NULL CONSTRAINT [DF_HomeAnnouncement_BadgeClass] DEFAULT (N'kt-badge-secondary kt-badge-outline'),
        [OpenInNewTab] BIT NOT NULL CONSTRAINT [DF_HomeAnnouncement_OpenInNewTab] DEFAULT (0),
        [DisplayInHeroSlider] BIT NOT NULL CONSTRAINT [DF_HomeAnnouncement_DisplayInHeroSlider] DEFAULT (0),
        [HeroSmallTitle] NVARCHAR(100) NULL,
        [HeroTitle] NVARCHAR(200) NULL,
        [HeroBody] NVARCHAR(1000) NULL,
        [HeroPoint1] NVARCHAR(200) NULL,
        [HeroPoint2] NVARCHAR(200) NULL,
        [HeroPoint3] NVARCHAR(200) NULL,
        [HeroPoint4] NVARCHAR(200) NULL,
        [HeroImagePath] NVARCHAR(500) NULL,
        [HeroImageDarkPath] NVARCHAR(500) NULL,
        [HeroSortOrder] INT NOT NULL CONSTRAINT [DF_HomeAnnouncement_HeroSortOrder] DEFAULT (0),
        [HeroStartAt] DATETIME2 NULL,
        [HeroEndAt] DATETIME2 NULL,
        [DisplayInNoticeBoard] BIT NOT NULL CONSTRAINT [DF_HomeAnnouncement_DisplayInNoticeBoard] DEFAULT (0),
        [IsPinned] BIT NOT NULL CONSTRAINT [DF_HomeAnnouncement_IsPinned] DEFAULT (0),
        [PinnedSortOrder] INT NOT NULL CONSTRAINT [DF_HomeAnnouncement_PinnedSortOrder] DEFAULT (0),
        [PinnedUntil] DATETIME2 NULL,
        [NoticeSortOrder] INT NOT NULL CONSTRAINT [DF_HomeAnnouncement_NoticeSortOrder] DEFAULT (0),
        [NoticeStartAt] DATETIME2 NULL,
        [NoticeEndAt] DATETIME2 NULL,
        [IsActive] BIT NOT NULL CONSTRAINT [DF_HomeAnnouncement_IsActive] DEFAULT (1),
        [IsPublished] BIT NOT NULL CONSTRAINT [DF_HomeAnnouncement_IsPublished] DEFAULT (1),
        [PublishedAt] DATETIME2 NULL,
        [PublishStartAt] DATETIME2 NULL,
        [PublishEndAt] DATETIME2 NULL,
        [CreatedAt] DATETIME2 NOT NULL CONSTRAINT [DF_HomeAnnouncement_CreatedAt] DEFAULT (SYSUTCDATETIME()),
        [UpdatedAt] DATETIME2 NULL,
        [UpdatedById] NVARCHAR(450) NULL
    );
END
ELSE
BEGIN
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'CategoryCode') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [CategoryCode] NVARCHAR(50) NOT NULL CONSTRAINT [DF_HomeAnnouncement_CategoryCode] DEFAULT (N'GENERAL');
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'Title') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [Title] NVARCHAR(200) NOT NULL CONSTRAINT [DF_HomeAnnouncement_Title] DEFAULT (N'');
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'Subtitle') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [Subtitle] NVARCHAR(300) NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'Summary') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [Summary] NVARCHAR(500) NOT NULL CONSTRAINT [DF_HomeAnnouncement_Summary] DEFAULT (N'');
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'Content') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [Content] NVARCHAR(MAX) NOT NULL CONSTRAINT [DF_HomeAnnouncement_Content] DEFAULT (N'');
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'IconClass') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [IconClass] NVARCHAR(100) NOT NULL CONSTRAINT [DF_HomeAnnouncement_IconClass] DEFAULT (N'ki-filled ki-notification-on');
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'IconToneClass') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [IconToneClass] NVARCHAR(100) NOT NULL CONSTRAINT [DF_HomeAnnouncement_IconToneClass] DEFAULT (N'text-primary');
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'BadgeText') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [BadgeText] NVARCHAR(50) NOT NULL CONSTRAINT [DF_HomeAnnouncement_BadgeText] DEFAULT (N'一般');
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'BadgeClass') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [BadgeClass] NVARCHAR(100) NOT NULL CONSTRAINT [DF_HomeAnnouncement_BadgeClass] DEFAULT (N'kt-badge-secondary kt-badge-outline');
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'OpenInNewTab') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [OpenInNewTab] BIT NOT NULL CONSTRAINT [DF_HomeAnnouncement_OpenInNewTab] DEFAULT (0);
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'DisplayInHeroSlider') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [DisplayInHeroSlider] BIT NOT NULL CONSTRAINT [DF_HomeAnnouncement_DisplayInHeroSlider] DEFAULT (0);
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroSmallTitle') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroSmallTitle] NVARCHAR(100) NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroTitle') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroTitle] NVARCHAR(200) NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroBody') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroBody] NVARCHAR(1000) NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroPoint1') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroPoint1] NVARCHAR(200) NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroPoint2') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroPoint2] NVARCHAR(200) NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroPoint3') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroPoint3] NVARCHAR(200) NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroPoint4') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroPoint4] NVARCHAR(200) NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroImagePath') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroImagePath] NVARCHAR(500) NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroImageDarkPath') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroImageDarkPath] NVARCHAR(500) NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroSortOrder') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroSortOrder] INT NOT NULL CONSTRAINT [DF_HomeAnnouncement_HeroSortOrder] DEFAULT (0);
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroStartAt') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroStartAt] DATETIME2 NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'HeroEndAt') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [HeroEndAt] DATETIME2 NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'DisplayInNoticeBoard') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [DisplayInNoticeBoard] BIT NOT NULL CONSTRAINT [DF_HomeAnnouncement_DisplayInNoticeBoard] DEFAULT (0);
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'IsPinned') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [IsPinned] BIT NOT NULL CONSTRAINT [DF_HomeAnnouncement_IsPinned] DEFAULT (0);
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'PinnedSortOrder') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [PinnedSortOrder] INT NOT NULL CONSTRAINT [DF_HomeAnnouncement_PinnedSortOrder] DEFAULT (0);
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'PinnedUntil') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [PinnedUntil] DATETIME2 NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'NoticeSortOrder') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [NoticeSortOrder] INT NOT NULL CONSTRAINT [DF_HomeAnnouncement_NoticeSortOrder] DEFAULT (0);
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'NoticeStartAt') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [NoticeStartAt] DATETIME2 NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'NoticeEndAt') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [NoticeEndAt] DATETIME2 NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'PublishStartAt') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [PublishStartAt] DATETIME2 NULL;
    IF COL_LENGTH(N'cfg.HomeAnnouncement', N'PublishEndAt') IS NULL ALTER TABLE [cfg].[HomeAnnouncement] ADD [PublishEndAt] DATETIME2 NULL;
END;

UPDATE [cfg].[HomeAnnouncement]
SET
    [CategoryCode] = CASE WHEN [CategoryCode] = N'GENERAL' AND [AnnouncementCode] LIKE '%SECURITY%' THEN N'SECURITY' ELSE [CategoryCode] END,
    [Title] = CASE WHEN ISNULL([Title], N'') = N'' THEN CASE WHEN ISNULL([MainTitle], N'') = N'' THEN [AnnouncementCode] ELSE [MainTitle] END ELSE [Title] END,
    [Subtitle] = CASE WHEN [Subtitle] IS NULL THEN [SmallTitle] ELSE [Subtitle] END,
    [Summary] = CASE WHEN ISNULL([Summary], N'') = N'' THEN CASE WHEN LEN(ISNULL([BodyText], N'')) > 500 THEN LEFT([BodyText], 500) ELSE ISNULL([BodyText], N'') END ELSE [Summary] END,
    [Content] = CASE WHEN ISNULL([Content], N'') = N'' THEN ISNULL([BodyText], N'') ELSE [Content] END,
    [BadgeText] = CASE WHEN ISNULL([BadgeText], N'') = N'一般' THEN N'置頂' ELSE [BadgeText] END,
    [BadgeClass] = CASE WHEN ISNULL([BadgeClass], N'') = N'kt-badge-secondary kt-badge-outline' THEN N'kt-badge-success kt-badge-outline' ELSE [BadgeClass] END,
    [DisplayInHeroSlider] = 1,
    [HeroSmallTitle] = CASE WHEN [HeroSmallTitle] IS NULL THEN [SmallTitle] ELSE [HeroSmallTitle] END,
    [HeroTitle] = CASE WHEN [HeroTitle] IS NULL THEN [MainTitle] ELSE [HeroTitle] END,
    [HeroBody] = CASE WHEN [HeroBody] IS NULL THEN [BodyText] ELSE [HeroBody] END,
    [HeroPoint1] = CASE WHEN [HeroPoint1] IS NULL THEN [Point1] ELSE [HeroPoint1] END,
    [HeroPoint2] = CASE WHEN [HeroPoint2] IS NULL THEN [Point2] ELSE [HeroPoint2] END,
    [HeroPoint3] = CASE WHEN [HeroPoint3] IS NULL THEN [Point3] ELSE [HeroPoint3] END,
    [HeroPoint4] = CASE WHEN [HeroPoint4] IS NULL THEN [Point4] ELSE [HeroPoint4] END,
    [HeroImagePath] = CASE WHEN [HeroImagePath] IS NULL THEN [ImagePath] ELSE [HeroImagePath] END,
    [HeroImageDarkPath] = CASE WHEN [HeroImageDarkPath] IS NULL THEN [ImageDarkPath] ELSE [HeroImageDarkPath] END,
    [HeroSortOrder] = CASE WHEN [HeroSortOrder] = 0 THEN [SortOrder] ELSE [HeroSortOrder] END,
    [DisplayInNoticeBoard] = 1,
    [IsPinned] = 1,
    [PinnedSortOrder] = CASE WHEN [PinnedSortOrder] = 0 THEN [SortOrder] ELSE [PinnedSortOrder] END,
    [NoticeSortOrder] = CASE WHEN [NoticeSortOrder] = 0 THEN [SortOrder] ELSE [NoticeSortOrder] END
WHERE [AnnouncementCode] = N'SECURITY_NOTICE' OR ISNULL([Title], N'') = N'' OR ISNULL([Content], N'') = N'';

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HomeAnnouncement_AnnouncementCode' AND object_id = OBJECT_ID(N'[cfg].[HomeAnnouncement]'))
    CREATE UNIQUE INDEX [IX_HomeAnnouncement_AnnouncementCode] ON [cfg].[HomeAnnouncement]([AnnouncementCode]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HomeAnnouncement_IsActive_IsPublished_DisplayInHeroSlider_HeroSortOrder' AND object_id = OBJECT_ID(N'[cfg].[HomeAnnouncement]'))
    CREATE INDEX [IX_HomeAnnouncement_IsActive_IsPublished_DisplayInHeroSlider_HeroSortOrder] ON [cfg].[HomeAnnouncement]([IsActive], [IsPublished], [DisplayInHeroSlider], [HeroSortOrder]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HomeAnnouncement_IsActive_IsPublished_DisplayInNoticeBoard_IsPinned_PinnedSortOrder' AND object_id = OBJECT_ID(N'[cfg].[HomeAnnouncement]'))
    CREATE INDEX [IX_HomeAnnouncement_IsActive_IsPublished_DisplayInNoticeBoard_IsPinned_PinnedSortOrder] ON [cfg].[HomeAnnouncement]([IsActive], [IsPublished], [DisplayInNoticeBoard], [IsPinned], [PinnedSortOrder]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HomeAnnouncement_CategoryCode_PublishedAt' AND object_id = OBJECT_ID(N'[cfg].[HomeAnnouncement]'))
    CREATE INDEX [IX_HomeAnnouncement_CategoryCode_PublishedAt] ON [cfg].[HomeAnnouncement]([CategoryCode], [PublishedAt]);
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[cfg].[HomeAnnouncement]', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HomeAnnouncement_IsActive_IsPublished_DisplayInHeroSlider_HeroSortOrder' AND object_id = OBJECT_ID(N'[cfg].[HomeAnnouncement]')) DROP INDEX [IX_HomeAnnouncement_IsActive_IsPublished_DisplayInHeroSlider_HeroSortOrder] ON [cfg].[HomeAnnouncement];
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HomeAnnouncement_IsActive_IsPublished_DisplayInNoticeBoard_IsPinned_PinnedSortOrder' AND object_id = OBJECT_ID(N'[cfg].[HomeAnnouncement]')) DROP INDEX [IX_HomeAnnouncement_IsActive_IsPublished_DisplayInNoticeBoard_IsPinned_PinnedSortOrder] ON [cfg].[HomeAnnouncement];
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HomeAnnouncement_CategoryCode_PublishedAt' AND object_id = OBJECT_ID(N'[cfg].[HomeAnnouncement]')) DROP INDEX [IX_HomeAnnouncement_CategoryCode_PublishedAt] ON [cfg].[HomeAnnouncement];
END;
");
        }
    }
}
