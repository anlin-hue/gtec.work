using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class SoftwareAssetImportBatchConfiguration : IEntityTypeConfiguration<SoftwareAssetImportBatch>
    {
        public void Configure(EntityTypeBuilder<SoftwareAssetImportBatch> builder)
        {
            builder.ToTable("SoftwareAssetImportBatch", "asset", table =>
            {
                table.HasCheckConstraint("CK_SoftwareAssetImportBatch_StatusCode", "[StatusCode] IN (N'STAGED', N'VALIDATED', N'COMPLETED', N'CANCELLED')");
                table.HasCheckConstraint("CK_SoftwareAssetImportBatch_Counts", "[TotalRows] >= 0 AND [ReadyRows] >= 0 AND [InvalidRows] >= 0");
            });

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.SourceFileName).IsRequired().HasMaxLength(260);
            builder.Property(x => x.StatusCode).IsRequired().HasMaxLength(30).HasDefaultValue("STAGED");
            builder.Property(x => x.Remarks).HasMaxLength(1000);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => new { x.StatusCode, x.CreatedAt }).HasDatabaseName("IX_SoftwareAssetImportBatch_Status_CreatedAt");
        }
    }
}
