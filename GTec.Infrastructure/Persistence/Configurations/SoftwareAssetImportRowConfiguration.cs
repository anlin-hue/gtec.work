using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class SoftwareAssetImportRowConfiguration : IEntityTypeConfiguration<SoftwareAssetImportRow>
    {
        public void Configure(EntityTypeBuilder<SoftwareAssetImportRow> builder)
        {
            builder.ToTable("SoftwareAssetImportRow", "asset", table =>
            {
                table.HasCheckConstraint("CK_SoftwareAssetImportRow_StatusCode", "[RowStatusCode] IN (N'PENDING', N'READY', N'INVALID', N'IMPORTED', N'SKIPPED')");
            });

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.ComputerName).HasMaxLength(100);
            builder.Property(x => x.Brand).HasMaxLength(100);
            builder.Property(x => x.ProductName).HasMaxLength(200);
            builder.Property(x => x.AssetNo).HasMaxLength(50);
            builder.Property(x => x.InvoiceNo).HasMaxLength(100);
            builder.Property(x => x.PurchaseRequestNo).HasMaxLength(100);
            builder.Property(x => x.PurchaseDateRaw).HasMaxLength(50);
            builder.Property(x => x.PurchaseDate).HasColumnType("date");
            builder.Property(x => x.ItemName).HasMaxLength(200);
            builder.Property(x => x.LicenseKey).HasMaxLength(500);
            builder.Property(x => x.LicenseKeyLast5).HasMaxLength(10);
            builder.Property(x => x.VendorName).HasMaxLength(200);
            builder.Property(x => x.AssignedUserText).HasMaxLength(200);
            builder.Property(x => x.LocationText).HasMaxLength(200);
            builder.Property(x => x.SourceRemarks).HasMaxLength(2000);
            builder.Property(x => x.AdministratorEmail).HasMaxLength(320);
            builder.Property(x => x.ProjectNo).HasMaxLength(6);
            builder.Property(x => x.LicenseReferenceNo).HasMaxLength(150);
            builder.Property(x => x.LicenseStartDate).HasColumnType("date");
            builder.Property(x => x.LicenseEndDate).HasColumnType("date");
            builder.Property(x => x.LicenseTypeCode).HasMaxLength(30);
            builder.Property(x => x.RowStatusCode).IsRequired().HasMaxLength(30).HasDefaultValue("PENDING");
            builder.Property(x => x.ValidationMessage).HasMaxLength(2000);

            builder.HasIndex(x => new { x.BatchId, x.RowNumber }).HasDatabaseName("IX_SoftwareAssetImportRow_Batch_RowNumber");
            builder.HasIndex(x => new { x.BatchId, x.RowStatusCode }).HasDatabaseName("IX_SoftwareAssetImportRow_Batch_Status");
            builder.HasIndex(x => x.ComputerName).HasDatabaseName("IX_SoftwareAssetImportRow_ComputerName");

            builder.HasOne(x => x.Batch)
                .WithMany(x => x.Rows)
                .HasForeignKey(x => x.BatchId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();

            builder.HasOne(x => x.MatchedDeviceAsset)
                .WithMany()
                .HasForeignKey(x => x.MatchedDeviceAssetId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.MatchedVendor)
                .WithMany()
                .HasForeignKey(x => x.MatchedVendorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.MatchedEmployee)
                .WithMany()
                .HasForeignKey(x => x.MatchedEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.MatchedLocation)
                .WithMany()
                .HasForeignKey(x => x.MatchedLocationId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.MatchedProject)
                .WithMany()
                .HasForeignKey(x => x.MatchedProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.ImportedAsset)
                .WithMany()
                .HasForeignKey(x => x.ImportedAssetId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
