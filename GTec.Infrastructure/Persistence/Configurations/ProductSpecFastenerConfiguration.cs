using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public class ProductSpecFastenerConfiguration : IEntityTypeConfiguration<ProductSpecFastener>
{
    public void Configure(EntityTypeBuilder<ProductSpecFastener> b)
    {
        b.ToTable("ProductSpec_Fastener", "prd"); b.HasKey(x => x.ProductSkuId);
        b.Property(x => x.Type).IsRequired().HasMaxLength(50);
        b.Property(x => x.Size).IsRequired().HasMaxLength(50);
        b.Property(x => x.Length).HasMaxLength(50);
        b.Property(x => x.MaterialComposition).HasMaxLength(50);
        b.HasOne(x => x.ProductSku).WithOne().HasForeignKey<ProductSpecFastener>(x => x.ProductSkuId).OnDelete(DeleteBehavior.Cascade);
    }
}
