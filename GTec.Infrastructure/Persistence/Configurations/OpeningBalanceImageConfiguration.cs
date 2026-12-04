using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GTec.Infrastructure.Persistence.Configurations;
public sealed class OpeningBalanceImageConfiguration:IEntityTypeConfiguration<OpeningBalanceImage>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceImage> b)
    {
        b.ToTable("OpeningBalanceImage","inv",t=>t.HasCheckConstraint("CK_OpeningBalanceImage_Status","[Status] IN (N'PendingUpload',N'PendingRecognition',N'Recognizing',N'Recognized',N'NeedsReview',N'Imported')"));
        b.HasKey(x=>x.Id);b.Property(x=>x.Status).HasMaxLength(30).IsRequired();
        b.Property(x=>x.ClientUploadId).HasMaxLength(32);b.Property(x=>x.ContentSha256).HasMaxLength(64);
        b.HasIndex(x=>x.ClientUploadId).IsUnique().HasFilter("[ClientUploadId] IS NOT NULL");
        b.Property(x=>x.RecognitionToken).HasMaxLength(32);b.Property(x=>x.RecognitionError).HasMaxLength(500);
        b.Property(x=>x.Provider).HasMaxLength(50);b.Property(x=>x.Model).HasMaxLength(120);
        b.Property(x=>x.ImportedBy).HasMaxLength(450);b.Property(x=>x.RowVersion).IsRowVersion();InventoryConfiguration.Audit(b);
        b.HasOne<OpeningBalanceBatch>().WithMany().HasForeignKey(x=>x.OpeningBalanceBatchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<FileMaster>().WithMany().HasForeignKey(x=>x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x=>x.FileMasterId).IsUnique();b.HasIndex(x=>new{x.OpeningBalanceBatchId,x.SortOrder}).IsUnique();
        b.HasIndex(x=>new{x.Status,x.RecognitionExpiresAt});
    }
}
public sealed class OpeningBalanceImageCandidateConfiguration:IEntityTypeConfiguration<OpeningBalanceImageCandidate>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceImageCandidate> b)
    {
        b.ToTable("OpeningBalanceImageCandidate","inv",t=>t.HasCheckConstraint("CK_OpeningBalanceImageCandidate_Confidence","[Confidence] IS NULL OR ([Confidence] >= 0 AND [Confidence] <= 1)"));
        b.HasKey(x=>x.Id);
        foreach(var name in new[]{"Sku","Warehouse","Location","Lot"})b.Property<string>(name).HasMaxLength(200);
        b.Property(x=>x.ItemName).HasMaxLength(500);b.Property(x=>x.Specification).HasMaxLength(1000);
        foreach(var name in new[]{"Quantity","Unit","Cost","Serial"})b.Property<string>(name).HasMaxLength(100);
        b.Property(x=>x.Remark).HasMaxLength(1000);b.Property(x=>x.RecognitionNote).HasMaxLength(1000);
        b.Property(x=>x.Confidence).HasPrecision(5,4);b.Property(x=>x.RowVersion).IsRowVersion();InventoryConfiguration.Audit(b);
        b.HasOne<OpeningBalanceImage>().WithMany().HasForeignKey(x=>x.OpeningBalanceImageId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<OpeningBalanceItem>().WithMany().HasForeignKey(x=>x.OpeningBalanceItemId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x=>new{x.OpeningBalanceImageId,x.SourceSequence}).IsUnique();
        b.HasIndex(x=>x.OpeningBalanceItemId).IsUnique().HasFilter("[OpeningBalanceItemId] IS NOT NULL");
    }
}
