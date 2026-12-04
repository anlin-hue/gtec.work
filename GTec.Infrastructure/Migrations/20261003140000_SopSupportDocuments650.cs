using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace GTec.Infrastructure.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261003140000_SopSupportDocuments650")]
public sealed class SopSupportDocuments650 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var stream=typeof(SopSupportDocuments650).Assembly.GetManifestResourceStream(
            "GTec.Infrastructure.Sql.650_SopSupportDocuments_Production.sql")
            ?? throw new InvalidOperationException("650 embedded production SQL was not found.");
        using var reader=new StreamReader(stream);
        migrationBuilder.Sql(reader.ReadToEnd(), suppressTransaction:true);
    }
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new InvalidOperationException("650 rollback requires review to preserve support document/version relationships and sequence values.");
}
