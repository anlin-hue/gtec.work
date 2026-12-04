using GTec.Application.GeneralAssets;
using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class AssetMaintenanceConfiguration : IEntityTypeConfiguration<AssetMaintenance>
    {
        public void Configure(EntityTypeBuilder<AssetMaintenance> builder)
        {
            builder.ToTable("AssetMaintenance", "asset");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.StatusCode).IsRequired().HasMaxLength(30);
            builder.Property(x => x.ReportedDate).HasColumnType("date");
            builder.Property(x => x.FaultDescription).IsRequired().HasMaxLength(1000);
            builder.Property(x => x.EstimatedCost).HasColumnType("decimal(18,2)");
            builder.Property(x => x.ActualCost).HasColumnType("decimal(18,2)");
            builder.Property(x => x.Remarks).HasMaxLength(1000);
            builder.Property(x => x.StartedDate).HasColumnType("date");
            builder.Property(x => x.StartRemarks).HasMaxLength(1000);
            builder.Property(x => x.CompletedDate).HasColumnType("date");
            builder.Property(x => x.RepairDescription).HasMaxLength(2000);
            builder.Property(x => x.CompletionResult).HasMaxLength(1000);
            builder.Property(x => x.CompleteRemarks).HasMaxLength(1000);
            builder.Property(x => x.CancelledDate).HasColumnType("date");
            builder.Property(x => x.CancelReason).HasMaxLength(1000);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => new { x.AssetId, x.ReportedDate, x.Id })
                .HasDatabaseName("IX_AssetMaintenance_Asset_ReportedDate");

            builder.HasIndex(x => new { x.StatusCode, x.ReportedDate })
                .HasDatabaseName("IX_AssetMaintenance_Status_ReportedDate");

            builder.HasIndex(x => x.AssetId)
                .HasDatabaseName("UX_AssetMaintenance_Asset_Open")
                .IsUnique()
                .HasFilter($"[StatusCode] IN (N'{AssetMaintenanceStatusCodes.Requested}', N'{AssetMaintenanceStatusCodes.InProgress}')");

            builder.HasOne(x => x.Asset)
                .WithMany()
                .HasForeignKey(x => x.AssetId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.Vendor)
                .WithMany()
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.StartMovement)
                .WithMany()
                .HasForeignKey(x => x.StartMovementId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.CompleteMovement)
                .WithMany()
                .HasForeignKey(x => x.CompleteMovementId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
