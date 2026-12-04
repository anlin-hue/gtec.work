using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GTec.Infrastructure.Migrations
{
    public partial class AddHomeQuickLink_20260520 : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "cfg");

            migrationBuilder.CreateTable(
                name: "HomeQuickLink",
                schema: "cfg",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LinkCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Subtitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DisplayArea = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "HOME_RIGHT"),
                    LinkType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "URL"),
                    Url = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    FileMasterId = table.Column<int>(type: "int", nullable: true),
                    IconClass = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, defaultValue: "ki-filled ki-document"),
                    IconToneClass = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "text-primary"),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OpenInNewTab = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HomeQuickLink", x => x.Id);
                    table.CheckConstraint("CK_HomeQuickLink_LinkCode_NotEmpty", "LEN(LTRIM(RTRIM([LinkCode]))) > 0");
                    table.CheckConstraint("CK_HomeQuickLink_LinkType", "[LinkType] IN (N'URL', N'FILE')");
                    table.CheckConstraint("CK_HomeQuickLink_SortOrder_Range", "[SortOrder] >= 0 AND [SortOrder] <= 9999");
                    table.CheckConstraint("CK_HomeQuickLink_Title_NotEmpty", "LEN(LTRIM(RTRIM([Title]))) > 0");
                    table.ForeignKey(
                        name: "FK_HomeQuickLink_FileMaster_FileMasterId",
                        column: x => x.FileMasterId,
                        principalSchema: "doc",
                        principalTable: "FileMaster",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.InsertData(
                schema: "cfg",
                table: "HomeQuickLink",
                columns: new[] { "Id", "LinkCode", "Title", "Subtitle", "DisplayArea", "LinkType", "Url", "FileMasterId", "IconClass", "IconToneClass", "Description", "OpenInNewTab", "SortOrder", "IsActive", "CreatedAt", "UpdatedAt", "UpdatedById" },
                values: new object[,]
                {
                    { 1, "COMPANY_PROFILE", "公司簡介", "發布日期：2026/05/15", "HOME_RIGHT", "FILE", null, null, "ki-filled ki-document", "text-primary", "首頁右側快速下載：公司簡介。", false, 10, true, new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc), null, null },
                    { 2, "COMPANY_LOGO", "公司 Logo", "發布日期：2026/05/15", "HOME_RIGHT", "FILE", null, null, "ki-filled ki-picture", "text-gray-700", "首頁右側快速下載：公司 Logo。", false, 20, true, new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc), null, null },
                    { 3, "ORG_CHART", "組織表", "發布日期：2026/05/15", "HOME_RIGHT", "FILE", null, null, "ki-filled ki-people", "text-success", "首頁右側快速下載：組織表。", false, 30, true, new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc), null, null },
                    { 4, "PROJECT_PORTFOLIO", "工程實績", "發布日期：2026/05/16", "HOME_RIGHT", "FILE", null, null, "ki-filled ki-abstract-26", "text-info", "首頁右側快速下載：工程實績。", false, 40, true, new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc), null, null },
                    { 5, "PROFESSIONAL_LICENSE", "專業證照", "發布日期：2026/05/16", "HOME_RIGHT", "FILE", null, null, "ki-filled ki-award", "text-warning", "首頁右側快速下載：專業證照。", false, 50, true, new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc), null, null },
                    { 6, "PROJECT_MANAGEMENT", "專案管理", "Projects", "HOME_RIGHT", "URL", "/Project/Projects/Index", null, "ki-filled ki-briefcase", "text-primary", "首頁右側快速連結：專案管理。", false, 60, true, new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc), null, null },
                    { 7, "TESTING", "功能測試", "Testing", "HOME_RIGHT", "URL", "/test", null, "ki-filled ki-flask", "text-warning", "首頁右側快速連結：功能測試。", false, 70, true, new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc), null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_HomeQuickLink_DisplayArea_IsActive_SortOrder",
                schema: "cfg",
                table: "HomeQuickLink",
                columns: new[] { "DisplayArea", "IsActive", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_HomeQuickLink_FileMasterId",
                schema: "cfg",
                table: "HomeQuickLink",
                column: "FileMasterId");

            migrationBuilder.CreateIndex(
                name: "IX_HomeQuickLink_LinkCode",
                schema: "cfg",
                table: "HomeQuickLink",
                column: "LinkCode",
                unique: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HomeQuickLink",
                schema: "cfg");
        }
    }
}
