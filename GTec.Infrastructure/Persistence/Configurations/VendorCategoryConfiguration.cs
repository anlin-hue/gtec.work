using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class VendorCategoryConfiguration : IEntityTypeConfiguration<VendorCategory>
    {
        public void Configure(EntityTypeBuilder<VendorCategory> builder)
        {
            builder.ToTable("VendorCategory", "org");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.VendorId)
                   .IsRequired();

            builder.Property(x => x.CategoryCodeId)
                   .IsRequired();

            builder.Property(x => x.IsPrimary)
                   .HasDefaultValue(false);

            builder.Property(x => x.Remark)
                   .HasMaxLength(500);

            builder.Property(x => x.SortOrder)
                   .HasDefaultValue(0);

            builder.Property(x => x.IsActive)
                   .HasDefaultValue(true);

            builder.Property(x => x.CreatedAt)
                   .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedAt)
                   .IsRequired(false);

            builder.HasIndex(x => x.VendorId)
                   .HasDatabaseName("IX_VendorCategory_VendorId");

            builder.HasIndex(x => x.CategoryCodeId)
                   .HasDatabaseName("IX_VendorCategory_CategoryCodeId");

            builder.HasIndex(x => new { x.VendorId, x.CategoryCodeId })
                   .IsUnique()
                   .HasDatabaseName("UX_VendorCategory_VendorId_CategoryCodeId");

            builder.HasIndex(x => new { x.VendorId, x.IsPrimary })
                   .HasDatabaseName("IX_VendorCategory_VendorId_IsPrimary");

            builder.HasOne(x => x.Vendor)
                   .WithMany(x => x.Categories)
                   .HasForeignKey(x => x.VendorId)
                   .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.CategoryCode)
                   .WithMany()
                   .HasForeignKey(x => x.CategoryCodeId)
                   .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
