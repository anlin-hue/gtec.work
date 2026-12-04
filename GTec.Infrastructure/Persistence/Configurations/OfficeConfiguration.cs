using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;
public class OfficeConfiguration : IEntityTypeConfiguration<Office>
{
    public void Configure(EntityTypeBuilder<Office> b)
    {
        b.ToTable("Office", "org"); b.HasKey(x => x.Id);
        b.Property(x => x.OfficeCode).IsRequired().HasMaxLength(20);
        b.Property(x => x.OfficeName).IsRequired().HasMaxLength(100);
        b.Property(x => x.LocationName).HasMaxLength(100); b.Property(x => x.Phone).HasMaxLength(50); b.Property(x => x.Fax).HasMaxLength(50);
        b.Property(x => x.PostalCode).HasMaxLength(20); b.Property(x => x.Address).HasMaxLength(300);
    }
}
