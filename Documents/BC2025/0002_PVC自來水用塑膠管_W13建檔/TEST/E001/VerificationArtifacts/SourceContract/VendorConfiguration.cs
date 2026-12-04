using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class VendorConfiguration : IEntityTypeConfiguration<Vendor>
    {
        public void Configure(EntityTypeBuilder<Vendor> builder)
        {
            builder.ToTable("Vendor", "org");

            builder.HasKey(v => v.Id);

            builder.Property(v => v.VendorCode)
                   .HasMaxLength(50);

            builder.Property(v => v.VendorName)
                   .IsRequired()
                   .HasMaxLength(200);

            builder.Property(v => v.ShortName)
                   .IsRequired()
                   .HasMaxLength(100);

            builder.Property(v => v.VendorNameEn)
                   .HasMaxLength(200);

            builder.Property(v => v.TaxIdNumber)
                   .HasMaxLength(20);

            builder.Property(v => v.BranchName)
                   .HasMaxLength(100);

            builder.Property(v => v.Website)
                   .HasMaxLength(200);

            builder.Property(v => v.PostalCode)
                   .HasMaxLength(20);

            builder.Property(v => v.Address)
                   .HasMaxLength(300);

            builder.Property(v => v.Phone)
                   .HasMaxLength(50);

            builder.Property(v => v.Fax)
                   .HasMaxLength(50);

            builder.Property(v => v.Email)
                   .HasMaxLength(100);

            builder.Property(v => v.Description)
                   .HasMaxLength(500);

            builder.Property(v => v.SortOrder)
                   .HasDefaultValue(0);

            builder.Property(v => v.IsActive)
                   .HasDefaultValue(true);

            builder.Property(v => v.CreatedAt)
                   .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(v => v.UpdatedAt)
                   .IsRequired(false);

            builder.HasIndex(v => v.VendorCode)
                   .IsUnique()
                   .HasFilter("[VendorCode] IS NOT NULL AND [VendorCode] <> N''")
                   .HasDatabaseName("UX_Vendor_VendorCode");

            builder.HasIndex(v => v.TaxIdNumber)
                   .IsUnique()
                   .HasFilter("[TaxIdNumber] IS NOT NULL AND [TaxIdNumber] <> N''")
                   .HasDatabaseName("UX_Vendor_TaxIdNumber");

            builder.HasMany(v => v.Contacts)
                   .WithOne(c => c.Vendor)
                   .HasForeignKey(c => c.VendorId)
                   .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(v => v.Categories)
                   .WithOne(c => c.Vendor)
                   .HasForeignKey(c => c.VendorId)
                   .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
