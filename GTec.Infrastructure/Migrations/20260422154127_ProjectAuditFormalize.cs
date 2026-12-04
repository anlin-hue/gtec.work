using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GTec.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProjectAuditFormalize : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedById",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "UpdatedById",
                schema: "prj",
                table: "Project");

            migrationBuilder.RenameColumn(
                name: "UpdatedAt",
                schema: "prj",
                table: "Project",
                newName: "LastModifiedDate");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                schema: "prj",
                table: "Project",
                newName: "CreatedDate");

            migrationBuilder.AddColumn<long>(
                name: "CreatedBy",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "LastModifiedBy",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedBy",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "LastModifiedBy",
                schema: "prj",
                table: "Project");

            migrationBuilder.RenameColumn(
                name: "LastModifiedDate",
                schema: "prj",
                table: "Project",
                newName: "UpdatedAt");

            migrationBuilder.RenameColumn(
                name: "CreatedDate",
                schema: "prj",
                table: "Project",
                newName: "CreatedAt");

            migrationBuilder.AddColumn<string>(
                name: "CreatedById",
                schema: "prj",
                table: "Project",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedById",
                schema: "prj",
                table: "Project",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);
        }
    }
}
