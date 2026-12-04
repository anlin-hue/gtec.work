using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class AssetInventoryConfiguration : IEntityTypeConfiguration<AssetInventory>
    {
        public void Configure(EntityTypeBuilder<AssetInventory> builder)
        {
            builder.ToTable("AssetInventory", "asset");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.InventoryName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.AssetDomainCode).IsRequired().HasMaxLength(30).HasDefaultValue("IT");
            builder.Property(x => x.InventoryDate).HasColumnType("date");
            builder.Property(x => x.ScopeType).IsRequired().HasMaxLength(30);
            builder.Property(x => x.Status).IsRequired().HasMaxLength(30);
            builder.Property(x => x.Remarks).HasMaxLength(1000);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => new { x.AssetDomainCode, x.CompanyId, x.Status, x.InventoryDate })
                .HasDatabaseName("IX_AssetInventory_Domain_Company_Status_Date");

            builder.HasIndex(x => x.AssetCategoryGroupId)
                .HasDatabaseName("IX_AssetInventory_AssetCategoryGroupId");

            builder.HasOne(x => x.Company)
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.AssetLocation)
                .WithMany()
                .HasForeignKey(x => x.AssetLocationId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.AssetCategoryGroup)
                .WithMany()
                .HasForeignKey(x => x.AssetCategoryGroupId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.AssetCategory)
                .WithMany()
                .HasForeignKey(x => x.AssetCategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
