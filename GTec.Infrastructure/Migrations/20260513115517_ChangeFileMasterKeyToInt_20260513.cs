using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GTec.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ChangeFileMasterKeyToInt_20260513 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FileDownloadLog",
                schema: "doc");

            migrationBuilder.DropTable(
                name: "FileMaster",
                schema: "doc");

            migrationBuilder.EnsureSchema(
                name: "doc");

            migrationBuilder.CreateTable(
                name: "FileMaster",
                schema: "doc",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ModuleCode = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    ReferenceType = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    ReferenceId = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    FileCategory = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(255)", nullable: false),
                    StoredFileName = table.Column<string>(type: "nvarchar(255)", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(255)", nullable: true),
                    FileExtension = table.Column<string>(type: "nvarchar(20)", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(150)", nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    BucketName = table.Column<string>(type: "nvarchar(255)", nullable: false),
                    ObjectName = table.Column<string>(type: "nvarchar(1024)", nullable: false),
                    Checksum = table.Column<string>(type: "nvarchar(128)", nullable: true),
                    VersionNo = table.Column<string>(type: "nvarchar(50)", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsDownloadable = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DownloadCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CreatedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileMaster", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FileDownloadLog",
                schema: "doc",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FileMasterId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    DownloadedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    IpAddress = table.Column<string>(type: "nvarchar(64)", nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(512)", nullable: true),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    FailureReason = table.Column<string>(type: "nvarchar(1000)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileDownloadLog", x => x.Id);

                    table.ForeignKey(
                        name: "FK_FileDownloadLog_FileMaster_FileMasterId",
                        column: x => x.FileMasterId,
                        principalSchema: "doc",
                        principalTable: "FileMaster",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FileDownloadLog_DownloadedAt",
                schema: "doc",
                table: "FileDownloadLog",
                column: "DownloadedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FileDownloadLog_FileMasterId",
                schema: "doc",
                table: "FileDownloadLog",
                column: "FileMasterId");

            migrationBuilder.CreateIndex(
                name: "IX_FileDownloadLog_FileMasterId_DownloadedAt",
                schema: "doc",
                table: "FileDownloadLog",
                columns: new[] { "FileMasterId", "DownloadedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_FileDownloadLog_UserId",
                schema: "doc",
                table: "FileDownloadLog",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_FileMaster_Bucket_ObjectName",
                schema: "doc",
                table: "FileMaster",
                columns: new[] { "BucketName", "ObjectName" });

            migrationBuilder.CreateIndex(
                name: "IX_FileMaster_CreatedAt",
                schema: "doc",
                table: "FileMaster",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FileMaster_Module_Reference_Category_IsActive",
                schema: "doc",
                table: "FileMaster",
                columns: new[] { "ModuleCode", "ReferenceType", "ReferenceId", "FileCategory", "IsActive" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FileDownloadLog",
                schema: "doc");

            migrationBuilder.DropTable(
                name: "FileMaster",
                schema: "doc");

            migrationBuilder.EnsureSchema(
                name: "doc");

            migrationBuilder.CreateTable(
                name: "FileMaster",
                schema: "doc",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ModuleCode = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    ReferenceType = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    ReferenceId = table.Column<string>(type: "nvarchar(100)", nullable: false),
                    FileCategory = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(255)", nullable: false),
                    StoredFileName = table.Column<string>(type: "nvarchar(255)", nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(255)", nullable: true),
                    FileExtension = table.Column<string>(type: "nvarchar(20)", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(150)", nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    BucketName = table.Column<string>(type: "nvarchar(255)", nullable: false),
                    ObjectName = table.Column<string>(type: "nvarchar(1024)", nullable: false),
                    Checksum = table.Column<string>(type: "nvarchar(128)", nullable: true),
                    VersionNo = table.Column<string>(type: "nvarchar(50)", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsPublic = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsDownloadable = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    DownloadCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CreatedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileMaster", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FileDownloadLog",
                schema: "doc",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FileMasterId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    DownloadedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    IpAddress = table.Column<string>(type: "nvarchar(64)", nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(512)", nullable: true),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    FailureReason = table.Column<string>(type: "nvarchar(1000)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileDownloadLog", x => x.Id);

                    table.ForeignKey(
                        name: "FK_FileDownloadLog_FileMaster_FileMasterId",
                        column: x => x.FileMasterId,
                        principalSchema: "doc",
                        principalTable: "FileMaster",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FileDownloadLog_DownloadedAt",
                schema: "doc",
                table: "FileDownloadLog",
                column: "DownloadedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FileDownloadLog_FileMasterId",
                schema: "doc",
                table: "FileDownloadLog",
                column: "FileMasterId");

            migrationBuilder.CreateIndex(
                name: "IX_FileDownloadLog_FileMasterId_DownloadedAt",
                schema: "doc",
                table: "FileDownloadLog",
                columns: new[] { "FileMasterId", "DownloadedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_FileDownloadLog_UserId",
                schema: "doc",
                table: "FileDownloadLog",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_FileMaster_Bucket_ObjectName",
                schema: "doc",
                table: "FileMaster",
                columns: new[] { "BucketName", "ObjectName" });

            migrationBuilder.CreateIndex(
                name: "IX_FileMaster_CreatedAt",
                schema: "doc",
                table: "FileMaster",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FileMaster_Module_Reference_Category_IsActive",
                schema: "doc",
                table: "FileMaster",
                columns: new[] { "ModuleCode", "ReferenceType", "ReferenceId", "FileCategory", "IsActive" });
        }
    }
}