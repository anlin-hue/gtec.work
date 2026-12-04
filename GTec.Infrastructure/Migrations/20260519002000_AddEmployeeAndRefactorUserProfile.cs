using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GTec.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeAndRefactorUserProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Employee",
                schema: "org",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmployeeNo = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    DepartmentId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    JobTitle = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Mobile = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    GwsUserId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    GwsOrgUnitPath = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Employee", x => x.Id);
                });

            migrationBuilder.Sql(@"
INSERT INTO [org].[Employee]
(
    [DisplayName],
    [Email],
    [DepartmentId],
    [JobTitle],
    [Mobile],
    [IsActive],
    [CreatedAt],
    [UpdatedAt]
)
SELECT
    UP.[DisplayName],
    COALESCE(U.[Email], U.[UserName], UP.[UserId]) AS [Email],
    UP.[DepartmentId],
    UP.[JobTitle],
    UP.[Mobile],
    UP.[IsActive],
    UP.[CreatedAt],
    UP.[UpdatedAt]
FROM [org].[UserProfile] AS UP
INNER JOIN [AspNetUsers] AS U
    ON U.[Id] = UP.[UserId]
WHERE NOT EXISTS
(
    SELECT 1
    FROM [org].[Employee] AS E
    WHERE E.[Email] = COALESCE(U.[Email], U.[UserName], UP.[UserId])
);
");

            migrationBuilder.AddColumn<string>(
                name: "AvatarUrl",
                schema: "org",
                table: "UserProfile",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DisplayNameOverride",
                schema: "org",
                table: "UserProfile",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EmployeeId",
                schema: "org",
                table: "UserProfile",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PreferredLanguage",
                schema: "org",
                table: "UserProfile",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.Sql(@"
UPDATE UP
SET UP.[EmployeeId] = E.[Id]
FROM [org].[UserProfile] AS UP
INNER JOIN [AspNetUsers] AS U
    ON U.[Id] = UP.[UserId]
INNER JOIN [org].[Employee] AS E
    ON E.[Email] = COALESCE(U.[Email], U.[UserName], UP.[UserId]);
");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                schema: "org",
                table: "UserProfile");

            migrationBuilder.DropColumn(
                name: "DisplayName",
                schema: "org",
                table: "UserProfile");

            migrationBuilder.DropColumn(
                name: "JobTitle",
                schema: "org",
                table: "UserProfile");

            migrationBuilder.DropColumn(
                name: "Mobile",
                schema: "org",
                table: "UserProfile");

            migrationBuilder.CreateIndex(
                name: "IX_Employee_DepartmentId_IsActive",
                schema: "org",
                table: "Employee",
                columns: new[] { "DepartmentId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Employee_DisplayName",
                schema: "org",
                table: "Employee",
                column: "DisplayName");

            migrationBuilder.CreateIndex(
                name: "UX_Employee_Email",
                schema: "org",
                table: "Employee",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Employee_EmployeeNo",
                schema: "org",
                table: "Employee",
                column: "EmployeeNo",
                unique: true,
                filter: "[EmployeeNo] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Employee_GwsUserId",
                schema: "org",
                table: "Employee",
                column: "GwsUserId",
                unique: true,
                filter: "[GwsUserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_UserProfile_EmployeeId",
                schema: "org",
                table: "UserProfile",
                column: "EmployeeId",
                unique: true,
                filter: "[EmployeeId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_UserProfile_Employee_EmployeeId",
                schema: "org",
                table: "UserProfile",
                column: "EmployeeId",
                principalSchema: "org",
                principalTable: "Employee",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_UserProfile_Employee_EmployeeId",
                schema: "org",
                table: "UserProfile");

            migrationBuilder.DropIndex(
                name: "UX_UserProfile_EmployeeId",
                schema: "org",
                table: "UserProfile");

            migrationBuilder.DropIndex(
                name: "IX_Employee_DepartmentId_IsActive",
                schema: "org",
                table: "Employee");

            migrationBuilder.DropIndex(
                name: "IX_Employee_DisplayName",
                schema: "org",
                table: "Employee");

            migrationBuilder.DropIndex(
                name: "UX_Employee_Email",
                schema: "org",
                table: "Employee");

            migrationBuilder.DropIndex(
                name: "UX_Employee_EmployeeNo",
                schema: "org",
                table: "Employee");

            migrationBuilder.DropIndex(
                name: "UX_Employee_GwsUserId",
                schema: "org",
                table: "Employee");

            migrationBuilder.AddColumn<string>(
                name: "DepartmentId",
                schema: "org",
                table: "UserProfile",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DisplayName",
                schema: "org",
                table: "UserProfile",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "JobTitle",
                schema: "org",
                table: "UserProfile",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mobile",
                schema: "org",
                table: "UserProfile",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.Sql(@"
UPDATE UP
SET
    UP.[DisplayName] = COALESCE(UP.[DisplayNameOverride], E.[DisplayName], UP.[UserId]),
    UP.[DepartmentId] = E.[DepartmentId],
    UP.[JobTitle] = E.[JobTitle],
    UP.[Mobile] = E.[Mobile]
FROM [org].[UserProfile] AS UP
LEFT JOIN [org].[Employee] AS E
    ON E.[Id] = UP.[EmployeeId];
");

            migrationBuilder.DropColumn(
                name: "AvatarUrl",
                schema: "org",
                table: "UserProfile");

            migrationBuilder.DropColumn(
                name: "DisplayNameOverride",
                schema: "org",
                table: "UserProfile");

            migrationBuilder.DropColumn(
                name: "EmployeeId",
                schema: "org",
                table: "UserProfile");

            migrationBuilder.DropColumn(
                name: "PreferredLanguage",
                schema: "org",
                table: "UserProfile");

            migrationBuilder.DropTable(
                name: "Employee",
                schema: "org");
        }
    }
}
