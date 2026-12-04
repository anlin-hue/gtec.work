using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public sealed class WarehouseBinConfiguration : IEntityTypeConfiguration<WarehouseBin>
{
    public void Configure(EntityTypeBuilder<WarehouseBin> b)
    {
        b.ToTable("WarehouseBin", "inv", t => {
            t.HasCheckConstraint("CK_WarehouseBin_Status", InventoryConfiguration.Codes("Status", InventoryCodes.BinStatuses.All).Replace("[Status]", "[Status] COLLATE Latin1_General_100_BIN2"));
            t.HasCheckConstraint("CK_WarehouseBin_Code", "LEN(LTRIM(RTRIM([BinCode])))>0");
            t.HasCheckConstraint("CK_WarehouseBin_State", "([Status]<>N'Unassigned' OR [CurrentWarehouseLocationId] IS NULL) AND ([Status]<>N'Active' OR [CurrentWarehouseLocationId] IS NOT NULL) AND (([Status]=N'Retired' AND [IsActive]=0) OR ([Status]<>N'Retired' AND [IsActive]=1))");
        });
        b.HasKey(x => x.Id);
        InventoryConfiguration.Audit(b);
        b.Property(x => x.BinCode).IsRequired().HasMaxLength(80);
        b.Property(x => x.BinName).HasMaxLength(150);
        b.Property(x => x.Status).IsRequired().HasMaxLength(20).HasDefaultValue(InventoryCodes.BinStatuses.Unassigned);
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.BinCode).IsUnique(); // Includes retired containers forever.
        b.HasIndex(x => x.CurrentWarehouseLocationId);
        b.HasIndex(x => x.Status);
        b.HasOne(x => x.CurrentWarehouseLocation).WithMany().HasForeignKey(x => x.CurrentWarehouseLocationId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class WarehouseBinMovementConfiguration : IEntityTypeConfiguration<WarehouseBinMovement>
{
    public void Configure(EntityTypeBuilder<WarehouseBinMovement> b)
    {
        b.ToTable("WarehouseBinMovement", "inv", t => {
            t.HasCheckConstraint("CK_WarehouseBinMovement_Reason", "LEN(LTRIM(RTRIM([Reason])))>0");
            t.HasCheckConstraint("CK_WarehouseBinMovement_Locations", "([FromWarehouseLocationId] IS NULL AND [ToWarehouseLocationId] IS NOT NULL) OR ([FromWarehouseLocationId] IS NOT NULL AND [ToWarehouseLocationId] IS NULL) OR ([FromWarehouseLocationId] IS NOT NULL AND [ToWarehouseLocationId] IS NOT NULL AND [FromWarehouseLocationId]<>[ToWarehouseLocationId])");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Reason).IsRequired().HasMaxLength(1000);
        b.Property(x => x.Remark).HasMaxLength(1000);
        b.Property(x => x.OperationId).HasMaxLength(64);
        b.Property(x => x.MovedBy).HasMaxLength(450);
        b.Property(x => x.CreatedBy).HasMaxLength(450);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => new { x.BinId, x.MovedAt }).IsDescending(false, true);
        b.HasIndex(x => x.FromWarehouseLocationId);
        b.HasIndex(x => x.ToWarehouseLocationId);
        b.HasOne<WarehouseBin>().WithMany().HasForeignKey(x => x.BinId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.FromWarehouseLocationId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.ToWarehouseLocationId).OnDelete(DeleteBehavior.NoAction);
    }
}
