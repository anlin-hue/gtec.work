using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace GTec.Infrastructure.Migrations;

// Same scoped embedded-SQL migration pattern as 646/650. Never replay unrelated migrations on Production.
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261005010000_PwaCaptureOfficeReviewCoreFoundation653")]
public partial class PwaCaptureOfficeReviewCoreFoundation653 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var stream = typeof(PwaCaptureOfficeReviewCoreFoundation653).Assembly.GetManifestResourceStream(
            "GTec.Infrastructure.Sql.653_CaptureCore_Production.sql")
            ?? throw new InvalidOperationException("653 embedded production SQL was not found.");
        using var reader = new StreamReader(stream);
        migrationBuilder.Sql(reader.ReadToEnd(), suppressTransaction: true);
    }
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new InvalidOperationException("Capture data must be preserved. Automatic destructive downgrade is not supported; prepare a reviewed rollback or restore a backup.");
}
