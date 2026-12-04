using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public sealed class ProductSkuPhotoConfiguration : IEntityTypeConfiguration<ProductSkuPhoto>
{
    public void Configure(EntityTypeBuilder<ProductSkuPhoto> b)
    {
        b.ToTable("ProductSkuPhoto", "prd", t => t.HasTrigger("TR_ProductSkuPhoto_ActiveLimit"));
        b.HasKey(x => x.Id);
        b.Property(x => x.PhotoType).HasMaxLength(20);
        b.Property(x => x.Caption).HasMaxLength(500);
        b.Property(x => x.CreatedBy).HasMaxLength(450);
        b.Property(x => x.UpdatedBy).HasMaxLength(450);
        b.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasOne(x => x.ProductSku).WithMany().HasForeignKey(x => x.ProductSkuId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.FileMaster).WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ProductSkuId, x.SortOrder, x.Id }).HasDatabaseName("IX_ProductSkuPhoto_Read");
        b.HasIndex(x => x.ProductSkuId).IsUnique().HasFilter("[IsActive] = 1 AND [IsPrimary] = 1")
            .HasDatabaseName("UX_ProductSkuPhoto_ActivePrimary");
    }
}
