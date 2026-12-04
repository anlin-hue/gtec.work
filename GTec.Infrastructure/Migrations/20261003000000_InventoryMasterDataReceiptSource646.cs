using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace GTec.Infrastructure.Migrations;

// Scoped 645 -> 646 upgrade. Production uses the exact same guarded SQL directly.
// Do not replay unrelated historical migrations to reach this migration.
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261003000000_InventoryMasterDataReceiptSource646")]
public sealed class InventoryMasterDataReceiptSource646 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var stream = typeof(InventoryMasterDataReceiptSource646).Assembly.GetManifestResourceStream(
            "GTec.Infrastructure.Sql.646_InventoryMasterDataReceiptSource_Production.sql")
            ?? throw new InvalidOperationException("646 embedded production SQL was not found.");
        using var reader = new StreamReader(stream);
        // SQL owns TRY/CATCH and one transaction covering schema, data and seeds.
        migrationBuilder.Sql(reader.ReadToEnd(), suppressTransaction: true);
    }
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new InvalidOperationException("646 cannot be downgraded automatically: new receipt sources and confirmed units may be in use. Restore the pre-upgrade backup or prepare a reviewed rollback.");
}
