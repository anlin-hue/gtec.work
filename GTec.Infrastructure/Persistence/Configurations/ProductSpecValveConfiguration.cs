using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public class ProductSpecValveConfiguration : IEntityTypeConfiguration<ProductSpecValve>
{
    public void Configure(EntityTypeBuilder<ProductSpecValve> b)
    {
        b.ToTable("ProductSpec_Valve", "prd"); b.HasKey(x => x.ProductSkuId);
        b.Property(x => x.Size).IsRequired().HasMaxLength(50);
        b.Property(x => x.BodyMaterial).HasMaxLength(50);
        b.Property(x => x.PressureRating).HasMaxLength(50);
        b.Property(x => x.ConnectionType).HasMaxLength(50);
        b.Property(x => x.ModelNumber).HasMaxLength(50);
        b.Property(x => x.ValveType).HasMaxLength(50);
        b.Property(x => x.ApplicableFluid).HasMaxLength(100);
        b.HasOne(x => x.ProductSku).WithOne().HasForeignKey<ProductSpecValve>(x => x.ProductSkuId).OnDelete(DeleteBehavior.Cascade);
    }
}
