using GTec.Application.GeneralAssets;
using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class AssetDisposalConfiguration : IEntityTypeConfiguration<AssetDisposal>
    {
        public void Configure(EntityTypeBuilder<AssetDisposal> builder)
        {
            builder.ToTable("AssetDisposal", "asset");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.StatusCode).IsRequired().HasMaxLength(30);
            builder.Property(x => x.RequestedDate).HasColumnType("date");
            builder.Property(x => x.DisposalReason).IsRequired().HasMaxLength(1000);
            builder.Property(x => x.DisposalMethod).IsRequired().HasMaxLength(200);
            builder.Property(x => x.ResidualValue).HasColumnType("decimal(18,2)");
            builder.Property(x => x.SaleAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.Remarks).HasMaxLength(1000);
            builder.Property(x => x.DisposalDate).HasColumnType("date");
            builder.Property(x => x.ConfirmationRemarks).HasMaxLength(1000);
            builder.Property(x => x.CancelledDate).HasColumnType("date");
            builder.Property(x => x.CancelReason).HasMaxLength(1000);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => new { x.AssetId, x.RequestedDate, x.Id })
                .HasDatabaseName("IX_AssetDisposal_Asset_RequestedDate");

            builder.HasIndex(x => new { x.StatusCode, x.RequestedDate })
                .HasDatabaseName("IX_AssetDisposal_Status_RequestedDate");

            builder.HasIndex(x => x.AssetId)
                .HasDatabaseName("UX_AssetDisposal_Asset_Open")
                .IsUnique()
                .HasFilter($"[StatusCode] = N'{AssetDisposalStatusCodes.Requested}'");

            builder.HasOne(x => x.Asset)
                .WithMany()
                .HasForeignKey(x => x.AssetId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.Vendor)
                .WithMany()
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.RetireMovement)
                .WithMany()
                .HasForeignKey(x => x.RetireMovementId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.DisposeMovement)
                .WithMany()
                .HasForeignKey(x => x.DisposeMovementId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
