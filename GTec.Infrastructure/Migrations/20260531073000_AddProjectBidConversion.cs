using System;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GTec.Infrastructure.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260531073000_AddProjectBidConversion")]
    public partial class AddProjectBidConversion : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "prj");

            migrationBuilder.CreateTable(
                name: "ProjectBidConversion",
                schema: "prj",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BidProjectId = table.Column<int>(type: "int", nullable: false),
                    FormalProjectId = table.Column<int>(type: "int", nullable: false),
                    BidProjectNo = table.Column<string>(type: "nvarchar(6)", nullable: false),
                    FormalProjectNo = table.Column<string>(type: "nvarchar(6)", nullable: false),
                    ConvertedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ConvertedById = table.Column<long>(type: "bigint", nullable: true),
                    ConversionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedById = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedById = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectBidConversion", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProjectBidConversion_Project_BidProjectId",
                        column: x => x.BidProjectId,
                        principalSchema: "prj",
                        principalTable: "Project",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectBidConversion_Project_FormalProjectId",
                        column: x => x.FormalProjectId,
                        principalSchema: "prj",
                        principalTable: "Project",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBidConversion_BidProjectId",
                schema: "prj",
                table: "ProjectBidConversion",
                column: "BidProjectId",
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBidConversion_FormalProjectId",
                schema: "prj",
                table: "ProjectBidConversion",
                column: "FormalProjectId",
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectBidConversion_BidProjectNo_FormalProjectNo",
                schema: "prj",
                table: "ProjectBidConversion",
                columns: new[] { "BidProjectNo", "FormalProjectNo" });

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[cmn].[CodeList]', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM [cmn].[CodeList]
        WHERE [CodeType] = N'PROJECT_STAGE'
          AND [Code] = N'CONVERTED'
    )
    BEGIN
        INSERT INTO [cmn].[CodeList]
            ([CodeType], [CodeGroup], [Code], [Name], [Description], [SortOrder], [IsActive], [CreatedDate])
        VALUES
            (N'PROJECT_STAGE', N'PROJECT', N'CONVERTED', N'已轉正式', N'備標專案已建立正式專案，原備標資料保留。', 45, 1, SYSUTCDATETIME());
    END
END
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProjectBidConversion",
                schema: "prj");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[cmn].[CodeList]', N'U') IS NOT NULL
BEGIN
    DELETE FROM [cmn].[CodeList]
    WHERE [CodeType] = N'PROJECT_STAGE'
      AND [Code] = N'CONVERTED'
      AND [Name] = N'已轉正式';
END
");
        }
    }
}
