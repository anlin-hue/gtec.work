using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class SoftwareLicenseConfiguration : IEntityTypeConfiguration<SoftwareLicense>
    {
        public void Configure(EntityTypeBuilder<SoftwareLicense> builder)
        {
            builder.ToTable("SoftwareLicense", "asset", table =>
            {
                table.HasCheckConstraint("CK_SoftwareLicense_SeatCount", "[SeatCount] > 0");
                table.HasCheckConstraint("CK_SoftwareLicense_LicenseDates", "[LicenseStartDate] IS NULL OR [LicenseEndDate] IS NULL OR [LicenseStartDate] <= [LicenseEndDate]");
                table.HasCheckConstraint("CK_SoftwareLicense_LicenseTypeCode", "[LicenseTypeCode] IN (N'PERPETUAL', N'SUBSCRIPTION', N'VOLUME', N'SAAS')");
                table.HasCheckConstraint("CK_SoftwareLicense_StatusCode", "[LicenseStatusCode] IN (N'AVAILABLE', N'ASSIGNED', N'EXPIRED', N'CANCELLED')");
            });

            builder.HasKey(x => x.AssetId);
            builder.Property(x => x.LicenseTypeCode).IsRequired().HasMaxLength(30).HasDefaultValue("PERPETUAL");
            builder.Property(x => x.LicenseKey).HasMaxLength(500);
            builder.Property(x => x.LicenseKeyLast5).HasMaxLength(10);
            builder.Property(x => x.AdministratorEmail).HasMaxLength(320);
            builder.Property(x => x.LicenseReferenceNo).HasMaxLength(150);
            builder.Property(x => x.SeatCount).HasDefaultValue(1);
            builder.Property(x => x.LicenseStartDate).HasColumnType("date");
            builder.Property(x => x.LicenseEndDate).HasColumnType("date");
            builder.Property(x => x.AutoRenew).HasDefaultValue(false);
            builder.Property(x => x.LicenseStatusCode).IsRequired().HasMaxLength(30).HasDefaultValue("AVAILABLE");
            builder.Property(x => x.Remarks).HasMaxLength(1000);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => x.AdministratorEmail).HasDatabaseName("IX_SoftwareLicense_AdministratorEmail");
            builder.HasIndex(x => x.LicenseReferenceNo).HasDatabaseName("IX_SoftwareLicense_ReferenceNo");
            builder.HasIndex(x => new { x.LicenseStatusCode, x.LicenseEndDate }).HasDatabaseName("IX_SoftwareLicense_Status_EndDate");

            builder.HasOne(x => x.Asset)
                .WithOne()
                .HasForeignKey<SoftwareLicense>(x => x.AssetId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
