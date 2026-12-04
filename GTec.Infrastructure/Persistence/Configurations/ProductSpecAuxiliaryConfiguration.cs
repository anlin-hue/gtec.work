using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public class ProductSpecAuxiliaryConfiguration : IEntityTypeConfiguration<ProductSpecAuxiliary>
{
    public void Configure(EntityTypeBuilder<ProductSpecAuxiliary> b)
    {
        b.ToTable("ProductSpec_Auxiliary", "prd"); b.HasKey(x => x.ProductSkuId);
        b.Property(x => x.Type).IsRequired().HasMaxLength(50);
        b.Property(x => x.Capacity).HasMaxLength(50);
        b.Property(x => x.Color).HasMaxLength(20);
        b.HasOne(x => x.ProductSku).WithOne().HasForeignKey<ProductSpecAuxiliary>(x => x.ProductSkuId).OnDelete(DeleteBehavior.Cascade);
    }
}
