using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GTec.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RefactorVendorMasterAndAddVendorContact_20260519 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Name",
                schema: "org",
                table: "Vendor",
                newName: "VendorName");

            migrationBuilder.AddColumn<string>(
                name: "Address",
                schema: "org",
                table: "Vendor",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BranchName",
                schema: "org",
                table: "Vendor",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                schema: "org",
                table: "Vendor",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fax",
                schema: "org",
                table: "Vendor",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PostalCode",
                schema: "org",
                table: "Vendor",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                schema: "org",
                table: "Vendor",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "TaxIdNumber",
                schema: "org",
                table: "Vendor",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VendorCode",
                schema: "org",
                table: "Vendor",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VendorNameEn",
                schema: "org",
                table: "Vendor",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Website",
                schema: "org",
                table: "Vendor",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "VendorContact",
                schema: "org",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    VendorId = table.Column<int>(type: "int", nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ContactNameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DepartmentName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    JobTitle = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RoleName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Mobile = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Fax = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    Remark = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VendorContact", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VendorContact_Vendor_VendorId",
                        column: x => x.VendorId,
                        principalSchema: "org",
                        principalTable: "Vendor",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql(@"
INSERT INTO [org].[VendorContact]
(
    [VendorId],
    [ContactName],
    [Phone],
    [Email],
    [IsPrimary],
    [IsActive],
    [SortOrder],
    [CreatedAt]
)
SELECT
    V.[Id],
    V.[ContactPerson],
    V.[Phone],
    V.[Email],
    CONVERT(bit, 1),
    CONVERT(bit, 1),
    0,
    SYSUTCDATETIME()
FROM [org].[Vendor] AS V
WHERE V.[ContactPerson] IS NOT NULL
  AND LTRIM(RTRIM(V.[ContactPerson])) <> '';
");

            migrationBuilder.DropColumn(
                name: "ContactPerson",
                schema: "org",
                table: "Vendor");

            migrationBuilder.CreateIndex(
                name: "IX_Vendor_TaxIdNumber",
                schema: "org",
                table: "Vendor",
                column: "TaxIdNumber");

            migrationBuilder.CreateIndex(
                name: "IX_Vendor_VendorCode",
                schema: "org",
                table: "Vendor",
                column: "VendorCode");

            migrationBuilder.CreateIndex(
                name: "IX_VendorContact_VendorId",
                schema: "org",
                table: "VendorContact",
                column: "VendorId");

            migrationBuilder.CreateIndex(
                name: "IX_VendorContact_VendorId_IsPrimary",
                schema: "org",
                table: "VendorContact",
                columns: new[] { "VendorId", "IsPrimary" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VendorContact",
                schema: "org");

            migrationBuilder.DropIndex(
                name: "IX_Vendor_TaxIdNumber",
                schema: "org",
                table: "Vendor");

            migrationBuilder.DropIndex(
                name: "IX_Vendor_VendorCode",
                schema: "org",
                table: "Vendor");

            migrationBuilder.AddColumn<string>(
                name: "ContactPerson",
                schema: "org",
                table: "Vendor",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.DropColumn(
                name: "Address",
                schema: "org",
                table: "Vendor");

            migrationBuilder.DropColumn(
                name: "BranchName",
                schema: "org",
                table: "Vendor");

            migrationBuilder.DropColumn(
                name: "Description",
                schema: "org",
                table: "Vendor");

            migrationBuilder.DropColumn(
                name: "Fax",
                schema: "org",
                table: "Vendor");

            migrationBuilder.DropColumn(
                name: "PostalCode",
                schema: "org",
                table: "Vendor");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                schema: "org",
                table: "Vendor");

            migrationBuilder.DropColumn(
                name: "TaxIdNumber",
                schema: "org",
                table: "Vendor");

            migrationBuilder.DropColumn(
                name: "VendorCode",
                schema: "org",
                table: "Vendor");

            migrationBuilder.DropColumn(
                name: "VendorNameEn",
                schema: "org",
                table: "Vendor");

            migrationBuilder.DropColumn(
                name: "Website",
                schema: "org",
                table: "Vendor");

            migrationBuilder.RenameColumn(
                name: "VendorName",
                schema: "org",
                table: "Vendor",
                newName: "Name");
        }
    }
}
