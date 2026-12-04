using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public class ProductSpecFlangeConfiguration : IEntityTypeConfiguration<ProductSpecFlange>
{
    public void Configure(EntityTypeBuilder<ProductSpecFlange> b)
    {
        b.ToTable("ProductSpec_Flange", "prd"); b.HasKey(x => x.ProductSkuId);
        b.Property(x => x.Size).IsRequired().HasMaxLength(50);
        b.Property(x => x.Standard).HasMaxLength(50);
        b.Property(x => x.Rating).HasMaxLength(50);
        b.Property(x => x.Type).HasMaxLength(50);
        b.Property(x => x.MaterialComposition).HasMaxLength(50);
        b.HasOne(x => x.ProductSku).WithOne().HasForeignKey<ProductSpecFlange>(x => x.ProductSkuId).OnDelete(DeleteBehavior.Cascade);
    }
}
