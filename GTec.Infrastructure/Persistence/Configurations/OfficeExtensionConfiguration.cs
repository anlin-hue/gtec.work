using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;
public class OfficeExtensionConfiguration : IEntityTypeConfiguration<OfficeExtension>
{
    public void Configure(EntityTypeBuilder<OfficeExtension> b)
    {
        b.ToTable("OfficeExtension", "org"); b.HasKey(x => x.Id);
        b.Property(x => x.ExtensionNo).IsRequired().HasMaxLength(20); b.Property(x => x.DisplayName).HasMaxLength(100);
        b.Property(x => x.Description).HasMaxLength(300); b.Property(x => x.SeatLabel).HasMaxLength(100);
        b.HasIndex(x => new { x.OfficeId, x.ExtensionNo }).IsUnique().HasDatabaseName("UX_OfficeExtension_OfficeId_ExtensionNo");
    }
}
