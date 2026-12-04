using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GTec.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UpdateProjectModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Code",
                schema: "prj",
                table: "Project");

            migrationBuilder.RenameColumn(
                name: "ProjectManagerId",
                schema: "prj",
                table: "Project",
                newName: "ProjectManagerID");

            migrationBuilder.RenameColumn(
                name: "OwnerName",
                schema: "prj",
                table: "Project",
                newName: "ProjectNameEN");

            migrationBuilder.RenameColumn(
                name: "Name",
                schema: "prj",
                table: "Project",
                newName: "ProjectNameCN");

            migrationBuilder.RenameColumn(
                name: "Description",
                schema: "prj",
                table: "Project",
                newName: "ProjectDescription");

            migrationBuilder.RenameColumn(
                name: "Country",
                schema: "prj",
                table: "Project",
                newName: "RecognitionMethod");

            migrationBuilder.RenameColumn(
                name: "ActualEndDate",
                schema: "prj",
                table: "Project",
                newName: "WarrantyStartDate");

            migrationBuilder.AlterColumn<string>(
                name: "Year",
                schema: "prj",
                table: "Project",
                type: "nvarchar(5)",
                maxLength: 5,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "ProjectNo",
                schema: "prj",
                table: "Project",
                type: "nvarchar(6)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "char(6)");

            migrationBuilder.AlterColumn<long>(
                name: "ProjectManagerID",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldMaxLength: 450,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                schema: "prj",
                table: "Project",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ContractAmountLocal",
                schema: "prj",
                table: "Project",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ContractAmountOrig",
                schema: "prj",
                table: "Project",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ContractEndDate",
                schema: "prj",
                table: "Project",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ContractStartDate",
                schema: "prj",
                table: "Project",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DepartmentID",
                schema: "prj",
                table: "Project",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DurationDays",
                schema: "prj",
                table: "Project",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "prj",
                table: "Project",
                type: "decimal(18,8)",
                nullable: false,
                defaultValue: 1.0m);

            migrationBuilder.AddColumn<bool>(
                name: "HasConstPermit",
                schema: "prj",
                table: "Project",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasInsurance",
                schema: "prj",
                table: "Project",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasTempPower",
                schema: "prj",
                table: "Project",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasTempWater",
                schema: "prj",
                table: "Project",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "OrdererID",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "OriginalCurrencyID",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "OwnerID",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ProjectAssistantID",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ProjectEngineerID",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "SiteManagerID",
                schema: "prj",
                table: "Project",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "WarrantyEndDate",
                schema: "prj",
                table: "Project",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "City",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "ContractAmountLocal",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "ContractAmountOrig",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "ContractEndDate",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "ContractStartDate",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "DepartmentID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "DurationDays",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "HasConstPermit",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "HasInsurance",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "HasTempPower",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "HasTempWater",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "OrdererID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "OriginalCurrencyID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "OwnerID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "ProjectAssistantID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "ProjectEngineerID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "SiteManagerID",
                schema: "prj",
                table: "Project");

            migrationBuilder.DropColumn(
                name: "WarrantyEndDate",
                schema: "prj",
                table: "Project");

            migrationBuilder.RenameColumn(
                name: "ProjectManagerID",
                schema: "prj",
                table: "Project",
                newName: "ProjectManagerId");

            migrationBuilder.RenameColumn(
                name: "WarrantyStartDate",
                schema: "prj",
                table: "Project",
                newName: "ActualEndDate");

            migrationBuilder.RenameColumn(
                name: "RecognitionMethod",
                schema: "prj",
                table: "Project",
                newName: "Country");

            migrationBuilder.RenameColumn(
                name: "ProjectNameEN",
                schema: "prj",
                table: "Project",
                newName: "OwnerName");

            migrationBuilder.RenameColumn(
                name: "ProjectNameCN",
                schema: "prj",
                table: "Project",
                newName: "Name");

            migrationBuilder.RenameColumn(
                name: "ProjectDescription",
                schema: "prj",
                table: "Project",
                newName: "Description");

            migrationBuilder.AlterColumn<string>(
                name: "Year",
                schema: "prj",
                table: "Project",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(5)",
                oldMaxLength: 5);

            migrationBuilder.AlterColumn<string>(
                name: "ProjectNo",
                schema: "prj",
                table: "Project",
                type: "char(6)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(6)");

            migrationBuilder.AlterColumn<string>(
                name: "ProjectManagerId",
                schema: "prj",
                table: "Project",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                schema: "prj",
                table: "Project",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");
        }
    }
}
