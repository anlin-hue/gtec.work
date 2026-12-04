using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GTec.Infrastructure.Migrations
{
    public partial class AddPermissionAndRolePermission_20260520 : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "auth");

            migrationBuilder.CreateTable(
                name: "Permission",
                schema: "auth",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ModuleCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PermissionCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PermissionName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsSystemPermission = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permission", x => x.Id);
                    table.CheckConstraint("CK_Permission_ModuleCode_NotEmpty", "LEN(LTRIM(RTRIM([ModuleCode]))) > 0");
                    table.CheckConstraint("CK_Permission_PermissionCode_NotEmpty", "LEN(LTRIM(RTRIM([PermissionCode]))) > 0");
                    table.CheckConstraint("CK_Permission_SortOrder_Range", "[SortOrder] >= 0 AND [SortOrder] <= 9999");
                });

            migrationBuilder.CreateTable(
                name: "RolePermission",
                schema: "auth",
                columns: table => new
                {
                    RoleId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PermissionId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermission", x => new { x.RoleId, x.PermissionId });
                    table.ForeignKey(
                        name: "FK_RolePermission_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RolePermission_Permission_PermissionId",
                        column: x => x.PermissionId,
                        principalSchema: "auth",
                        principalTable: "Permission",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "auth",
                table: "Permission",
                columns: new[] { "Id", "ModuleCode", "PermissionCode", "PermissionName", "Description", "SortOrder", "IsSystemPermission", "IsActive", "CreatedAt", "UpdatedAt" },
                values: new object[,]
                {
                { 1, "Admin", "Admin.Users.View", "檢視使用者", "檢視使用者清單與明細。", 10, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 2, "Admin", "Admin.Users.Create", "新增使用者", "建立 ASP.NET Identity 使用者。", 20, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 3, "Admin", "Admin.Users.Edit", "編輯使用者", "修改使用者資料、狀態與角色。", 30, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 4, "Admin", "Admin.Users.Delete", "刪除使用者", "刪除或停用使用者帳號。", 40, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 5, "Admin", "Admin.Roles.View", "檢視角色", "檢視角色清單與明細。", 110, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 6, "Admin", "Admin.Roles.Create", "新增角色", "建立 ASP.NET Identity 角色。", 120, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 7, "Admin", "Admin.Roles.Edit", "編輯角色", "修改角色名稱與基本資料。", 130, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 8, "Admin", "Admin.Roles.Delete", "刪除角色", "刪除未被使用者指派的角色。", 140, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 9, "Admin", "Admin.Roles.AssignPermissions", "指派角色權限", "設定角色可使用的功能權限。", 150, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 10, "Admin", "Admin.Permissions.View", "檢視權限", "檢視系統權限主檔。", 210, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 11, "Admin", "Admin.Permissions.Create", "新增權限", "新增系統權限項目。", 220, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 12, "Admin", "Admin.Permissions.Edit", "編輯權限", "修改權限名稱、模組與啟用狀態。", 230, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 13, "Admin", "Admin.Permissions.Delete", "刪除權限", "刪除非系統預設且未被角色使用的權限。", 240, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 14, "Masters", "Masters.Companies.View", "檢視公司主檔", "檢視公司主檔資料。", 310, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 15, "Masters", "Masters.Companies.Create", "新增公司主檔", "新增公司資料。", 320, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 16, "Masters", "Masters.Companies.Edit", "編輯公司主檔", "修改公司資料。", 330, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 17, "Masters", "Masters.Companies.Delete", "刪除公司主檔", "刪除或停用公司資料。", 340, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 18, "Masters", "Masters.Departments.View", "檢視部門主檔", "檢視部門主檔資料。", 410, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 19, "Masters", "Masters.Departments.Create", "新增部門主檔", "新增部門資料。", 420, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 20, "Masters", "Masters.Departments.Edit", "編輯部門主檔", "修改部門資料。", 430, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 21, "Masters", "Masters.Departments.Delete", "刪除部門主檔", "刪除或停用部門資料。", 440, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 22, "Masters", "Masters.Employees.View", "檢視員工主檔", "檢視員工主檔資料。", 510, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 23, "Masters", "Masters.Employees.Create", "新增員工主檔", "新增員工資料。", 520, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 24, "Masters", "Masters.Employees.Edit", "編輯員工主檔", "修改員工資料。", 530, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 25, "Masters", "Masters.Employees.Delete", "刪除員工主檔", "刪除或停用員工資料。", 540, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 26, "Masters", "Masters.Vendors.View", "檢視廠商主檔", "檢視廠商主檔資料。", 610, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 27, "Masters", "Masters.Vendors.Create", "新增廠商主檔", "新增廠商資料。", 620, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 28, "Masters", "Masters.Vendors.Edit", "編輯廠商主檔", "修改廠商資料。", 630, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 29, "Masters", "Masters.Vendors.Delete", "刪除廠商主檔", "刪除或停用廠商資料。", 640, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 30, "Masters", "Masters.CodeLists.View", "檢視代碼清單", "檢視代碼清單資料。", 710, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 31, "Masters", "Masters.CodeLists.Create", "新增代碼清單", "新增代碼清單資料。", 720, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 32, "Masters", "Masters.CodeLists.Edit", "編輯代碼清單", "修改代碼清單資料。", 730, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 33, "Masters", "Masters.CodeLists.Delete", "刪除代碼清單", "刪除或停用代碼清單資料。", 740, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 34, "Masters", "Masters.Currencies.View", "檢視幣別主檔", "檢視幣別主檔資料。", 810, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 35, "Masters", "Masters.Currencies.Create", "新增幣別主檔", "新增幣別資料。", 820, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 36, "Masters", "Masters.Currencies.Edit", "編輯幣別主檔", "修改幣別資料。", 830, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 37, "Masters", "Masters.Currencies.Delete", "刪除幣別主檔", "刪除或停用幣別資料。", 840, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 38, "Project", "Project.Projects.View", "檢視專案", "檢視專案清單與明細。", 910, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 39, "Project", "Project.Projects.Create", "新增專案", "新增專案資料。", 920, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 40, "Project", "Project.Projects.Edit", "編輯專案", "修改專案資料。", 930, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 41, "Project", "Project.Projects.Delete", "刪除專案", "刪除或停用專案資料。", 940, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 42, "Procurement", "Procurement.PurchaseRequests.View", "檢視請購單", "檢視請購單清單與明細。", 1010, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 43, "Procurement", "Procurement.PurchaseRequests.Create", "新增請購單", "新增請購單資料。", 1020, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 44, "Procurement", "Procurement.PurchaseRequests.Edit", "編輯請購單", "修改請購單資料。", 1030, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 45, "Procurement", "Procurement.PurchaseRequests.Delete", "刪除請購單", "刪除或停用請購單資料。", 1040, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 46, "Procurement", "Procurement.PurchaseRequests.Approve", "核准請購單", "核准請購單流程。", 1050, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 47, "Procurement", "Procurement.PurchaseRequests.Reject", "駁回請購單", "駁回請購單流程。", 1060, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null },
                { 48, "Procurement", "Procurement.PurchaseRequests.Cancel", "取消請購單", "取消請購單流程。", 1070, true, true, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Permission_ModuleCode_SortOrder_PermissionCode",
                schema: "auth",
                table: "Permission",
                columns: new[] { "ModuleCode", "SortOrder", "PermissionCode" });

            migrationBuilder.CreateIndex(
                name: "IX_Permission_PermissionCode",
                schema: "auth",
                table: "Permission",
                column: "PermissionCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RolePermission_CreatedById",
                schema: "auth",
                table: "RolePermission",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_RolePermission_PermissionId",
                schema: "auth",
                table: "RolePermission",
                column: "PermissionId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RolePermission",
                schema: "auth");

            migrationBuilder.DropTable(
                name: "Permission",
                schema: "auth");
        }
    }
}
