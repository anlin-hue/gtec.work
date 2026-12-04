using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public sealed class OpeningBalanceSourceDocumentConfiguration : IEntityTypeConfiguration<OpeningBalanceSourceDocument>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceSourceDocument> builder)
    {
        builder.ToTable("OpeningBalanceSourceDocument", "inv");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ContentSha256).HasMaxLength(64).IsUnicode(false);
        builder.Property(x => x.DocumentType).HasMaxLength(12).IsUnicode(false);
        builder.Property(x => x.CreatedBy).HasMaxLength(450);
        builder.Property(x => x.ParseStatus).HasMaxLength(20).IsUnicode(false);
        builder.Property(x => x.ParseError).HasMaxLength(500);
        builder.HasOne<OpeningBalanceBatch>().WithMany().HasForeignKey(x => x.OpeningBalanceBatchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FileMaster>().WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.FileMasterId).IsUnique();
        builder.HasIndex(x => new { x.OpeningBalanceBatchId, x.ContentSha256 });
    }
}

public sealed class OpeningBalanceSourceRowConfiguration : IEntityTypeConfiguration<OpeningBalanceSourceRow>
{
    public void Configure(EntityTypeBuilder<OpeningBalanceSourceRow> builder)
    {
        builder.ToTable("OpeningBalanceSourceRow", "inv");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.WorksheetName).HasMaxLength(128);
        builder.HasOne<OpeningBalanceSourceDocument>().WithMany().HasForeignKey(x => x.SourceDocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OpeningBalanceItem>().WithMany().HasForeignKey(x => x.OpeningBalanceItemId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.OpeningBalanceItemId).IsUnique();
    }
}
