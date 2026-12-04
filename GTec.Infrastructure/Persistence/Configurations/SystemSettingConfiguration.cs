using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
    {
        public void Configure(EntityTypeBuilder<SystemSetting> builder)
        {
            builder.ToTable("SystemSetting", "cfg", tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_SystemSetting_SettingGroup_NotEmpty", "LEN(LTRIM(RTRIM([SettingGroup]))) > 0");
                tableBuilder.HasCheckConstraint("CK_SystemSetting_SettingKey_NotEmpty", "LEN(LTRIM(RTRIM([SettingKey]))) > 0");
                tableBuilder.HasCheckConstraint("CK_SystemSetting_ValueType", "[ValueType] IN (N'String', N'Int', N'Decimal', N'Bool', N'Json')");
                tableBuilder.HasCheckConstraint("CK_SystemSetting_SortOrder_Range", "[SortOrder] >= 0 AND [SortOrder] <= 9999");
            });

            builder.HasKey(x => x.Id);

            builder.Property(x => x.SettingGroup)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.SettingKey)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.SettingName)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.SettingValue)
                .HasColumnType("nvarchar(max)");

            builder.Property(x => x.ValueType)
                .IsRequired()
                .HasMaxLength(20)
                .HasDefaultValue("String");

            builder.Property(x => x.Description)
                .HasMaxLength(500);

            builder.Property(x => x.IsEncrypted)
                .HasDefaultValue(false);

            builder.Property(x => x.IsSystem)
                .HasDefaultValue(true);

            builder.Property(x => x.IsEditable)
                .HasDefaultValue(true);

            builder.Property(x => x.SortOrder)
                .HasDefaultValue(0);

            builder.Property(x => x.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedById)
                .HasMaxLength(450);

            builder.HasIndex(x => x.SettingKey)
                .IsUnique();

            builder.HasIndex(x => new { x.SettingGroup, x.SortOrder, x.SettingKey });

            builder.HasData(DefaultSystemSettings.Items);
        }
    }

    internal static class DefaultSystemSettings
    {
        private static readonly DateTime SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static readonly SystemSetting[] Items = new[]
        {
            Create(1, "System", "System.SiteName", "系統名稱", "GTec Hub 管理系統", "String", "顯示於登入頁、頁面標題或系統識別文字。", 10),
            Create(2, "System", "System.CompanyName", "公司名稱", "吉大工程股份有限公司", "String", "系統所屬公司名稱。", 20),
            Create(3, "System", "System.DefaultCulture", "預設語系", "zh-TW", "String", "系統預設語系。第一版僅作為參數保留，尚未套用。", 30),
            Create(4, "System", "System.TimeZone", "預設時區", "Asia/Taipei", "String", "系統預設時區。第一版僅作為參數保留，尚未套用。", 40),

            Create(5, "Auth", "Auth.AutoCreateUser", "自動建立使用者", "true", "Bool", "Google Workspace 使用者首次登入時，是否自動建立 ASP.NET Identity 使用者。", 110),
            Create(6, "Auth", "Auth.DefaultRole", "新使用者預設角色", "User", "String", "自動建立使用者後預設指派的角色。", 120),
            Create(7, "Auth", "Auth.NewUserDefaultActive", "新使用者預設啟用", "true", "Bool", "自動建立的使用者是否預設啟用。", 130),
            Create(8, "Auth", "Auth.LocalLoginEnabled", "允許 Email 登入", "false", "Bool", "是否允許本機 Email / 密碼登入。", 140),
            Create(9, "Auth", "Auth.ForgotPasswordEnabled", "允許忘記密碼", "false", "Bool", "登入頁是否開放忘記密碼功能。", 150),
            Create(10, "Auth", "Auth.SignUpEnabled", "允許自行註冊", "false", "Bool", "登入頁是否開放自行註冊功能。", 160),

            Create(11, "GoogleWorkspace", "GoogleWorkspace.AutoSyncEnabled", "啟用自動同步", "true", "Bool", "是否啟用 Google Workspace 員工資料自動同步。", 210),
            Create(12, "GoogleWorkspace", "GoogleWorkspace.SyncIntervalHours", "自動同步間隔小時", "24", "Int", "Google Workspace 自動同步間隔。", 220),
            Create(13, "GoogleWorkspace", "GoogleWorkspace.IncludeSuspendedUsers", "包含停用帳號", "true", "Bool", "同步 Google Workspace 使用者時是否包含已停用帳號。", 230),

            Create(14, "Storage", "Storage.SignedUrlExpirationMinutes", "簽署網址有效分鐘", "10", "Int", "Cloud Storage 下載簽署網址有效時間。", 310),
            Create(15, "Storage", "Storage.UploadEnabled", "允許上傳", "true", "Bool", "系統是否允許檔案上傳。", 320),
            Create(16, "Storage", "Storage.DownloadEnabled", "允許下載", "true", "Bool", "系統是否允許檔案下載。", 330),
            Create(17, "Storage", "Storage.MaxUploadSizeMB", "單檔上傳上限 MB", "50", "Int", "單一檔案上傳大小上限。", 340),
            Create(18, "Storage", "Storage.AllowedExtensions", "允許副檔名", "pdf,jpg,jpeg,png,xlsx,docx", "String", "允許上傳的副檔名清單，以逗號分隔。", 350),

            Create(19, "Mail", "Mail.Enabled", "啟用郵件發送", "false", "Bool", "是否啟用系統郵件發送。", 410),
            Create(20, "Mail", "Mail.SenderName", "寄件者名稱", "GTec Hub", "String", "系統郵件寄件者顯示名稱。", 420),
            Create(21, "Mail", "Mail.SenderEmail", "寄件者 Email", "no-reply@gtecsi.com.tw", "String", "系統郵件寄件者 Email。", 430),

            Create(22, "List", "List.DefaultPageSize", "預設每頁筆數", "20", "Int", "清單頁面預設每頁筆數。", 510),
            Create(23, "List", "List.MaxPageSize", "最大每頁筆數", "100", "Int", "清單頁面允許的最大每頁筆數。", 520),

            Create(24, "Project", "Project.ProjectNoLength", "專案編號長度", "6", "Int", "專案編號預設長度。", 610),
            Create(25, "Project", "Project.DefaultCurrencyCode", "專案預設幣別", "TWD", "String", "新增專案時的預設幣別。", 620),
            Create(26, "Project", "Project.AllowManualProjectNo", "允許手動輸入專案編號", "true", "Bool", "新增專案時是否允許手動輸入專案編號。", 630),
            Create(27, "Project", "Project.DeleteMode", "專案刪除模式", "SoftDelete", "String", "專案刪除策略。建議值：SoftDelete / HardDelete。", 640)
        };

        private static SystemSetting Create(int id, string group, string key, string name, string value, string valueType, string description, int sortOrder)
        {
            return new SystemSetting
            {
                Id = id,
                SettingGroup = group,
                SettingKey = key,
                SettingName = name,
                SettingValue = value,
                ValueType = valueType,
                Description = description,
                IsEncrypted = false,
                IsSystem = true,
                IsEditable = true,
                SortOrder = sortOrder,
                CreatedAt = SeedCreatedAt
            };
        }
    }
}
