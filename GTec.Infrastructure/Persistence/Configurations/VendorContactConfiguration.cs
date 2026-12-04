using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class VendorContactConfiguration : IEntityTypeConfiguration<VendorContact>
    {
        public void Configure(EntityTypeBuilder<VendorContact> builder)
        {
            builder.ToTable("VendorContact", "org");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.VendorId)
                   .IsRequired();

            builder.Property(x => x.ContactName)
                   .IsRequired()
                   .HasMaxLength(100);

            builder.Property(x => x.ContactNameEn)
                   .HasMaxLength(100);

            builder.Property(x => x.DepartmentName)
                   .HasMaxLength(100);

            builder.Property(x => x.JobTitle)
                   .HasMaxLength(100);

            builder.Property(x => x.RoleName)
                   .HasMaxLength(100);

            builder.Property(x => x.Phone)
                   .HasMaxLength(50);

            builder.Property(x => x.PhoneExtension)
                   .HasMaxLength(20);

            builder.Property(x => x.Mobile)
                   .HasMaxLength(50);

            builder.Property(x => x.Fax)
                   .HasMaxLength(50);

            builder.Property(x => x.Email)
                   .HasMaxLength(100);

            builder.Property(x => x.IsPrimary)
                   .HasDefaultValue(false);

            builder.Property(x => x.IsActive)
                   .HasDefaultValue(true);

            builder.Property(x => x.Remark)
                   .HasMaxLength(500);

            builder.Property(x => x.SortOrder)
                   .HasDefaultValue(0);

            builder.Property(x => x.CreatedAt)
                   .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedAt)
                   .IsRequired(false);

            builder.HasIndex(x => x.VendorId)
                   .HasDatabaseName("IX_VendorContact_VendorId");

            builder.HasIndex(x => new { x.VendorId, x.IsPrimary })
                   .HasDatabaseName("IX_VendorContact_VendorId_IsPrimary");
        }
    }
}
