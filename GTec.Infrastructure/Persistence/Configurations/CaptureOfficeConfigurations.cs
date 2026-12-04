using GTec.Domain.Entities;
using GTec.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GTec.Infrastructure.Persistence.Configurations;
public sealed class CaptureSavedFilterConfiguration : IEntityTypeConfiguration<CaptureSavedFilter>
{
 public void Configure(EntityTypeBuilder<CaptureSavedFilter> b) {
  b.ToTable("CaptureSavedFilter","inv"); b.HasKey(x=>x.Id); b.Property(x=>x.UserId).HasMaxLength(450); b.Property(x=>x.Name).HasMaxLength(120); b.Property(x=>x.FilterJson).IsRequired(); b.Property(x=>x.RowVersion).IsRowVersion();
  b.HasIndex(x=>new{x.UserId,x.Name}).IsUnique(); b.HasIndex(x=>x.UserId).IsUnique().HasFilter("[IsDefault] = 1"); b.HasOne<User>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.NoAction);
 }
}
public sealed class CaptureDraftRelationConfiguration : IEntityTypeConfiguration<CaptureDraftRelation>
{
 public void Configure(EntityTypeBuilder<CaptureDraftRelation> b) {
  b.ToTable("CaptureDraftRelation","inv"); b.HasKey(x=>x.Id); b.Property(x=>x.RelationType).HasMaxLength(10); b.Property(x=>x.CreatedBy).HasMaxLength(450);
  b.HasIndex(x=>new{x.SourceDraftId,x.TargetDraftId,x.RelationType}).IsUnique(); b.HasIndex(x=>x.OperationId); b.HasIndex(x=>x.TargetDraftId);
  b.HasOne<InventoryCaptureDraft>().WithMany().HasForeignKey(x=>x.SourceDraftId).OnDelete(DeleteBehavior.NoAction); b.HasOne<InventoryCaptureDraft>().WithMany().HasForeignKey(x=>x.TargetDraftId).OnDelete(DeleteBehavior.NoAction);
 }
}
public sealed class CaptureOfficeSnapshotConfiguration : IEntityTypeConfiguration<CaptureOfficeSnapshot>
{
 public void Configure(EntityTypeBuilder<CaptureOfficeSnapshot> b) {
  b.ToTable("CaptureOfficeSnapshot","inv"); b.HasKey(x=>x.DraftId); b.Property(x=>x.DraftId).ValueGeneratedNever(); b.Property(x=>x.FieldJson).IsRequired(); b.Property(x=>x.CreatedBy).HasMaxLength(450);
  b.HasOne<InventoryCaptureDraft>().WithMany().HasForeignKey(x=>x.DraftId).OnDelete(DeleteBehavior.NoAction);
 }
}
