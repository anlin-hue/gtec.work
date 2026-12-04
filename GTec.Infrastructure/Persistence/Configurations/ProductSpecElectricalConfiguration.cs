using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public class ProductSpecElectricalConfiguration : IEntityTypeConfiguration<ProductSpecElectrical>
{
    public void Configure(EntityTypeBuilder<ProductSpecElectrical> b)
    {
        b.ToTable("ProductSpec_Electrical", "prd"); b.HasKey(x => x.ProductSkuId);
        b.Property(x => x.Size).IsRequired().HasMaxLength(50);
        b.Property(x => x.Type).IsRequired().HasMaxLength(50);
        b.Property(x => x.MaterialComposition).HasMaxLength(50);
        b.Property(x => x.Feature).HasMaxLength(50);
        b.Property(x => x.Spec).HasMaxLength(100);
        b.HasOne(x => x.ProductSku).WithOne().HasForeignKey<ProductSpecElectrical>(x => x.ProductSkuId).OnDelete(DeleteBehavior.Cascade);
    }
}
