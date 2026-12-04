using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GTec.Infrastructure.Persistence.Configurations;
public sealed class InventoryCaptureAiExecutionConfiguration : IEntityTypeConfiguration<InventoryCaptureAiExecution>
{
    public void Configure(EntityTypeBuilder<InventoryCaptureAiExecution> b)
    {
        b.ToTable("InventoryCaptureAiExecution", "inv"); b.HasKey(x => x.Id);
        b.Property(x => x.Purpose).HasMaxLength(20).IsRequired();
        b.HasIndex(x => new { x.OperationId, x.StartedAt });
        b.HasIndex(x => new { x.ImportPageId, x.StartedAt });
        b.HasIndex(x => x.ImportPageId).IsUnique().HasFilter("[Status] = N'Running' AND [ImportPageId] IS NOT NULL").HasDatabaseName("UX_CaptureAi_RunningPage");
        b.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
        b.Property(x => x.Provider).HasMaxLength(40).IsRequired(); b.Property(x => x.Model).HasMaxLength(200).IsRequired();
        b.Property(x => x.Status).HasMaxLength(20).IsRequired(); b.Property(x => x.Stage).HasMaxLength(40).IsRequired();
        b.Property(x => x.DraftVersion).HasMaxLength(24).IsRequired();
        b.Property(x => x.PhotoSnapshotJson).IsRequired(); b.Property(x => x.ErrorCode).HasMaxLength(80);
        b.Property(x => x.ProviderRequestId).HasMaxLength(200); b.Property(x => x.CostUsd).HasPrecision(18, 8);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => x.ClientRequestId).IsUnique();
        b.HasIndex(x => x.DraftId).IsUnique().HasFilter("[Status] = N'Running' AND [DraftId] IS NOT NULL").HasDatabaseName("UX_CaptureAi_RunningDraft");
        b.HasIndex(x => new { x.DraftId, x.StartedAt });
        b.HasOne<CaptureImportPage>().WithMany().HasForeignKey(x => x.ImportPageId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<InventoryCaptureDraft>().WithMany().HasForeignKey(x => x.DraftId).OnDelete(DeleteBehavior.NoAction);
        b.HasOne<InventoryCaptureAiExecution>().WithMany().HasForeignKey(x => x.RetryOfId).OnDelete(DeleteBehavior.NoAction);
    }
}
