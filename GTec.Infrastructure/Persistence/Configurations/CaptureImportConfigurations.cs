using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GTec.Infrastructure.Persistence.Configurations;
public sealed class CaptureImportBatchConfiguration : IEntityTypeConfiguration<CaptureImportBatch>
{
 public void Configure(EntityTypeBuilder<CaptureImportBatch> b) {
  b.ToTable("CaptureImportBatch","inv");b.HasKey(x=>x.Id);b.Property(x=>x.RowVersion).IsRowVersion();
  b.Property(x=>x.SourceType).HasMaxLength(40);b.Property(x=>x.Status).HasMaxLength(20);b.Property(x=>x.UploadedBy).HasMaxLength(450);b.Property(x=>x.ReviewedBy).HasMaxLength(450);b.Property(x=>x.ErrorCode).HasMaxLength(80);b.Property(x=>x.ErrorMessage).HasMaxLength(2000);
  b.Property(x=>x.DataJson).HasColumnType("nvarchar(max)");b.Property(x=>x.UpdatedBy).HasMaxLength(450);
  b.HasIndex(x=>x.SessionId).IsUnique().HasFilter("[SourceType] = N'Excel' AND [SessionId] IS NOT NULL").HasDatabaseName("UX_CaptureImportBatch_ExcelSession");
  b.HasIndex(x=>new{x.UploadedBy,x.UploadedAt});b.HasOne<InventoryCaptureSession>().WithMany().HasForeignKey(x=>x.SessionId).OnDelete(DeleteBehavior.NoAction);
 }
}
public sealed class CaptureImportFileConfiguration : IEntityTypeConfiguration<CaptureImportFile>
{
 public void Configure(EntityTypeBuilder<CaptureImportFile> b) {
  b.ToTable("CaptureImportFile","inv");b.HasKey(x=>x.Id);b.Property(x=>x.RowVersion).IsRowVersion();b.Property(x=>x.OriginalFilename).HasMaxLength(255);b.Property(x=>x.ContentType).HasMaxLength(100);b.Property(x=>x.FileHash).HasMaxLength(64);
  b.HasIndex(x=>x.FileHash).HasDatabaseName("IX_CaptureImportFile_FileHash");
  b.HasIndex(x=>x.BatchId);b.HasOne<CaptureImportBatch>().WithMany().HasForeignKey(x=>x.BatchId).OnDelete(DeleteBehavior.NoAction);b.HasOne<FileMaster>().WithMany().HasForeignKey(x=>x.FileMasterId).OnDelete(DeleteBehavior.NoAction);
 }
}
public sealed class CaptureImportPageConfiguration : IEntityTypeConfiguration<CaptureImportPage>
{
 public void Configure(EntityTypeBuilder<CaptureImportPage> b) {
  b.ToTable("CaptureImportPage","inv");b.HasKey(x=>x.Id);b.Property(x=>x.RowVersion).IsRowVersion();b.Property(x=>x.Status).HasMaxLength(20);b.HasIndex(x=>new{x.FileId,x.PageNo}).IsUnique();
  b.HasOne<CaptureImportFile>().WithMany().HasForeignKey(x=>x.FileId).OnDelete(DeleteBehavior.NoAction);b.HasOne<InventoryCapturePhoto>().WithMany().HasForeignKey(x=>x.PhotoId).OnDelete(DeleteBehavior.NoAction);
  b.HasOne<InventoryCaptureAiExecution>().WithMany().HasForeignKey(x=>x.ExecutionId).OnDelete(DeleteBehavior.NoAction);b.HasOne<InventoryCaptureSession>().WithMany().HasForeignKey(x=>x.SessionId).OnDelete(DeleteBehavior.NoAction);
  b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x=>x.LocationId).OnDelete(DeleteBehavior.NoAction);b.HasIndex(x=>x.BinId);b.HasOne<WarehouseBin>().WithMany().HasForeignKey(x=>x.BinId).OnDelete(DeleteBehavior.NoAction);
 }
}
public sealed class CaptureImportRowConfiguration : IEntityTypeConfiguration<CaptureImportRow>
{
 public void Configure(EntityTypeBuilder<CaptureImportRow> b) {
  b.ToTable("CaptureImportRow","inv");b.HasKey(x=>x.Id);b.Property(x=>x.RowVersion).IsRowVersion();b.Property(x=>x.ItemName).HasMaxLength(200);b.Property(x=>x.Quantity).HasPrecision(18,4);b.Property(x=>x.Confidence).HasPrecision(5,4);b.Property(x=>x.ConfirmedBy).HasMaxLength(450);
  b.HasIndex(x=>new{x.PageId,x.RowNo}).IsUnique();b.HasIndex(x=>x.DraftId).IsUnique().HasFilter("[DraftId] IS NOT NULL");
  b.HasOne<CaptureImportPage>().WithMany().HasForeignKey(x=>x.PageId).OnDelete(DeleteBehavior.NoAction);b.HasOne<InventoryCaptureDraft>().WithMany().HasForeignKey(x=>x.DraftId).OnDelete(DeleteBehavior.NoAction);
  b.HasOne<ProductSku>().WithMany().HasForeignKey(x=>x.ItemId).OnDelete(DeleteBehavior.NoAction);b.HasOne<Unit>().WithMany().HasForeignKey(x=>x.UnitId).OnDelete(DeleteBehavior.NoAction);
  b.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x=>x.LocationId).OnDelete(DeleteBehavior.NoAction);b.HasIndex(x=>x.BinId);b.HasOne<WarehouseBin>().WithMany().HasForeignKey(x=>x.BinId).OnDelete(DeleteBehavior.NoAction);
 }
}
public sealed class CaptureAiGroupingOperationConfiguration : IEntityTypeConfiguration<CaptureAiGroupingOperation>
{
 public void Configure(EntityTypeBuilder<CaptureAiGroupingOperation> b) {
  b.ToTable("CaptureAiGroupingOperation","inv");b.HasKey(x=>x.Id);b.Property(x=>x.RowVersion).IsRowVersion();b.Property(x=>x.CreatedBy).HasMaxLength(450);b.HasIndex(x=>x.OperationId).IsUnique();
  b.HasOne<InventoryCaptureAiExecution>().WithMany().HasForeignKey(x=>x.ExecutionId).OnDelete(DeleteBehavior.NoAction);
 }
}
public sealed class CaptureAiGroupingMemberConfiguration : IEntityTypeConfiguration<CaptureAiGroupingMember>
{
 public void Configure(EntityTypeBuilder<CaptureAiGroupingMember> b) {
  b.ToTable("CaptureAiGroupingMember","inv");b.HasKey(x=>x.Id);b.Property(x=>x.RowVersion).IsRowVersion();b.Property(x=>x.DraftVersion).HasMaxLength(24);b.Property(x=>x.GroupKey).HasMaxLength(80);b.Property(x=>x.GroupType).HasMaxLength(40);b.Property(x=>x.SuggestedItem).HasMaxLength(200);b.Property(x=>x.Reason).HasMaxLength(2000);b.Property(x=>x.Decision).HasMaxLength(20);b.Property(x=>x.Confidence).HasPrecision(5,4);
  b.HasIndex(x=>new{x.OperationId,x.DraftId}).IsUnique();b.HasOne<CaptureAiGroupingOperation>().WithMany().HasForeignKey(x=>x.OperationId).OnDelete(DeleteBehavior.NoAction);b.HasOne<InventoryCaptureDraft>().WithMany().HasForeignKey(x=>x.DraftId).OnDelete(DeleteBehavior.NoAction);
 }
}
