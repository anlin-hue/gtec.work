using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GTec.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UpdateModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProjectStatus",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "ProjectType",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "RecognitionMethod",
                schema: "prj",
                table: "Project");

            migrationBuilder.EnsureSchema(
                name: "cmn");

            migrationBuilder.AddColumn<long>(
                name: "ProjectStatusID",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ProjectTypeID",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "RecognitionMethodID",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CodeList",
                schema: "cmn",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CodeType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    LastModifiedBy = table.Column<long>(type: "bigint", nullable: true),
                    LastModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CodeList", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Project_OriginalCurrencyID",
                schema: "prj",
                table: "Project",
                column: "OriginalCurrencyID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_ProjectStatusID",
                schema: "prj",
                table: "Project",
                column: "ProjectStatusID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_ProjectTypeID",
                schema: "prj",
                table: "Project",
                column: "ProjectTypeID");

            migrationBuilder.CreateIndex(
                name: "IX_Project_RecognitionMethodID",
                schema: "prj",
                table: "Project",
                column: "RecognitionMethodID");

            migrationBuilder.CreateIndex(
                name: "IX_CodeList_CodeType_Code",
                schema: "cmn",
                table: "CodeList",
                columns: new[] { "CodeType", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CodeList_CodeType_Name",
                schema: "cmn",
                table: "CodeList",
                columns: new[] { "CodeType", "Name" });

            migrationBuilder.AddForeignKey(
                name: "FK_Project_CodeList_OriginalCurrencyID",
                schema: "prj",
                table: "Project",
                column: "OriginalCurrencyID",
                principalSchema: "cmn",
                principalTable: "CodeList",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Project_CodeList_ProjectStatusID",
                schema: "prj",
                table: "Project",
                column: "ProjectStatusID",
                principalSchema: "cmn",
                principalTable: "CodeList",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Project_CodeList_ProjectTypeID",
                schema: "prj",
                table: "Project",
                column: "ProjectTypeID",
                principalSchema: "cmn",
                principalTable: "CodeList",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Project_CodeList_RecognitionMethodID",
                schema: "prj",
                table: "Project",
                column: "RecognitionMethodID",
                principalSchema: "cmn",
                principalTable: "CodeList",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Project_CodeList_OriginalCurrencyID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_CodeList_ProjectStatusID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_CodeList_ProjectTypeID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropForeignKey(
                name: "FK_Project_CodeList_RecognitionMethodID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropTable(
                name: "CodeList",
                schema: "cmn");

            migrationBuilder.DropIndex(
                name: "IX_Project_OriginalCurrencyID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_ProjectStatusID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_ProjectTypeID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropIndex(
                name: "IX_Project_RecognitionMethodID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "ProjectStatusID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "ProjectTypeID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "RecognitionMethodID",
                schema: "prj",
                table: "Project");

            migrationBuilder.AddColumn<string>(
                name: "ProjectStatus",
                schema: "prj",
                table: "Project",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "規劃中");

            migrationBuilder.AddColumn<string>(
                name: "ProjectType",
                schema: "prj",
                table: "Project",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecognitionMethod",
                schema: "prj",
                table: "Project",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
        }
    }
}
