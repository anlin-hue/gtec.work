using GTec.Domain.Entities;
using GTec.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

internal static class InventoryConfiguration
{
    internal static void Audit<T>(EntityTypeBuilder<T> b) where T : class
    {
        b.Property<DateTime>("CreatedAt").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property<string>("CreatedBy").HasMaxLength(450);
        if (typeof(T) != typeof(InventoryTransaction))
        {
            b.Property<DateTime?>("UpdatedAt");
            b.Property<string>("UpdatedBy").HasMaxLength(450);
        }
    }
    internal static string Codes(string column, IReadOnlyList<string> values) =>
        $"[{column}] IN ({string.Join(",", values.Select(x => $"N'{x}'"))})";
}

public sealed class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> b)
    {
        b.ToTable("Warehouse", "inv", t => t.UseSqlOutputClause(false));
        b.HasKey(x => x.Id);
        InventoryConfiguration.Audit(b);
        b.Property(x => x.WarehouseCode).IsRequired().HasMaxLength(30);
        b.Property(x => x.WarehouseName).IsRequired().HasMaxLength(150);
        b.HasIndex(x => x.WarehouseCode).IsUnique();
        b.Property(x => x.IsActive).HasDefaultValue(true);
    }
}

public sealed class WarehouseLocationConfiguration : IEntityTypeConfiguration<WarehouseLocation>
{
    public void Configure(EntityTypeBuilder<WarehouseLocation> b)
    {
        b.ToTable("WarehouseLocation", "inv");
        b.HasKey(x => x.Id);
        InventoryConfiguration.Audit(b);
        b.Property(x => x.LocationType).HasMaxLength(20).IsRequired();
        b.Property(x => x.SegmentCode).HasMaxLength(30).IsRequired();
        b.Property(x => x.LocationCode).HasMaxLength(150).IsRequired();
        b.Property(x => x.LocationName).HasMaxLength(150).IsRequired();
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.HasAlternateKey(x => new { x.WarehouseId, x.Id });
        b.HasIndex(x => x.LocationCode).IsUnique();
        b.HasIndex(x => new { x.WarehouseId, x.ParentLocationId, x.SegmentCode }).IsUnique().HasFilter(null);
        b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => new { x.WarehouseId, x.ParentLocationId }).HasPrincipalKey(x => new { x.WarehouseId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("WarehouseLocation", "inv", t => {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_WarehouseLocation_Type", InventoryConfiguration.Codes("LocationType", InventoryCodes.LocationTypes));
            t.HasCheckConstraint("CK_WarehouseLocation_Parent", "([LocationType] = N'Zone' AND [ParentLocationId] IS NULL) OR ([LocationType] <> N'Zone' AND [ParentLocationId] IS NOT NULL)");
            t.HasCheckConstraint("CK_WarehouseLocation_NoVirtualBin", "[SegmentCode] <> N'000' AND ([ParentLocationId] IS NULL OR [ParentLocationId] <> [Id])");
        });
    }
}

public sealed class InventoryLotConfiguration : IEntityTypeConfiguration<InventoryLot>
{
    public void Configure(EntityTypeBuilder<InventoryLot> b)
    {
        b.ToTable("InventoryLot", "inv");
        b.HasKey(x => x.Id);
        InventoryConfiguration.Audit(b);
        b.Property(x => x.LotCode).HasMaxLength(80).IsRequired();
        b.Property(x => x.SourceType).HasMaxLength(30).IsRequired();
        b.Property(x => x.SourceReference).HasMaxLength(150);
        b.Property(x => x.SerialNumber).HasMaxLength(100);
        b.HasAlternateKey(x => new { x.ProductSkuId, x.Id });
        b.HasIndex(x => x.LotCode).IsUnique();
        b.HasIndex(x => new { x.ProductSkuId, x.SerialNumber }).IsUnique().HasFilter("[SerialNumber] IS NOT NULL");
        b.HasOne<ProductSku>().WithMany().HasForeignKey(x => x.ProductSkuId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class OpeningBalanceBatchConfiguration : IEntityTypeConfiguration<OpeningBalanceBatch>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceBatch> b)
    {
        b.ToTable("OpeningBalanceBatch", "inv");
        b.HasKey(x => x.Id);
        InventoryConfiguration.Audit(b);
        b.Property(x => x.BatchCode).HasMaxLength(80).IsRequired();
        b.Property(x => x.BatchName).HasMaxLength(200).IsRequired();
        b.Property(x => x.BatchType).HasMaxLength(20).IsRequired().HasDefaultValue(InventoryCodes.General);
        b.Property(x => x.Status).HasMaxLength(20).IsRequired();
        b.Property(x => x.PostedBy).HasMaxLength(450);
        b.Property(x => x.Remarks).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasAlternateKey(x => new { x.WarehouseId, x.Id });
        b.HasIndex(x => x.BatchCode).IsUnique();
        b.HasIndex(x => new { x.WarehouseId, x.Status, x.OpeningDate });
        b.HasIndex(x => x.WarehouseId).IsUnique().HasFilter("[BatchType] = N'INITIAL' AND [Status] = N'Posted'");
        b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("OpeningBalanceBatch", "inv", t => {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_OpeningBalanceBatch_Type", InventoryConfiguration.Codes("BatchType", InventoryCodes.BatchTypes).Replace("[BatchType]", "[BatchType] COLLATE Latin1_General_100_BIN2"));
            t.HasCheckConstraint("CK_OpeningBalanceBatch_Status", InventoryConfiguration.Codes("Status", InventoryCodes.BatchStatuses));
        });
    }
}

public sealed class OpeningBalanceItemConfiguration : IEntityTypeConfiguration<OpeningBalanceItem>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceItem> b)
    {
        b.ToTable("OpeningBalanceItem", "inv");
        b.HasKey(x => x.Id);
        b.HasIndex(x => x.BinId);
        b.HasOne<WarehouseBin>().WithMany().HasForeignKey(x => x.BinId).OnDelete(DeleteBehavior.NoAction);
        InventoryConfiguration.Audit(b);
        b.Property(x => x.Status).HasMaxLength(20).IsRequired();
        b.Property(x => x.ValidationStatus).HasMaxLength(20).IsRequired();
        b.Property(x => x.ValidationMessage).HasMaxLength(1000);
        b.Property(x => x.SourceDescription).HasMaxLength(1000);
        b.Property(x => x.SerialNumber).HasMaxLength(100);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.AvailableQuantity).HasPrecision(18,4);
        b.Property(x => x.PendingInspectionQuantity).HasPrecision(18,4);
        b.Property(x => x.DamagedQuantity).HasPrecision(18,4);
        b.Property(x => x.ScrapQuantity).HasPrecision(18,4);
        b.Property(x => x.UnitCost).HasPrecision(18,4);
        b.Property(x => x.CountedQuantity).HasPrecision(18,4).HasComputedColumnSql("CONVERT(decimal(18,4),[AvailableQuantity]+[PendingInspectionQuantity]+[DamagedQuantity]+[ScrapQuantity])", stored: true);
        b.HasIndex(x => new { x.OpeningBalanceBatchId, x.Status });
        b.HasOne<OpeningBalanceBatch>().WithMany().HasForeignKey(x => new { x.WarehouseId, x.OpeningBalanceBatchId }).HasPrincipalKey(x => new { x.WarehouseId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => new { x.WarehouseId, x.WarehouseLocationId }).HasPrincipalKey(x => new { x.WarehouseId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ProductSku>().WithMany().HasForeignKey(x => x.ProductSkuId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventoryLot>().WithMany().HasForeignKey(x => new { x.ProductSkuId, x.InventoryLotId }).HasPrincipalKey(x => new { x.ProductSkuId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("OpeningBalanceItem", "inv", t => {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_OpeningBalanceItem_Status", InventoryConfiguration.Codes("Status", InventoryCodes.ItemStatuses));
            t.HasCheckConstraint("CK_OpeningBalanceItem_Validation", InventoryConfiguration.Codes("ValidationStatus", InventoryCodes.ValidationStatuses));
            t.HasCheckConstraint("CK_OpeningBalanceItem_Quantity", "[AvailableQuantity]>=0 AND [PendingInspectionQuantity]>=0 AND [DamagedQuantity]>=0 AND [ScrapQuantity]>=0 AND ([UnitCost] IS NULL OR [UnitCost]>=0)");
            t.HasCheckConstraint("CK_OpeningBalanceItem_Confirmed", "[Status] NOT IN (N'Confirmed',N'Posted') OR ([ProductSkuId] IS NOT NULL AND [WarehouseLocationId] IS NOT NULL AND [ValidationStatus] <> N'Blocking' AND ([AvailableQuantity]+[PendingInspectionQuantity]+[DamagedQuantity]+[ScrapQuantity])>0)");
        });
    }
}

public sealed class OpeningBalanceAttachmentConfiguration : IEntityTypeConfiguration<OpeningBalanceAttachment>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceAttachment> b)
    {
        b.ToTable("OpeningBalanceAttachment", "inv");
        b.HasKey(x => x.Id);
        InventoryConfiguration.Audit(b);
        b.Property(x => x.Remarks).HasMaxLength(1000);
        b.HasAlternateKey(x => new { x.OpeningBalanceItemId, x.Id });
        b.HasIndex(x => new { x.OpeningBalanceItemId, x.FileMasterId }).IsUnique();
        b.HasOne<OpeningBalanceItem>().WithMany().HasForeignKey(x => x.OpeningBalanceItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FileMaster>().WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("OpeningBalanceAttachment", "inv", t => t.UseSqlOutputClause(false));
    }
}

public sealed class OpeningBalanceAiAnalysisConfiguration : IEntityTypeConfiguration<OpeningBalanceAiAnalysis>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceAiAnalysis> b)
    {
        b.ToTable("OpeningBalanceAiAnalysis", "inv");
        b.HasKey(x => x.Id);
        InventoryConfiguration.Audit(b);
        b.Property(x => x.ProviderCode).HasMaxLength(30);
        b.Property(x => x.ModelCode).HasMaxLength(100);
        b.Property(x => x.Status).HasMaxLength(20).IsRequired();
        b.Property(x => x.ErrorMessage).HasMaxLength(2000);
        b.Property(x => x.ApiCost).HasPrecision(18,6);
        b.HasOne<OpeningBalanceItem>().WithMany().HasForeignKey(x => x.OpeningBalanceItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<OpeningBalanceAttachment>().WithMany().HasForeignKey(x => new { x.OpeningBalanceItemId, x.OpeningBalanceAttachmentId }).HasPrincipalKey(x => new { x.OpeningBalanceItemId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("OpeningBalanceAiAnalysis", "inv", t => {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_OpeningBalanceAiAnalysis_Status", InventoryConfiguration.Codes("Status", InventoryCodes.AiStatuses));
        });
    }
}

public sealed class InventoryBalanceConfiguration : IEntityTypeConfiguration<InventoryBalance>
{
    public void Configure(EntityTypeBuilder<InventoryBalance> b)
    {
        b.ToTable("InventoryBalance", "inv");
        b.HasKey(x => x.Id);
        b.HasIndex(x => x.BinId);
        b.HasOne<WarehouseBin>().WithMany().HasForeignKey(x => x.BinId).OnDelete(DeleteBehavior.NoAction);
        InventoryConfiguration.Audit(b);
        b.Property(x => x.InventoryStatus).HasMaxLength(30).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(18,4);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.ProductSkuId, x.WarehouseLocationId, x.InventoryLotId, x.InventoryStatus })
            .HasDatabaseName("UX_InventoryBalance_Loose").IsUnique().HasFilter("[BinId] IS NULL");
        b.HasIndex(x => new { x.ProductSkuId, x.WarehouseLocationId, x.BinId, x.InventoryLotId, x.InventoryStatus })
            .HasDatabaseName("UX_InventoryBalance_Bin").IsUnique().HasFilter("[BinId] IS NOT NULL");
        b.HasOne<ProductSku>().WithMany().HasForeignKey(x => x.ProductSkuId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.WarehouseLocationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventoryLot>().WithMany().HasForeignKey(x => new { x.ProductSkuId, x.InventoryLotId }).HasPrincipalKey(x => new { x.ProductSkuId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("InventoryBalance", "inv", t => {
            t.HasCheckConstraint("CK_InventoryBalance_Status", InventoryConfiguration.Codes("InventoryStatus", InventoryCodes.InventoryStatuses));
            t.HasCheckConstraint("CK_InventoryBalance_Quantity", "[Quantity]>=0");
        });
    }
}

public sealed class InventoryTransactionConfiguration : IEntityTypeConfiguration<InventoryTransaction>
{
    public void Configure(EntityTypeBuilder<InventoryTransaction> b)
    {
        b.ToTable("InventoryTransaction", "inv");
        b.HasKey(x => x.Id);
        b.HasIndex(x => x.BinId);
        b.HasOne<WarehouseBin>().WithMany().HasForeignKey(x => x.BinId).OnDelete(DeleteBehavior.NoAction);
        InventoryConfiguration.Audit(b);
        b.Property(x => x.InventoryStatus).HasMaxLength(30).IsRequired();
        b.Property(x => x.TransactionType).HasMaxLength(30).IsRequired();
        b.Property(x => x.Quantity).HasPrecision(18,4);
        b.Property(x => x.UnitCost).HasPrecision(18,4);
        b.Property(x => x.Remarks).HasMaxLength(1000);
        b.HasIndex(x => new { x.ProductSkuId, x.WarehouseLocationId, x.InventoryLotId, x.OccurredAt });
        b.HasIndex(x => new { x.OpeningBalanceItemId, x.InventoryStatus }).IsUnique().HasFilter("[TransactionType] = N'OpeningBalance' AND [OpeningBalanceItemId] IS NOT NULL");
        b.HasIndex(x => new { x.OpeningBalanceItemId, x.InventoryStatus }, "UX_InventoryTransaction_ReceiveSource").HasDatabaseName("UX_InventoryTransaction_ReceiveSource").IsUnique().HasFilter("[TransactionType] = N'Receive' AND [OpeningBalanceItemId] IS NOT NULL");
        b.HasIndex(x => x.ReversalOfTransactionId).IsUnique().HasFilter("[ReversalOfTransactionId] IS NOT NULL");
        b.HasOne<ProductSku>().WithMany().HasForeignKey(x => x.ProductSkuId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.WarehouseLocationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventoryLot>().WithMany().HasForeignKey(x => new { x.ProductSkuId, x.InventoryLotId }).HasPrincipalKey(x => new { x.ProductSkuId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<OpeningBalanceBatch>().WithMany().HasForeignKey(x => x.OpeningBalanceBatchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<OpeningBalanceItem>().WithMany().HasForeignKey(x => x.OpeningBalanceItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InventoryTransaction>().WithMany().HasForeignKey(x => x.ReversalOfTransactionId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable("InventoryTransaction", "inv", t => {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_InventoryTransaction_Status", InventoryConfiguration.Codes("InventoryStatus", InventoryCodes.InventoryStatuses));
            t.HasCheckConstraint("CK_InventoryTransaction_Type", InventoryConfiguration.Codes("TransactionType", InventoryCodes.TransactionTypes));
            t.HasCheckConstraint("CK_InventoryTransaction_Reversal", "([TransactionType]=N'Reversal' AND [ReversalOfTransactionId] IS NOT NULL AND [Quantity]<>0) OR ([TransactionType]<>N'Reversal' AND [ReversalOfTransactionId] IS NULL AND [Quantity]<>0)");
        });
    }
}
