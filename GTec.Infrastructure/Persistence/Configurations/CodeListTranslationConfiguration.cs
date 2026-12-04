using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GTec.Infrastructure.Persistence.Configurations;

public sealed class CodeListTranslationConfiguration : IEntityTypeConfiguration<CodeListTranslation>
{
    public void Configure(EntityTypeBuilder<CodeListTranslation> b)
    {
        b.ToTable("CodeListTranslation", "cmn");
        b.HasKey(x => x.Id).HasName("PK_CodeListTranslation");
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Culture).IsRequired().HasMaxLength(20);
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Description).HasMaxLength(255);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => new { x.CodeListId, x.Culture }).IsUnique().HasDatabaseName("UX_CodeListTranslation_CodeListId_Culture");
        b.HasOne<CommonCode>().WithMany().HasForeignKey(x => x.CodeListId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_CodeListTranslation_CodeList");
    }
}
