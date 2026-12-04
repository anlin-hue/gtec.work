using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public class ProductSpecMetalPipeConfiguration : IEntityTypeConfiguration<ProductSpecMetalPipe>
{
    public void Configure(EntityTypeBuilder<ProductSpecMetalPipe> b)
    {
        b.ToTable("ProductSpec_MetalPipe", "prd"); b.HasKey(x => x.ProductSkuId);
        b.Property(x => x.SizeA).HasMaxLength(20);
        b.Property(x => x.SizeB).HasMaxLength(20);
        b.Property(x => x.OuterDiameter).HasColumnType("decimal(10,2)");
        b.Property(x => x.Thickness).HasColumnType("decimal(10,2)");
        b.Property(x => x.Schedule).HasMaxLength(20);
        b.Property(x => x.Length).HasColumnType("decimal(10,2)");
        b.Property(x => x.Grade).HasMaxLength(50);
        b.Property(x => x.SurfaceTreatment).HasMaxLength(50);
        b.HasOne(x => x.ProductSku).WithOne().HasForeignKey<ProductSpecMetalPipe>(x => x.ProductSkuId).OnDelete(DeleteBehavior.Cascade);
    }
}
