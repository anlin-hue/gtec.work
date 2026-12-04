using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public class ProductSpecPlasticPipeConfiguration : IEntityTypeConfiguration<ProductSpecPlasticPipe>
{
    public void Configure(EntityTypeBuilder<ProductSpecPlasticPipe> b)
    {
        b.ToTable("ProductSpec_PlasticPipe", "prd"); b.HasKey(x => x.ProductSkuId);
        b.Property(x => x.NominalDiameter).IsRequired().HasMaxLength(50);
        b.Property(x => x.OuterDiameter).HasColumnType("decimal(10,2)");
        b.Property(x => x.Thickness).HasColumnType("decimal(10,2)");
        b.Property(x => x.Length).HasColumnType("decimal(10,2)");
        b.Property(x => x.PipeType).HasMaxLength(50);
        b.Property(x => x.Color).HasMaxLength(20);
        b.HasOne(x => x.ProductSku).WithOne().HasForeignKey<ProductSpecPlasticPipe>(x => x.ProductSkuId).OnDelete(DeleteBehavior.Cascade);
    }
}
