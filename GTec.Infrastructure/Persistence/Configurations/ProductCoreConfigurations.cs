using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public class ProductTypeConfiguration : IEntityTypeConfiguration<ProductType>
{
    public void Configure(EntityTypeBuilder<ProductType> b)
    {
        b.ToTable("ProductType", "prd"); b.HasKey(x => x.Id);
        b.Property(x => x.TypeCode).IsRequired().HasMaxLength(30); b.HasIndex(x => x.TypeCode).IsUnique();
        b.Property(x => x.TypeName).IsRequired().HasMaxLength(100); b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.IsActive).HasDefaultValue(true); b.Property(x => x.CreatedAt).HasDefaultValueSql("sysutcdatetime()");
    }
}
public class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> b)
    {
        b.ToTable("ProductCategory", "prd"); b.HasKey(x => x.Id);
        b.Property(x => x.CategoryCode).IsRequired().HasMaxLength(50); b.HasIndex(x => x.CategoryCode).IsUnique();
        b.Property(x => x.CategoryName).IsRequired().HasMaxLength(150); b.Property(x => x.Description).HasMaxLength(500);
        b.Property(x => x.IsActive).HasDefaultValue(true); b.Property(x => x.CreatedAt).HasDefaultValueSql("sysutcdatetime()");
        b.HasOne(x => x.ProductType).WithMany(x => x.Categories).HasForeignKey(x => x.ProductTypeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ParentCategory).WithMany(x => x.Children).HasForeignKey(x => x.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
public class ProductBrandConfiguration : IEntityTypeConfiguration<ProductBrand>
{
    public void Configure(EntityTypeBuilder<ProductBrand> b)
    {
        b.ToTable("Brand", "prd"); b.HasKey(x => x.Id);
        b.Property(x => x.BrandCode).IsRequired().HasMaxLength(30); b.HasIndex(x => x.BrandCode).IsUnique();
        b.Property(x => x.BrandName).IsRequired().HasMaxLength(150); b.Property(x => x.Description).HasMaxLength(500); b.Property(x => x.Website).HasMaxLength(500);
        b.Property(x => x.IsActive).HasDefaultValue(true); b.Property(x => x.CreatedAt).HasDefaultValueSql("sysutcdatetime()");
    }
}
public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.ToTable("Product", "prd"); b.HasKey(x => x.Id);
        b.Property(x => x.IsDeleted).HasDefaultValue(false).IsConcurrencyToken();
        b.Property(x => x.DeletedAt).HasColumnType("datetime2");
        b.Property(x => x.DeletedBy).HasMaxLength(450);
        b.Property(x => x.ProductCode).IsRequired().HasMaxLength(50); b.HasIndex(x => x.ProductCode).IsUnique();
        b.Property(x => x.ProductName).IsRequired().HasMaxLength(200); b.Property(x => x.ModelNumber).HasMaxLength(100);
        b.Property(x => x.ManufacturerPartNumber).HasMaxLength(100); b.Property(x => x.ShortDescription).HasMaxLength(500);
        b.Property(x => x.Description).HasMaxLength(4000); b.Property(x => x.SpecificationSummary).HasMaxLength(1000);
        b.Property(x => x.CreatedBy).HasMaxLength(450); b.Property(x => x.UpdatedBy).HasMaxLength(450);
        b.Property(x => x.IsActive).HasDefaultValue(true); b.Property(x => x.CreatedAt).HasDefaultValueSql("sysutcdatetime()");
        b.HasOne(x => x.ProductType).WithMany(x => x.Products).HasForeignKey(x => x.ProductTypeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ProductCategory).WithMany(x => x.Products).HasForeignKey(x => x.ProductCategoryId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ProductBrand).WithMany(x => x.Products).HasForeignKey(x => x.ProductBrandId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.BaseUnit).WithMany().HasForeignKey(x => x.BaseUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
public class ProductSkuConfiguration : IEntityTypeConfiguration<ProductSku>
{
    public void Configure(EntityTypeBuilder<ProductSku> b)
    {
        b.ToTable("ProductSku", "prd"); b.HasKey(x => x.Id);
        b.Property(x => x.IsDeleted).HasDefaultValue(false).IsConcurrencyToken();
        b.Property(x => x.DeletedAt).HasColumnType("datetime2");
        b.Property(x => x.DeletedBy).HasMaxLength(450);
        b.Property(x => x.SkuCode).IsRequired().HasMaxLength(80); b.HasIndex(x => x.SkuCode).IsUnique();
        b.Property(x => x.SkuName).HasMaxLength(200); b.Property(x => x.Barcode).HasMaxLength(100); b.HasIndex(x => x.Barcode).HasFilter("[Barcode] IS NOT NULL").IsUnique();
        b.Property(x => x.ManufacturerPartNumber).HasMaxLength(100); b.Property(x => x.IsActive).HasDefaultValue(true); b.Property(x => x.CreatedAt).HasDefaultValueSql("sysutcdatetime()");
        b.HasIndex(x => new { x.ProductId, x.IsDefault }).HasFilter("[IsDefault] = 1 AND [IsDeleted] = 0").IsUnique();
        b.HasOne(x => x.Product).WithMany(x => x.Skus).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.BaseUnit).WithMany().HasForeignKey(x => x.BaseUnitId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.PurchaseUnit).WithMany().HasForeignKey(x => x.PurchaseUnitId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.SalesUnit).WithMany().HasForeignKey(x => x.SalesUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
public class ProductInternalProfileConfiguration : IEntityTypeConfiguration<ProductInternalProfile>
{
    public void Configure(EntityTypeBuilder<ProductInternalProfile> b)
    {
        b.ToTable("ProductInternalProfile", "prd"); b.HasKey(x => x.ProductId);
        b.Property(x => x.SafetyStockLevel).HasColumnType("decimal(18,4)"); b.Property(x => x.StandardCost).HasColumnType("decimal(18,4)");
        b.Property(x => x.CostCalculationMethod).HasMaxLength(30); b.Property(x => x.CreatedAt).HasDefaultValueSql("sysutcdatetime()");
        b.HasOne(x => x.Product).WithOne(x => x.InternalProfile).HasForeignKey<ProductInternalProfile>(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
    }
}
public class ProductCommerceProfileConfiguration : IEntityTypeConfiguration<ProductCommerceProfile>
{
    public void Configure(EntityTypeBuilder<ProductCommerceProfile> b)
    {
        b.ToTable("ProductCommerceProfile", "prd"); b.HasKey(x => x.ProductId);
        b.Property(x => x.Slug).HasMaxLength(200); b.HasIndex(x => x.Slug).HasFilter("[Slug] IS NOT NULL").IsUnique();
        b.Property(x => x.SeoTitle).HasMaxLength(200); b.Property(x => x.SeoDescription).HasMaxLength(500); b.Property(x => x.ReferencePrice).HasColumnType("decimal(18,2)");
        b.Property(x => x.CreatedAt).HasDefaultValueSql("sysutcdatetime()");
        b.HasOne(x => x.Product).WithOne(x => x.CommerceProfile).HasForeignKey<ProductCommerceProfile>(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
    }
}
public class ProductAttributeConfiguration : IEntityTypeConfiguration<ProductAttribute>
{
    public void Configure(EntityTypeBuilder<ProductAttribute> b)
    {
        b.ToTable("ProductAttribute", "prd"); b.HasKey(x => x.Id);
        b.Property(x => x.AttributeCode).IsRequired().HasMaxLength(50); b.HasIndex(x => x.AttributeCode).IsUnique();
        b.Property(x => x.AttributeName).IsRequired().HasMaxLength(100); b.Property(x => x.DataType).IsRequired().HasMaxLength(20);
        b.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
public class CategoryAttributeConfiguration : IEntityTypeConfiguration<CategoryAttribute>
{
    public void Configure(EntityTypeBuilder<CategoryAttribute> b)
    {
        b.ToTable("CategoryAttribute", "prd"); b.HasKey(x => new { x.ProductCategoryId, x.ProductAttributeId });
        b.HasOne(x => x.ProductCategory).WithMany(x => x.CategoryAttributes).HasForeignKey(x => x.ProductCategoryId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ProductAttribute).WithMany(x => x.CategoryAttributes).HasForeignKey(x => x.ProductAttributeId).OnDelete(DeleteBehavior.Cascade);
    }
}
public class ProductAttributeValueConfiguration : IEntityTypeConfiguration<ProductAttributeValue>
{
    public void Configure(EntityTypeBuilder<ProductAttributeValue> b)
    {
        b.ToTable("ProductAttributeValue", "prd"); b.HasKey(x => x.Id); b.Property(x => x.ValueText).HasMaxLength(1000); b.Property(x => x.ValueNumber).HasColumnType("decimal(18,6)");
        b.HasIndex(x => new { x.ProductId, x.ProductSkuId, x.ProductAttributeId }).IsUnique();
        b.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ProductSku).WithMany(x => x.AttributeValues).HasForeignKey(x => x.ProductSkuId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ProductAttribute).WithMany(x => x.Values).HasForeignKey(x => x.ProductAttributeId).OnDelete(DeleteBehavior.Restrict);
    }
}
public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> b)
    {
        b.ToTable("ProductImage", "prd"); b.HasKey(x => x.Id); b.Property(x => x.ImageUrl).HasMaxLength(1000); b.Property(x => x.AltText).HasMaxLength(300); b.Property(x => x.CreatedAt).HasDefaultValueSql("sysutcdatetime()");
        b.HasOne(x => x.Product).WithMany(x => x.Images).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ProductSku).WithMany().HasForeignKey(x => x.ProductSkuId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.FileMaster).WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProductMediaConfiguration : IEntityTypeConfiguration<ProductMedia>
{
    public void Configure(EntityTypeBuilder<ProductMedia> b)
    {
        b.ToTable("ProductMedia", "prd"); b.HasKey(x => x.Id);
        b.Property(x => x.MediaType).IsRequired().HasMaxLength(20);
        b.Property(x => x.Title).HasMaxLength(200); b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.CreatedById).HasMaxLength(450); b.Property(x => x.UpdatedById).HasMaxLength(450);
        b.Property(x => x.IsActive).HasDefaultValue(true); b.Property(x => x.CreatedAt).HasDefaultValueSql("sysutcdatetime()");
        b.HasIndex(x => new { x.ProductId, x.SortOrder });
        b.HasIndex(x => new { x.ProductId, x.IsPrimary }).HasFilter("[IsPrimary] = 1 AND [IsActive] = 1").IsUnique();
        b.HasIndex(x => new { x.ProductId, x.CaptureUploadId }).HasDatabaseName("UX_ProductMedia_CaptureUpload")
            .HasFilter("[CaptureUploadId] IS NOT NULL").IsUnique();
        b.HasOne(x => x.Product).WithMany(x => x.Media).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.FileMaster).WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
    }
}
public class ProductDocumentConfiguration : IEntityTypeConfiguration<ProductDocument>
{
    public void Configure(EntityTypeBuilder<ProductDocument> b)
    {
        b.ToTable("ProductDocument", "prd"); b.HasKey(x => x.Id); b.Property(x => x.DocumentTypeCode).IsRequired().HasMaxLength(30); b.Property(x => x.Title).IsRequired().HasMaxLength(200); b.Property(x => x.Version).HasMaxLength(50); b.Property(x => x.CreatedAt).HasDefaultValueSql("sysutcdatetime()");
        b.HasOne(x => x.Product).WithMany(x => x.Documents).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.ProductSku).WithMany().HasForeignKey(x => x.ProductSkuId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.FileMaster).WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
    }
}
public class ProductSkuVendorConfiguration : IEntityTypeConfiguration<ProductSkuVendor>
{
    public void Configure(EntityTypeBuilder<ProductSkuVendor> b)
    {
        b.ToTable("ProductSkuVendor", "prd"); b.HasKey(x => x.Id); b.Property(x => x.VendorProductCode).HasMaxLength(100); b.Property(x => x.VendorProductName).HasMaxLength(200); b.Property(x => x.Remark).HasMaxLength(1000);
        b.Property(x => x.MinimumOrderQuantity).HasColumnType("decimal(18,4)"); b.Property(x => x.DefaultPurchasePrice).HasColumnType("decimal(18,4)"); b.Property(x => x.CreatedAt).HasDefaultValueSql("sysutcdatetime()");
        b.HasIndex(x => new { x.ProductSkuId, x.VendorId }).IsUnique();
        b.HasOne(x => x.ProductSku).WithMany(x => x.Vendors).HasForeignKey(x => x.ProductSkuId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Vendor).WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.PurchaseUnit).WithMany().HasForeignKey(x => x.PurchaseUnitId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}
public class ProductUnitConversionConfiguration : IEntityTypeConfiguration<ProductUnitConversion>
{
    public void Configure(EntityTypeBuilder<ProductUnitConversion> b)
    {
        b.ToTable("ProductUnitConversion", "prd"); b.HasKey(x => x.Id); b.Property(x => x.ConversionFactor).HasColumnType("decimal(18,6)"); b.HasIndex(x => new { x.ProductSkuId, x.FromUnitId, x.ToUnitId }).IsUnique();
        b.HasOne(x => x.ProductSku).WithMany(x => x.UnitConversions).HasForeignKey(x => x.ProductSkuId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.FromUnit).WithMany().HasForeignKey(x => x.FromUnitId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ToUnit).WithMany().HasForeignKey(x => x.ToUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
