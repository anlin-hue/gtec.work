using GTec.Domain.Entities;
using GTec.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public sealed class InventoryCaptureSessionConfiguration : IEntityTypeConfiguration<InventoryCaptureSession>
{
    public void Configure(EntityTypeBuilder<InventoryCaptureSession> b)
    {
        b.ToTable("InventoryCaptureSession", "inv", t => {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_InventoryCaptureSession_Status", "[StatusCode] COLLATE Latin1_General_100_BIN2 IN (N'Collecting',N'PendingReview',N'Reviewing',N'Completed',N'Archived')");
            t.HasCheckConstraint("CK_InventoryCaptureSession_Source", "[SourceType] COLLATE Latin1_General_100_BIN2 IN (N'PwaPhoto',N'PwaDirectReceive',N'OfficePhotoUpload',N'HandwrittenAiImport',N'Excel')");
            t.HasCheckConstraint("CK_InventoryCaptureSession_LocationSource", "[PrimaryLocationSourceType] COLLATE Latin1_General_100_BIN2 IN (N'FormalLocation',N'LocationCard',N'Note',N'None')");
            t.HasCheckConstraint("CK_InventoryCaptureSession_PrimaryLocation", "([PrimaryLocationSourceType]=N'None' AND [PrimaryWarehouseLocationId] IS NULL AND [PrimaryLocationCardId] IS NULL AND [PrimaryLocationNote] IS NULL) OR ([PrimaryLocationSourceType]=N'FormalLocation' AND [PrimaryWarehouseLocationId] IS NOT NULL AND [PrimaryLocationCardId] IS NULL AND [PrimaryLocationNote] IS NULL) OR ([PrimaryLocationSourceType]=N'LocationCard' AND [PrimaryLocationCardId] IS NOT NULL AND [PrimaryWarehouseLocationId] IS NULL AND [PrimaryLocationNote] IS NULL) OR ([PrimaryLocationSourceType]=N'Note' AND [PrimaryLocationNote] IS NOT NULL AND LEN(LTRIM(RTRIM([PrimaryLocationNote])))>0 AND [PrimaryWarehouseLocationId] IS NULL AND [PrimaryLocationCardId] IS NULL)");
            t.HasCheckConstraint("CK_InventoryCaptureSession_Order", "[NextCaptureOrder]>0");
            t.HasCheckConstraint("CK_InventoryCaptureSession_Name", "LEN(LTRIM(RTRIM([Name])))>0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.SessionCode).HasColumnType("nvarchar(80)").HasMaxLength(80).IsRequired();
        b.Property(x => x.Name).HasColumnType("nvarchar(200)").HasMaxLength(200).IsRequired();
        b.Property(x => x.IsNameManuallyEdited).HasColumnType("bit").IsRequired().HasDefaultValueSql("0");
        b.Property(x => x.StatusCode).HasColumnType("nvarchar(20)").HasMaxLength(20).IsRequired();
        b.Property(x => x.SourceType).HasColumnType("nvarchar(30)").HasMaxLength(30).IsRequired();
        b.Property(x => x.PrimaryLocationSourceType).HasColumnType("nvarchar(20)").HasMaxLength(20).IsRequired();
        b.Property(x => x.PrimaryWarehouseLocationId).HasColumnType("int");
        b.Property(x => x.PrimaryLocationCardId).HasColumnType("int");
        b.Property(x => x.PrimaryLocationNote).HasColumnType("nvarchar(1000)").HasMaxLength(1000);
        b.Property(x => x.ResponsibleUserId).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.LegacyOpeningBatchId).HasColumnType("int");
        b.Property(x => x.CurrentBinId).HasColumnType("int");
        b.Property(x => x.ActiveLocationCardId).HasColumnType("int");
        b.Property(x => x.IsLocationLocked).HasDefaultValue(false);
        b.HasIndex(x => x.CurrentBinId);
        b.HasIndex(x => new { x.Id, x.ActiveLocationCardId });
        b.HasOne<WarehouseBin>().WithMany().HasForeignKey(x => x.CurrentBinId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<InventoryCaptureLocationCard>().WithMany().HasForeignKey(x => new { x.Id, x.ActiveLocationCardId }).HasPrincipalKey(x => new { x.SessionId, x.Id }).OnDelete(DeleteBehavior.NoAction);
        b.Property(x => x.NextCaptureOrder).HasColumnType("int").IsRequired().HasDefaultValueSql("1");
        b.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.CreatedAt).HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.UpdatedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.UpdatedAt).HasColumnType("datetime2");
        b.Property(x => x.CompletedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.ArchivedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.ReopenedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.CompletedAt).HasColumnType("datetime2");
        b.Property(x => x.ArchivedAt).HasColumnType("datetime2");
        b.Property(x => x.ReopenedAt).HasColumnType("datetime2");
        b.Property(x => x.ReopenReason).HasColumnType("nvarchar(1000)").HasMaxLength(1000);
        b.Property(x => x.IsDeleted).HasColumnType("bit").IsRequired().HasDefaultValueSql("0");
        b.Property(x => x.DeletedAt).HasColumnType("datetime2");
        b.Property(x => x.DeletedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.RowVersion).HasColumnType("rowversion").IsRequired().IsRowVersion();
        b.HasIndex(x => x.SessionCode).HasDatabaseName("IX_InventoryCaptureSession_SessionCode_0").IsUnique();
        b.HasIndex(x => new { x.StatusCode, x.UpdatedAt }).HasDatabaseName("IX_InventoryCaptureSession_StatusCode_UpdatedAt_1");
        b.HasIndex(x => new { x.ResponsibleUserId, x.StatusCode }).HasDatabaseName("IX_InventoryCaptureSession_ResponsibleUserId_StatusCode_2");
        b.HasIndex(x => x.CreatedAt).HasDatabaseName("IX_InventoryCaptureSession_CreatedAt_3");
        b.HasIndex(x => x.LegacyOpeningBatchId).HasDatabaseName("IX_InventoryCaptureSession_LegacyOpeningBatchId_4").IsUnique().HasFilter("[LegacyOpeningBatchId] IS NOT NULL");
        b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.PrimaryWarehouseLocationId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<OpeningBalanceBatch>().WithMany().HasForeignKey(x => x.LegacyOpeningBatchId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ResponsibleUserId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<InventoryCaptureLocationCard>().WithMany().HasForeignKey(x => new { x.Id, x.PrimaryLocationCardId }).HasPrincipalKey(x => new { x.SessionId, x.Id }).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class InventoryCaptureDraftConfiguration : IEntityTypeConfiguration<InventoryCaptureDraft>
{
    public void Configure(EntityTypeBuilder<InventoryCaptureDraft> b)
    {
        b.ToTable("InventoryCaptureDraft", "inv", t => {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_InventoryCaptureDraft_Status", "[StatusCode] COLLATE Latin1_General_100_BIN2 IN (N'Draft',N'AiProcessing',N'AiCompleted',N'PendingReview',N'Reviewed',N'Excluded',N'Converted',N'Deleted')");
            t.HasCheckConstraint("CK_InventoryCaptureDraft_Source", "[SourceType] COLLATE Latin1_General_100_BIN2 IN (N'PwaPhoto',N'PwaDirectReceive',N'OfficePhotoUpload',N'HandwrittenAiImport',N'Excel')");
            t.HasCheckConstraint("CK_InventoryCaptureDraft_Order", "[OriginalCaptureOrder]>0 AND [SortOrder]>0");
            t.HasCheckConstraint("CK_InventoryCaptureDraft_Location", "([WarehouseLocationId] IS NULL AND [BinId] IS NULL) OR [WarehouseId] IS NOT NULL");
            t.HasCheckConstraint("CK_InventoryCaptureDraft_Quantity", "[Quantity] IS NULL OR [Quantity]>=0");
            t.HasCheckConstraint("CK_InventoryCaptureDraft_Exclusion", "([StatusCode]=N'Excluded' AND [IsExcluded]=1 AND [ExcludedReason] IS NOT NULL AND LEN(LTRIM(RTRIM([ExcludedReason])))>0) OR ([StatusCode]<>N'Excluded' AND [IsExcluded]=0)");
            t.HasCheckConstraint("CK_InventoryCaptureDraft_Delete", "([StatusCode]=N'Deleted' AND [IsDeleted]=1 AND [DeletedAt] IS NOT NULL) OR ([StatusCode]<>N'Deleted' AND [IsDeleted]=0)");
            t.HasCheckConstraint("CK_InventoryCaptureDraft_Converted", "([StatusCode]=N'Converted' AND [ConvertedAt] IS NOT NULL AND [ConvertedBy] IS NOT NULL) OR ([StatusCode]<>N'Converted' AND [ConvertedAt] IS NULL AND [ConvertedBy] IS NULL)");
            t.HasCheckConstraint("CK_InventoryCaptureDraft_Gps", "([Latitude] IS NULL OR [Latitude] BETWEEN -90 AND 90) AND ([Longitude] IS NULL OR [Longitude] BETWEEN -180 AND 180) AND ([GpsAccuracy] IS NULL OR [GpsAccuracy]>=0)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.SessionId).HasColumnType("int").IsRequired();
        b.Property(x => x.StatusCode).HasColumnType("nvarchar(20)").HasMaxLength(20).IsRequired();
        b.Property(x => x.PreviousStatusCode).HasColumnType("nvarchar(20)").HasMaxLength(20);
        b.Property(x => x.DeletedFromStatusCode).HasColumnType("nvarchar(20)").HasMaxLength(20);
        b.Property(x => x.SortOrder).HasColumnType("int").IsRequired();
        b.Property(x => x.OriginalCaptureOrder).HasColumnType("int").IsRequired();
        b.Property(x => x.ResponsibleUserId).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.ItemId).HasColumnType("int");
        b.Property(x => x.WarehouseId).HasColumnType("int");
        b.Property(x => x.WarehouseLocationId).HasColumnType("int");
        b.Property(x => x.LocationCardId).HasColumnType("int");
        b.HasIndex(x => new { x.SessionId, x.LocationCardId });
        b.HasOne<InventoryCaptureLocationCard>().WithMany().HasForeignKey(x => new { x.SessionId, x.LocationCardId }).HasPrincipalKey(x => new { x.SessionId, x.Id }).OnDelete(DeleteBehavior.NoAction);
        b.Property(x => x.BinId).HasColumnType("int");
        b.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
        b.Property(x => x.UnitId).HasColumnType("int");
        b.Property(x => x.Specification).HasColumnType("nvarchar(1000)").HasMaxLength(1000);
        b.Property(x => x.Note).HasColumnType("nvarchar(2000)").HasMaxLength(2000);
        b.Property(x => x.SourceDataJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.CapturedBy).HasColumnType("nvarchar(450)").HasMaxLength(450).IsRequired();
        b.Property(x => x.CapturedAt).HasColumnType("datetime2").IsRequired();
        b.Property(x => x.Latitude).HasColumnType("decimal(10,7)");
        b.Property(x => x.Longitude).HasColumnType("decimal(10,7)");
        b.Property(x => x.GpsAccuracy).HasColumnType("decimal(12,3)");
        b.Property(x => x.SourceType).HasColumnType("nvarchar(30)").HasMaxLength(30).IsRequired();
        b.Property(x => x.IsExcluded).HasColumnType("bit").IsRequired().HasDefaultValueSql("0");
        b.Property(x => x.ExcludedReason).HasColumnType("nvarchar(1000)").HasMaxLength(1000);
        b.Property(x => x.ExcludedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.ExcludedAt).HasColumnType("datetime2");
        b.Property(x => x.IsDeleted).HasColumnType("bit").IsRequired().HasDefaultValueSql("0");
        b.Property(x => x.DeletedAt).HasColumnType("datetime2");
        b.Property(x => x.DeletedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.ConvertedAt).HasColumnType("datetime2");
        b.Property(x => x.ConvertedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.CreatedAt).HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.UpdatedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.UpdatedAt).HasColumnType("datetime2");
        b.Property(x => x.RowVersion).HasColumnType("rowversion").IsRequired().IsRowVersion();
        b.HasAlternateKey(x => new { x.SessionId, x.Id });
        b.HasIndex(x => new { x.SessionId, x.OriginalCaptureOrder }).HasDatabaseName("IX_InventoryCaptureDraft_SessionId_OriginalCaptureOrder_0").IsUnique();
        b.HasIndex(x => new { x.SessionId, x.StatusCode, x.SortOrder }).HasDatabaseName("IX_InventoryCaptureDraft_SessionId_StatusCode_SortOrder_1");
        b.HasIndex(x => new { x.ResponsibleUserId, x.StatusCode }).HasDatabaseName("IX_InventoryCaptureDraft_ResponsibleUserId_StatusCode_2");
        b.HasIndex(x => x.ItemId).HasDatabaseName("IX_InventoryCaptureDraft_ItemId_3");
        b.HasIndex(x => x.WarehouseLocationId).HasDatabaseName("IX_InventoryCaptureDraft_WarehouseLocationId_4");
        b.HasIndex(x => x.CapturedAt).HasDatabaseName("IX_InventoryCaptureDraft_CapturedAt_5");
        b.HasIndex(x => new { x.StatusCode, x.ConvertedAt }).HasDatabaseName("IX_InventoryCaptureDraft_StatusCode_ConvertedAt_6");
        b.HasOne<InventoryCaptureSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ResponsibleUserId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<ProductSku>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => new { x.WarehouseId, x.WarehouseLocationId }).HasPrincipalKey(x => new { x.WarehouseId, x.Id }).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => x.BinId);
        b.HasOne<WarehouseBin>().WithMany().HasForeignKey(x => x.BinId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<Unit>().WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class InventoryCapturePhotoConfiguration : IEntityTypeConfiguration<InventoryCapturePhoto>
{
    public void Configure(EntityTypeBuilder<InventoryCapturePhoto> b)
    {
        b.ToTable("InventoryCapturePhoto", "inv", t => {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_InventoryCapturePhoto_Type", "[PhotoType] COLLATE Latin1_General_100_BIN2 IN (N'ItemPhoto',N'LocationCard',N'HandwrittenForm',N'Other')");
            t.HasCheckConstraint("CK_InventoryCapturePhoto_Owner", "[SessionId] IS NOT NULL OR [DraftId] IS NOT NULL");
            t.HasCheckConstraint("CK_InventoryCapturePhoto_Size", "[FileSize]>0");
            t.HasCheckConstraint("CK_InventoryCapturePhoto_Sort", "[SortOrder]>0");
            t.HasCheckConstraint("CK_InventoryCapturePhoto_Gps", "([Latitude] IS NULL OR [Latitude] BETWEEN -90 AND 90) AND ([Longitude] IS NULL OR [Longitude] BETWEEN -180 AND 180) AND ([GpsAccuracy] IS NULL OR [GpsAccuracy]>=0)");
        });
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.SessionId, x.FileHash }).HasDatabaseName("IX_CapturePhoto_Session_Hash").HasFilter("[IsRemoved] = 0 AND [FileHash] IS NOT NULL");
        b.Property(x => x.SessionId).HasColumnType("int");
        b.Property(x => x.DraftId).HasColumnType("int");
        b.Property(x => x.FileMasterId).HasColumnType("int").IsRequired();
        b.Property(x => x.PhotoType).HasColumnType("nvarchar(30)").HasMaxLength(30).IsRequired();
        b.Property(x => x.OriginalStoragePath).HasColumnType("nvarchar(1000)").HasMaxLength(1000).IsRequired();
        b.Property(x => x.ProcessedStoragePath).HasColumnType("nvarchar(1000)").HasMaxLength(1000);
        b.Property(x => x.OriginalFilename).HasColumnType("nvarchar(255)").HasMaxLength(255).IsRequired();
        b.Property(x => x.ContentType).HasColumnType("nvarchar(100)").HasMaxLength(100).IsRequired();
        b.Property(x => x.FileSize).HasColumnType("bigint").IsRequired();
        b.Property(x => x.FileHash).HasColumnType("nvarchar(64)").HasMaxLength(64);
        b.Property(x => x.ClientUploadId).HasColumnType("nvarchar(64)").HasMaxLength(64);
        b.Property(x => x.CapturedAt).HasColumnType("datetime2");
        b.Property(x => x.Latitude).HasColumnType("decimal(10,7)");
        b.Property(x => x.Longitude).HasColumnType("decimal(10,7)");
        b.Property(x => x.GpsAccuracy).HasColumnType("decimal(12,3)");
        b.Property(x => x.ExifJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.SortOrder).HasColumnType("int").IsRequired();
        b.Property(x => x.IsRemoved).HasDefaultValue(false);
        b.Property(x => x.RemovedAt).HasColumnType("datetime2");
        b.Property(x => x.RemovedBy).HasMaxLength(450);
        b.Property(x => x.IsPrimary).HasColumnType("bit").IsRequired().HasDefaultValueSql("0");
        b.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)").HasMaxLength(450).IsRequired();
        b.Property(x => x.CreatedAt).HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => new { x.SessionId, x.SortOrder }).HasDatabaseName("IX_InventoryCapturePhoto_SessionId_SortOrder_0");
        b.HasIndex(x => new { x.DraftId, x.PhotoType }).HasDatabaseName("IX_InventoryCapturePhoto_DraftId_PhotoType_1");
        b.HasIndex(x => x.FileHash).HasDatabaseName("IX_InventoryCapturePhoto_FileHash_2").HasFilter("[FileHash] IS NOT NULL");
        b.HasIndex(x => x.ClientUploadId).HasDatabaseName("IX_InventoryCapturePhoto_ClientUploadId_3").IsUnique().HasFilter("[ClientUploadId] IS NOT NULL");
        b.HasIndex(x => x.DraftId).HasDatabaseName("IX_InventoryCapturePhoto_DraftId_4").IsUnique().HasFilter("[IsPrimary] = 1 AND [DraftId] IS NOT NULL");
        b.HasIndex(x => x.SessionId).HasDatabaseName("IX_InventoryCapturePhoto_SessionId_5").IsUnique().HasFilter("[IsPrimary] = 1 AND [DraftId] IS NULL AND [SessionId] IS NOT NULL");
        b.HasOne<InventoryCaptureSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<InventoryCaptureDraft>().WithMany().HasForeignKey(x => x.DraftId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<InventoryCaptureDraft>().WithMany().HasForeignKey(x => new { x.SessionId, x.DraftId }).HasPrincipalKey(x => new { x.SessionId, x.Id }).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<FileMaster>().WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class InventoryCaptureLocationCardConfiguration : IEntityTypeConfiguration<InventoryCaptureLocationCard>
{
    public void Configure(EntityTypeBuilder<InventoryCaptureLocationCard> b)
    {
        b.ToTable("InventoryCaptureLocationCard", "inv", t => {
            t.HasCheckConstraint("CK_InventoryCaptureLocationCard_EndSequence", "[EndSequence] IS NULL OR [EndSequence]>=[StartSequence]");
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_InventoryCaptureLocationCard_Segment", "[StartSequence]>0 AND [SegmentOrder]>0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.SessionId).HasColumnType("int").IsRequired();
        b.Property(x => x.PhotoId).HasColumnType("int").IsRequired();
        b.Property(x => x.Note).HasColumnType("nvarchar(1000)").HasMaxLength(1000);
        b.Property(x => x.EndSequence).HasColumnType("int");
        b.Property(x => x.StartSequence).HasColumnType("int").IsRequired();
        b.Property(x => x.SegmentOrder).HasColumnType("int").IsRequired();
        b.Property(x => x.SuggestedWarehouseLocationId).HasColumnType("int");
        b.Property(x => x.ConfirmedWarehouseLocationId).HasColumnType("int");
        b.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.CreatedAt).HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.UpdatedBy).HasColumnType("nvarchar(450)").HasMaxLength(450);
        b.Property(x => x.UpdatedAt).HasColumnType("datetime2");
        b.Property(x => x.RowVersion).HasColumnType("rowversion").IsRequired().IsRowVersion();
        b.HasAlternateKey(x => new { x.SessionId, x.Id });
        b.HasIndex(x => new { x.SessionId, x.SegmentOrder }).HasDatabaseName("IX_InventoryCaptureLocationCard_SessionId_SegmentOrder_0").IsUnique();
        b.HasIndex(x => x.PhotoId).HasDatabaseName("IX_InventoryCaptureLocationCard_PhotoId_1").IsUnique();
        b.HasIndex(x => new { x.SessionId, x.StartSequence }).HasDatabaseName("IX_InventoryCaptureLocationCard_SessionId_StartSequence_2");
        b.HasOne<InventoryCaptureSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<InventoryCapturePhoto>().WithMany().HasForeignKey(x => x.PhotoId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.SuggestedWarehouseLocationId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.ConfirmedWarehouseLocationId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class CaptureDraftFormalReceiveLinkConfiguration : IEntityTypeConfiguration<CaptureDraftFormalReceiveLink>
{
    public void Configure(EntityTypeBuilder<CaptureDraftFormalReceiveLink> b)
    {
        b.ToTable("CaptureDraftFormalReceiveLink", "inv", t => {
            t.UseSqlOutputClause(false);
            t.HasCheckConstraint("CK_CaptureDraftFormalReceiveLink_Source", "[SourceType] COLLATE Latin1_General_100_BIN2 IN (N'PwaPhoto',N'PwaDirectReceive',N'OfficePhotoUpload',N'HandwrittenAiImport')");
            t.HasCheckConstraint("CK_CaptureDraftFormalReceiveLink_Quantity", "[Quantity]>0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.DraftId).HasColumnType("int").IsRequired();
        b.Property(x => x.OpeningBalanceItemId).HasColumnType("int").IsRequired();
        b.Property(x => x.InventoryTransactionId).HasColumnType("int");
        b.Property(x => x.SourceType).HasColumnType("nvarchar(30)").HasMaxLength(30).IsRequired();
        b.Property(x => x.Quantity).HasColumnType("decimal(18,4)").IsRequired();
        b.Property(x => x.OperationId).HasColumnType("nvarchar(64)").HasMaxLength(64).IsRequired();
        b.Property(x => x.CreatedBy).HasColumnType("nvarchar(450)").HasMaxLength(450).IsRequired();
        b.Property(x => x.CreatedAt).HasColumnType("datetime2").IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => x.DraftId).HasDatabaseName("UX_CaptureDraftFormalReceiveLink_Draft").IsUnique();
        b.HasIndex(x => new { x.DraftId, x.OpeningBalanceItemId }).HasDatabaseName("IX_CaptureDraftFormalReceiveLink_DraftId_OpeningBalanceItemId_0").IsUnique();
        b.HasIndex(x => x.OpeningBalanceItemId).HasDatabaseName("IX_CaptureDraftFormalReceiveLink_OpeningBalanceItemId_1").IsUnique();
        b.HasIndex(x => x.InventoryTransactionId).HasDatabaseName("IX_CaptureDraftFormalReceiveLink_InventoryTransactionId_2").IsUnique().HasFilter("[InventoryTransactionId] IS NOT NULL");
        b.HasIndex(x => x.OperationId).HasDatabaseName("IX_CaptureDraftFormalReceiveLink_OperationId_3");
        b.HasOne<InventoryCaptureDraft>().WithMany().HasForeignKey(x => x.DraftId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<OpeningBalanceItem>().WithMany().HasForeignKey(x => x.OpeningBalanceItemId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<InventoryTransaction>().WithMany().HasForeignKey(x => x.InventoryTransactionId).OnDelete(DeleteBehavior.NoAction);
    }
}

