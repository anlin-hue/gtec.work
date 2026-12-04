using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GTec.Infrastructure.Persistence.Configurations;

public sealed class UnitTranslationConfiguration : IEntityTypeConfiguration<UnitTranslation>
{
    public void Configure(EntityTypeBuilder<UnitTranslation> b)
    {
        b.ToTable("UnitTranslation", "cmn");
        b.HasKey(x => x.Id).HasName("PK_UnitTranslation");
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.Culture).IsRequired().HasMaxLength(20);
        b.Property(x => x.UnitName).HasMaxLength(50).IsRequired();
        b.Property(x => x.DisplaySymbol).HasMaxLength(50);
        b.Property(x => x.Description).HasMaxLength(255);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.HasIndex(x => new { x.UnitId, x.Culture }).IsUnique().HasDatabaseName("UX_UnitTranslation_UnitId_Culture");
        b.HasOne<Unit>().WithMany().HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_UnitTranslation_Unit");
    }
}
