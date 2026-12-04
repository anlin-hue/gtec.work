using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GTec.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddVendorCategory_20260520 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM [cmn].[CodeList] WHERE [CodeType] = N'VENDOR_CATEGORY' AND [Code] = N'SUPPLIER')
BEGIN
    INSERT INTO [cmn].[CodeList] ([CodeType], [CodeGroup], [Code], [Name], [Description], [SortOrder], [IsActive], [CreatedDate])
    VALUES (N'VENDOR_CATEGORY', NULL, N'SUPPLIER', N'材料供應商', N'提供材料、設備、耗材之廠商', 10, 1, SYSUTCDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM [cmn].[CodeList] WHERE [CodeType] = N'VENDOR_CATEGORY' AND [Code] = N'SUBCONTRACTOR')
BEGIN
    INSERT INTO [cmn].[CodeList] ([CodeType], [CodeGroup], [Code], [Name], [Description], [SortOrder], [IsActive], [CreatedDate])
    VALUES (N'VENDOR_CATEGORY', NULL, N'SUBCONTRACTOR', N'施工廠商', N'承攬現場施工或分包工程之廠商', 20, 1, SYSUTCDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM [cmn].[CodeList] WHERE [CodeType] = N'VENDOR_CATEGORY' AND [Code] = N'CONSULTANT')
BEGIN
    INSERT INTO [cmn].[CodeList] ([CodeType], [CodeGroup], [Code], [Name], [Description], [SortOrder], [IsActive], [CreatedDate])
    VALUES (N'VENDOR_CATEGORY', NULL, N'CONSULTANT', N'顧問廠商', N'設計、監造、技術顧問等服務廠商', 30, 1, SYSUTCDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM [cmn].[CodeList] WHERE [CodeType] = N'VENDOR_CATEGORY' AND [Code] = N'MANUFACTURER')
BEGIN
    INSERT INTO [cmn].[CodeList] ([CodeType], [CodeGroup], [Code], [Name], [Description], [SortOrder], [IsActive], [CreatedDate])
    VALUES (N'VENDOR_CATEGORY', NULL, N'MANUFACTURER', N'製造商', N'原廠或製造來源廠商', 40, 1, SYSUTCDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM [cmn].[CodeList] WHERE [CodeType] = N'VENDOR_CATEGORY' AND [Code] = N'AGENT')
BEGIN
    INSERT INTO [cmn].[CodeList] ([CodeType], [CodeGroup], [Code], [Name], [Description], [SortOrder], [IsActive], [CreatedDate])
    VALUES (N'VENDOR_CATEGORY', NULL, N'AGENT', N'代理商', N'代理銷售或授權經銷廠商', 50, 1, SYSUTCDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM [cmn].[CodeList] WHERE [CodeType] = N'VENDOR_CATEGORY' AND [Code] = N'SERVICE')
BEGIN
    INSERT INTO [cmn].[CodeList] ([CodeType], [CodeGroup], [Code], [Name], [Description], [SortOrder], [IsActive], [CreatedDate])
    VALUES (N'VENDOR_CATEGORY', NULL, N'SERVICE', N'服務廠商', N'維修、保養、檢測、勞務服務廠商', 60, 1, SYSUTCDATETIME());
END;

IF NOT EXISTS (SELECT 1 FROM [cmn].[CodeList] WHERE [CodeType] = N'VENDOR_CATEGORY' AND [Code] = N'OTHER')
BEGIN
    INSERT INTO [cmn].[CodeList] ([CodeType], [CodeGroup], [Code], [Name], [Description], [SortOrder], [IsActive], [CreatedDate])
    VALUES (N'VENDOR_CATEGORY', NULL, N'OTHER', N'其他', N'其他類型廠商', 99, 1, SYSUTCDATETIME());
END;
");

            migrationBuilder.CreateTable(
                name: "VendorCategory",
                schema: "org",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    VendorId = table.Column<int>(type: "int", nullable: false),
                    CategoryCodeId = table.Column<long>(type: "bigint", nullable: false),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Remark = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VendorCategory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VendorCategory_CodeList_CategoryCodeId",
                        column: x => x.CategoryCodeId,
                        principalSchema: "cmn",
                        principalTable: "CodeList",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_VendorCategory_Vendor_VendorId",
                        column: x => x.VendorId,
                        principalSchema: "org",
                        principalTable: "Vendor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VendorCategory_CategoryCodeId",
                schema: "org",
                table: "VendorCategory",
                column: "CategoryCodeId");

            migrationBuilder.CreateIndex(
                name: "IX_VendorCategory_VendorId",
                schema: "org",
                table: "VendorCategory",
                column: "VendorId");

            migrationBuilder.CreateIndex(
                name: "IX_VendorCategory_VendorId_IsPrimary",
                schema: "org",
                table: "VendorCategory",
                columns: new[] { "VendorId", "IsPrimary" });

            migrationBuilder.CreateIndex(
                name: "UX_VendorCategory_VendorId_CategoryCodeId",
                schema: "org",
                table: "VendorCategory",
                columns: new[] { "VendorId", "CategoryCodeId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VendorCategory",
                schema: "org");

            migrationBuilder.Sql(@"
DELETE FROM [cmn].[CodeList]
WHERE [CodeType] = N'VENDOR_CATEGORY'
  AND [Code] IN (N'SUPPLIER', N'SUBCONTRACTOR', N'CONSULTANT', N'MANUFACTURER', N'AGENT', N'SERVICE', N'OTHER');
");
        }
    }
}
