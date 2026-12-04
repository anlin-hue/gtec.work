using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class CompanyConfiguration : IEntityTypeConfiguration<Company>
    {
        public void Configure(EntityTypeBuilder<Company> builder)
        {
            builder.ToTable("Company", "org");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.CompanyCode)
                .IsRequired()
                .HasMaxLength(20);

            builder.Property(x => x.CompanyName)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.CompanyNameEn)
                .HasMaxLength(150);

            builder.Property(x => x.TaxId)
                .HasMaxLength(20);

            builder.Property(x => x.Phone)
                .HasMaxLength(50);

            builder.Property(x => x.Fax)
                .HasMaxLength(50);

            builder.Property(x => x.Email)
                .HasMaxLength(100);

            builder.Property(x => x.Website)
                .HasMaxLength(200);

            builder.Property(x => x.Address)
                .HasMaxLength(300);

            builder.Property(x => x.SortOrder)
                .HasDefaultValue(0);

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => x.CompanyCode)
                .IsUnique()
                .HasDatabaseName("UX_Company_CompanyCode");

            builder.HasIndex(x => x.TaxId)
                .IsUnique()
                .HasFilter("[TaxId] IS NOT NULL AND [TaxId] <> N''")
                .HasDatabaseName("UX_Company_TaxId");

            builder.HasIndex(x => x.CompanyName)
                .HasDatabaseName("IX_Company_CompanyName");

            builder.HasIndex(x => new { x.IsActive, x.SortOrder })
                .HasDatabaseName("IX_Company_IsActive_SortOrder");
        }
    }
}
