using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class AssetInventoryItemConfiguration : IEntityTypeConfiguration<AssetInventoryItem>
    {
        public void Configure(EntityTypeBuilder<AssetInventoryItem> builder)
        {
            builder.ToTable("AssetInventoryItem", "asset");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.SnapshotAssetDomainCode).IsRequired().HasMaxLength(30).HasDefaultValue("IT");
            builder.Property(x => x.SnapshotAssetNo).HasMaxLength(50);
            builder.Property(x => x.SnapshotAssetName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.SnapshotComputerName).HasMaxLength(100);
            builder.Property(x => x.SnapshotCompanyName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.SnapshotDepartmentName).HasMaxLength(200);
            builder.Property(x => x.SnapshotAssignedEmployeeName).HasMaxLength(200);
            builder.Property(x => x.SnapshotAssetCategoryName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.SnapshotAssetStatusName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.SnapshotAssetLocationName).HasMaxLength(200);
            builder.Property(x => x.ResultCode).HasMaxLength(40);
            builder.Property(x => x.DifferenceDescription).HasMaxLength(1000);
            builder.Property(x => x.Remarks).HasMaxLength(1000);
            builder.Property(x => x.ResolutionNote).HasMaxLength(1000);
            builder.Property(x => x.IsDifferenceResolved).HasDefaultValue(false);

            builder.HasIndex(x => new { x.AssetInventoryId, x.AssetId })
                .IsUnique()
                .HasDatabaseName("UX_AssetInventoryItem_Inventory_Asset");

            builder.HasIndex(x => new { x.AssetInventoryId, x.ResultCode, x.IsDifferenceResolved })
                .HasDatabaseName("IX_AssetInventoryItem_Inventory_Result_Resolved");

            builder.HasOne(x => x.AssetInventory)
                .WithMany(x => x.Items)
                .HasForeignKey(x => x.AssetInventoryId)
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();

            builder.HasOne(x => x.Asset)
                .WithMany()
                .HasForeignKey(x => x.AssetId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.ActualAssignedEmployee)
                .WithMany()
                .HasForeignKey(x => x.ActualAssignedEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.ActualAssetLocation)
                .WithMany()
                .HasForeignKey(x => x.ActualAssetLocationId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.ResolutionMovement)
                .WithMany()
                .HasForeignKey(x => x.ResolutionMovementId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
