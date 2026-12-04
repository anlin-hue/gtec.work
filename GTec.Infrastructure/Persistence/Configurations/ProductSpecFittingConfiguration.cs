using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public class ProductSpecFittingConfiguration : IEntityTypeConfiguration<ProductSpecFitting>
{
    public void Configure(EntityTypeBuilder<ProductSpecFitting> b)
    {
        b.ToTable("ProductSpec_Fitting", "prd"); b.HasKey(x => x.ProductSkuId);
        b.Property(x => x.Size1).IsRequired().HasMaxLength(50);
        b.Property(x => x.Size2).HasMaxLength(50);
        b.Property(x => x.Size3).HasMaxLength(50);
        b.Property(x => x.Type).IsRequired().HasMaxLength(50);
        b.Property(x => x.MaterialComposition).HasMaxLength(50);
        b.Property(x => x.ConnectionMethod).HasMaxLength(50);
        b.Property(x => x.Rating).HasMaxLength(50);
        b.Property(x => x.Angle).HasColumnType("decimal(5,2)");
        b.HasOne(x => x.ProductSku).WithOne().HasForeignKey<ProductSpecFitting>(x => x.ProductSkuId).OnDelete(DeleteBehavior.Cascade);
    }
}
