using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace GTec.Infrastructure.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261003050000_GlobalLocalizationFramework648")]
public sealed partial class GlobalLocalizationFramework648 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var stream = typeof(GlobalLocalizationFramework648).Assembly.GetManifestResourceStream(
            "GTec.Infrastructure.Sql.648_GlobalLocalizationFramework_Production.sql")
            ?? throw new InvalidOperationException("648 embedded production SQL was not found.");
        using var reader = new StreamReader(stream);
        migrationBuilder.Sql(reader.ReadToEnd(),suppressTransaction:true);
    }
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new InvalidOperationException("648 translation data requires a reviewed rollback; automatic downgrade would discard managed translations.");
}
