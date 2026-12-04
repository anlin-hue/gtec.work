using GTec.Domain.Entities;
using GTec.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

internal sealed class WarehouseMaterialPhotoConfiguration : IEntityTypeConfiguration<WarehouseMaterialPhoto>
{
    public void Configure(EntityTypeBuilder<WarehouseMaterialPhoto> b)
    {
        b.ToTable("WarehouseMaterialPhoto", "inv", table =>
        {
            table.HasCheckConstraint("CK_WarehouseMaterialPhoto_Sort", "[SortOrder] > 0");
            table.HasCheckConstraint("CK_WarehouseMaterialPhoto_Primary", "[IsPrimary]=0 OR [IsActive]=1");
        });
        b.HasKey(x => x.Id).HasName("PK_WarehouseMaterialPhoto");
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Property(x => x.CreatedBy).HasMaxLength(450);
        b.Property(x => x.UpdatedBy).HasMaxLength(450);
        b.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_WarehouseMaterialPhoto_Warehouse");
        b.HasOne<ProductSku>().WithMany().HasForeignKey(x => x.ProductSkuId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_WarehouseMaterialPhoto_Sku");
        b.HasOne(x => x.FileMaster).WithMany().HasForeignKey(x => x.FileMasterId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_WarehouseMaterialPhoto_File");
        b.HasAlternateKey(x => x.FileMasterId).HasName("UQ_WarehouseMaterialPhoto_File");
        b.HasIndex(x => new { x.WarehouseId, x.ProductSkuId, x.IsActive, x.SortOrder, x.Id })
            .HasDatabaseName("IX_WarehouseMaterialPhoto_Scope");
        b.HasIndex(x => new { x.WarehouseId, x.ProductSkuId }).IsUnique()
            .HasDatabaseName("UX_WarehouseMaterialPhoto_Primary").HasFilter("[IsActive]=1 AND [IsPrimary]=1");
    }
}

internal sealed class MaterialRequestCartConfiguration : IEntityTypeConfiguration<MaterialRequestCart>
{
    public void Configure(EntityTypeBuilder<MaterialRequestCart> b)
    {
        b.ToTable("MaterialRequestCart", "inv");
        b.HasKey(x => x.Id).HasName("PK_MaterialRequestCart");
        b.Property(x => x.Id).UseIdentityColumn();
        b.Property(x => x.UserId).HasMaxLength(450);
        b.HasAlternateKey(x => x.UserId).HasName("UQ_MaterialRequestCart_User");
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_MaterialRequestCart_User");
    }
}

internal sealed class MaterialRequestCartItemConfiguration : IEntityTypeConfiguration<MaterialRequestCartItem>
{
    public void Configure(EntityTypeBuilder<MaterialRequestCartItem> b)
    {
        b.ToTable("MaterialRequestCartItem", "inv", table =>
            table.HasCheckConstraint("CK_MaterialRequestCartItem_Quantity", "[Quantity] > 0"));
        b.HasKey(x => new { x.CartId, x.ProductSkuId }).HasName("PK_MaterialRequestCartItem");
        b.Property(x => x.Quantity).HasPrecision(18, 4);
        b.HasOne<MaterialRequestCart>().WithMany().HasForeignKey(x => x.CartId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_MaterialRequestCartItem_Cart");
        b.HasOne(x => x.ProductSku).WithMany().HasForeignKey(x => x.ProductSkuId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_MaterialRequestCartItem_Sku");
        b.HasOne<Unit>().WithMany().HasForeignKey(x => x.UnitId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_MaterialRequestCartItem_Unit");
    }
}
