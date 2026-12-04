using GTec.Domain.Authorization;
using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class PermissionConfiguration : IEntityTypeConfiguration<Permission>
    {
        public void Configure(EntityTypeBuilder<Permission> builder)
        {
            builder.ToTable("Permission", "auth", tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_Permission_ModuleCode_NotEmpty", "LEN(LTRIM(RTRIM([ModuleCode]))) > 0");
                tableBuilder.HasCheckConstraint("CK_Permission_PermissionCode_NotEmpty", "LEN(LTRIM(RTRIM([PermissionCode]))) > 0");
                tableBuilder.HasCheckConstraint("CK_Permission_SortOrder_Range", "[SortOrder] >= 0 AND [SortOrder] <= 9999");
            });

            builder.HasKey(x => x.Id);

            builder.Property(x => x.ModuleCode)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.PermissionCode)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.PermissionName)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.Description)
                .HasMaxLength(500);

            builder.Property(x => x.SortOrder)
                .HasDefaultValue(0);

            builder.Property(x => x.IsSystemPermission)
                .HasDefaultValue(false);

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => x.PermissionCode)
                .IsUnique();

            builder.HasIndex(x => new { x.ModuleCode, x.SortOrder, x.PermissionCode });

            builder.HasData(DefaultPermissions.Items);
        }
    }

    internal static class DefaultPermissions
    {
        private static readonly DateTime SeedCreatedAt = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private static readonly Permission[] BaseItems = new[]
        {
            Create(1, "Admin", "Admin.Users.View", "檢視使用者", "檢視使用者清單與明細。", 10),
            Create(2, "Admin", "Admin.Users.Create", "新增使用者", "建立 ASP.NET Identity 使用者。", 20),
            Create(3, "Admin", "Admin.Users.Edit", "編輯使用者", "修改使用者資料、狀態與角色。", 30),
            Create(4, "Admin", "Admin.Users.Delete", "刪除使用者", "刪除或停用使用者帳號。", 40),

            Create(5, "Admin", "Admin.Roles.View", "檢視角色", "檢視角色清單與明細。", 110),
            Create(6, "Admin", "Admin.Roles.Create", "新增角色", "建立 ASP.NET Identity 角色。", 120),
            Create(7, "Admin", "Admin.Roles.Edit", "編輯角色", "修改角色名稱與基本資料。", 130),
            Create(8, "Admin", "Admin.Roles.Delete", "刪除角色", "刪除未被使用者指派的角色。", 140),
            Create(9, "Admin", "Admin.Roles.AssignPermissions", "指派角色權限", "設定角色可使用的功能權限。", 150),

            Create(10, "Admin", "Admin.Permissions.View", "檢視權限", "檢視系統權限主檔。", 210),
            Create(11, "Admin", "Admin.Permissions.Create", "新增權限", "新增系統權限項目。", 220),
            Create(12, "Admin", "Admin.Permissions.Edit", "編輯權限", "修改權限名稱、模組與啟用狀態。", 230),
            Create(13, "Admin", "Admin.Permissions.Delete", "刪除權限", "刪除非系統預設且未被角色使用的權限。", 240),

            Create(14, "Masters", "Masters.Companies.View", "檢視公司主檔", "檢視公司主檔資料。", 310),
            Create(15, "Masters", "Masters.Companies.Create", "新增公司主檔", "新增公司資料。", 320),
            Create(16, "Masters", "Masters.Companies.Edit", "編輯公司主檔", "修改公司資料。", 330),
            Create(17, "Masters", "Masters.Companies.Delete", "刪除公司主檔", "刪除或停用公司資料。", 340),

            Create(18, "Masters", "Masters.Departments.View", "檢視部門主檔", "檢視部門主檔資料。", 410),
            Create(19, "Masters", "Masters.Departments.Create", "新增部門主檔", "新增部門資料。", 420),
            Create(20, "Masters", "Masters.Departments.Edit", "編輯部門主檔", "修改部門資料。", 430),
            Create(21, "Masters", "Masters.Departments.Delete", "刪除部門主檔", "刪除或停用部門資料。", 440),

            Create(22, "Masters", "Masters.Employees.View", "檢視員工主檔", "檢視員工主檔資料。", 510),
            Create(23, "Masters", "Masters.Employees.Create", "新增員工主檔", "新增員工資料。", 520),
            Create(24, "Masters", "Masters.Employees.Edit", "編輯員工主檔", "修改員工資料。", 530),
            Create(25, "Masters", "Masters.Employees.Delete", "刪除員工主檔", "刪除或停用員工資料。", 540),

            Create(26, "Masters", "Masters.Vendors.View", "檢視廠商主檔", "檢視廠商主檔資料。", 610),
            Create(27, "Masters", "Masters.Vendors.Create", "新增廠商主檔", "新增廠商資料。", 620),
            Create(28, "Masters", "Masters.Vendors.Edit", "編輯廠商主檔", "修改廠商資料。", 630),
            Create(29, "Masters", "Masters.Vendors.Delete", "刪除廠商主檔", "刪除或停用廠商資料。", 640),

            Create(30, "Masters", "Masters.CodeLists.View", "檢視代碼清單", "檢視代碼清單資料。", 710),
            Create(31, "Masters", "Masters.CodeLists.Create", "新增代碼清單", "新增代碼清單資料。", 720),
            Create(32, "Masters", "Masters.CodeLists.Edit", "編輯代碼清單", "修改代碼清單資料。", 730),
            Create(33, "Masters", "Masters.CodeLists.Delete", "刪除代碼清單", "刪除或停用代碼清單資料。", 740),

            Create(34, "Masters", "Masters.Currencies.View", "檢視幣別主檔", "檢視幣別主檔資料。", 810),
            Create(35, "Masters", "Masters.Currencies.Create", "新增幣別主檔", "新增幣別資料。", 820),
            Create(36, "Masters", "Masters.Currencies.Edit", "編輯幣別主檔", "修改幣別資料。", 830),
            Create(37, "Masters", "Masters.Currencies.Delete", "刪除幣別主檔", "刪除或停用幣別資料。", 840),

            Create(38, "Project", "Project.Projects.View", "檢視專案清單", "檢視專案清單與清單搜尋。", 910),
            Create(39, "Project", "Project.Projects.Create", "新增專案", "新增專案資料。", 920),
            Create(40, "Project", "Project.Projects.Edit", "編輯專案基本資料", "修改既有專案的基本資料與核心人員欄位。", 930),
            Create(41, "Project", "Project.Projects.Delete", "刪除專案", "刪除或停用專案資料。", 940),

            Create(42, "Procurement", "Procurement.PurchaseRequests.View", "檢視請購單", "檢視請購單清單與明細。", 1010),
            Create(43, "Procurement", "Procurement.PurchaseRequests.Create", "新增請購單", "新增請購單資料。", 1020),
            Create(44, "Procurement", "Procurement.PurchaseRequests.Edit", "編輯請購單", "修改請購單資料。", 1030),
            Create(45, "Procurement", "Procurement.PurchaseRequests.Delete", "刪除請購單", "刪除或停用請購單資料。", 1040),
            Create(46, "Procurement", "Procurement.PurchaseRequests.Approve", "核准請購單", "核准請購單流程。", 1050),
            Create(47, "Procurement", "Procurement.PurchaseRequests.Reject", "駁回請購單", "駁回請購單流程。", 1060),
            Create(48, "Procurement", "Procurement.PurchaseRequests.Cancel", "取消請購單", "取消請購單流程。", 1070),
            Create(172, "Procurement", "Procurement.PurchaseRequests.Scope.SubmittedAll", "檢視所有已送出請購單", "可檢視所有使用者已正式送出的請購紀錄，但不可檢視其他使用者尚未送出的草稿。", 1080),
            Create(173, "Procurement", "Procurement.PurchaseRequests.PaperApproval.Confirm", "確認紙本簽核完成", "確認紙本已完成核准並將請購單送交採購辦理。", 1090),
            Create(174, "Procurement", "Procurement.PurchaseRequests.PaperApproval.Return", "紙本簽核退回申請人", "將紙本簽核中的請購單退回申請人修改。", 1100),
            Create(175, "Procurement", "Procurement.PurchaseRequests.Process", "執行採購作業", "接手紙本簽核完成的請購單並啟動後續採購作業。", 1110),
            Create(176, "Procurement", "Procurement.Cases.View", "檢視採購案件", "檢視已接手的採購案件清單、明細、請購品項與流程進度。", 1120),
            Create(177, "Procurement", "Procurement.Cases.Process", "辦理採購案件", "辦理本人承接的採購案件；系統管理員保留全域處理權。", 1130),
            Create(178, "Procurement", "Procurement.Cases.ConvertToProjectContract", "採購案件轉下包合約", "將專案採購案件轉為專案下包合約；採購或具合約管理權限之角色可依後續流程辦理。", 1140),

            Create(49, "Project", "Project.Projects.Details", "檢視專案內容", "檢視專案總覽、明細與各專案子功能。", 915),
            Create(50, "Project", "Project.Contracts.View", "檢視合約維護", "檢視專案合約與合約相關功能。", 960),
            Create(51, "GeneralAssets", "GeneralAssets.Assets.View", "檢視資產管理", "檢視電腦資產、總務資產、盤點與資產相關功能。", 1110),
            Create(52, "Iso", "Iso.Documents.View", "檢視 ISO 標準維護", "檢視 ISO 標準文件與版本相關功能。", 1210),
            Create(53, "Iso", "Iso.RecordDocuments.View", "檢視 ISO 紀錄維護", "檢視 ISO 紀錄文件與版本、權限相關功能。", 1220),

            Create(54, "Documents", "Documents.Documents.View", "檢視公司文件", "檢視公司文件清單與明細。", 1310),
            Create(55, "Documents", "Documents.Documents.Download", "下載公司文件", "下載公司文件目前版本與可下載版本。", 1320),
            Create(56, "Documents", "Documents.Documents.Create", "新增公司文件", "新增公司文件。", 1330),
            Create(57, "Documents", "Documents.Documents.Edit", "編輯公司文件", "修改公司文件。", 1340),
            Create(58, "Documents", "Documents.Documents.Delete", "封存公司文件", "封存或停用公司文件。", 1350),
            Create(59, "Documents", "Documents.Categories.View", "檢視文件分類維護", "檢視公司文件分類清單與明細。", 1360),
            Create(60, "Documents", "Documents.Categories.Create", "新增文件分類", "新增公司文件分類。", 1370),
            Create(61, "Documents", "Documents.Categories.Edit", "編輯文件分類", "修改公司文件分類。", 1380),
            Create(62, "Documents", "Documents.Categories.Delete", "停用文件分類", "停用公司文件分類。", 1390),
            Create(63, "Documents", "Documents.Versions.View", "檢視公司文件版本", "檢視公司文件版本清單與明細。", 1400),
            Create(64, "Documents", "Documents.Versions.Create", "新增公司文件版本", "新增公司文件版本與上傳檔案。", 1410),
            Create(65, "Documents", "Documents.Versions.Edit", "編輯公司文件版本", "修改公司文件版本與設定目前版本。", 1420),
            Create(66, "Documents", "Documents.Versions.Delete", "停用公司文件版本", "停用公司文件版本。", 1430),

            Create(67, "Portal", "Portal.HomeAnnouncements.View", "檢視首頁公告管理", "檢視首頁公告管理清單。", 1510),
            Create(68, "Portal", "Portal.HomeAnnouncements.Create", "新增首頁公告", "新增首頁公告。", 1520),
            Create(69, "Portal", "Portal.HomeAnnouncements.Edit", "編輯首頁公告", "修改首頁公告。", 1530),
            Create(70, "Portal", "Portal.HomeAnnouncements.Delete", "停用首頁公告", "停用首頁公告。", 1540),
            Create(71, "Portal", "Portal.HomeQuickLinks.View", "檢視資源下載管理", "檢視資源下載管理清單與明細。", 1550),
            Create(72, "Portal", "Portal.HomeQuickLinks.Create", "新增資源下載", "新增首頁資源下載。", 1560),
            Create(73, "Portal", "Portal.HomeQuickLinks.Edit", "編輯資源下載", "修改首頁資源下載。", 1570),
            Create(74, "Portal", "Portal.HomeQuickLinks.Delete", "停用資源下載", "停用首頁資源下載。", 1580),

            Create(75, "Iso", "Iso.Library.View", "檢視 ISO 文件與表單", "檢視已發布的 ISO 文件、標準表單與文件總覽。", 1230),
            Create(76, "Iso", "Iso.Library.Download", "下載 ISO 文件與表單", "下載可用的 ISO 文件與標準表單。", 1240),

            Create(77, "Admin", "Admin.SystemSettings.View", "檢視系統參數", "檢視系統參數管理清單與明細。", 250),
            Create(78, "Admin", "Admin.SystemSettings.Edit", "編輯系統參數", "修改允許編輯的系統參數。", 260),

            Create(101, "Product", "Product.Products.View", "檢視品項主檔", "檢視品項清單與明細。", 2010),
            Create(102, "Product", "Product.Products.Create", "新增品項主檔", "新增品項與預設 SKU。", 2020),
            Create(103, "Product", "Product.Products.Edit", "編輯品項主檔", "修改品項、內部設定與商城設定。", 2030),
            Create(104, "Product", "Product.Products.Disable", "啟停品項主檔", "啟用或停用品項與預設 SKU。", 2040),
            Create(105, "Product", "Product.Types.Manage", "管理品項類型", "維護品項類型主檔。", 2050),
            Create(106, "Product", "Product.Categories.Manage", "管理品項分類", "維護階層品項分類。", 2060),
            Create(107, "Product", "Product.Brands.Manage", "管理品項品牌", "維護品項品牌主檔。", 2070)
        };

        public static readonly Permission[] Items = BaseItems
            .Concat(ProjectPermissionCatalog.NewPermissions.Select(x => Create(
                x.Id,
                x.ModuleCode,
                x.PermissionCode,
                x.PermissionName,
                x.Description,
                x.SortOrder)))
            .ToArray();

        private static Permission Create(int id, string moduleCode, string permissionCode, string permissionName, string description, int sortOrder)
        {
            return new Permission
            {
                Id = id,
                ModuleCode = moduleCode,
                PermissionCode = permissionCode,
                PermissionName = permissionName,
                Description = description,
                SortOrder = sortOrder,
                IsSystemPermission = true,
                IsActive = true,
                CreatedAt = SeedCreatedAt
            };
        }
    }
}
