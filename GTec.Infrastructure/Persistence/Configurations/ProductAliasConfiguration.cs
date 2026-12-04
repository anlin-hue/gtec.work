using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public sealed class ProductAliasConfiguration : IEntityTypeConfiguration<ProductAlias>
{
    public void Configure(EntityTypeBuilder<ProductAlias> b)
    {
        b.ToTable("ProductAlias", "prd", t =>
        {
            t.HasCheckConstraint("CK_ProductAlias_Name", "LEN([AliasName]) > 0 AND DATALENGTH([AliasName]) = DATALENGTH(LTRIM(RTRIM([AliasName])))");
            t.HasCheckConstraint("CK_ProductAlias_Type", "LEN(LTRIM(RTRIM([AliasType]))) > 0");
        });
        b.HasKey(x => x.Id).HasName("PK_ProductAlias");
        b.Property(x => x.AliasName).IsRequired().HasMaxLength(200)
            .UseCollation("Latin1_General_100_CI_AS_SC").UsePropertyAccessMode(PropertyAccessMode.Property);
        b.Property(x => x.AliasType).IsRequired().HasMaxLength(30).HasDefaultValue("Engineering");
        b.Property(x => x.IsActive).HasDefaultValue(true);
        b.Property(x => x.CreatedAt).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.UpdatedAt).HasColumnType("datetime2(7)");
        b.HasIndex(x => new { x.ProductId, x.AliasName }).IsUnique().HasDatabaseName("UX_ProductAlias_Product_Name");
        b.HasIndex(x => new { x.AliasName, x.IsActive }).HasDatabaseName("IX_ProductAlias_Name_Active");
        b.HasOne(x => x.Product).WithMany(x => x.Aliases).HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_ProductAlias_Product");
    }
}
