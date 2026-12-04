using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GTec.Infrastructure.Persistence.Configurations;
public sealed class OpeningBalanceExcelImportConfiguration:IEntityTypeConfiguration<OpeningBalanceExcelImport>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceExcelImport> b)
    {
        b.ToTable("OpeningBalanceExcelImport","inv",t=>t.HasCheckConstraint("CK_OpeningBalanceExcelImport_Status","[Status] IN (N'Uploaded',N'Preview',N'Completed')"));
        b.HasKey(x=>x.Id);
        b.Property(x=>x.SessionKey).HasMaxLength(32).IsRequired();
        b.Property(x=>x.OriginalFileName).HasMaxLength(200).IsRequired();
        b.Property(x=>x.WorksheetName).HasMaxLength(128);
        b.Property(x=>x.Status).HasMaxLength(20).IsRequired().HasDefaultValue("Uploaded");
        b.Property(x=>x.Revision).HasDefaultValue(0);
        b.Property(x=>x.RowVersion).IsRowVersion();
        InventoryConfiguration.Audit(b);
        b.Property(x=>x.CreatedBy).IsRequired();
        b.HasOne<OpeningBalanceBatch>().WithMany().HasForeignKey(x=>x.OpeningBalanceBatchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<OpeningBalanceSourceDocument>().WithMany().HasForeignKey(x=>x.SourceDocumentId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x=>x.SessionKey).IsUnique();
        b.HasIndex(x=>new{x.OpeningBalanceBatchId,x.CreatedAt});
        b.HasIndex(x=>x.ExpiresAt);
    }
}
