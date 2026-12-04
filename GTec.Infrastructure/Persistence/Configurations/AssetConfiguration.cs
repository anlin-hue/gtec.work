using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class AssetConfiguration : IEntityTypeConfiguration<Asset>
    {
        public void Configure(EntityTypeBuilder<Asset> builder)
        {
            builder.ToTable("Asset", "asset");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();

            builder.Property(x => x.AssetDomainCode).IsRequired().HasMaxLength(30).HasDefaultValue("IT");
            builder.Property(x => x.AssetNo).HasMaxLength(50);
            builder.Property(x => x.AssetName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.ComputerName).HasMaxLength(100);
            builder.Property(x => x.Brand).HasMaxLength(100);
            builder.Property(x => x.Model).HasMaxLength(150);
            builder.Property(x => x.SerialNo).HasMaxLength(150);
            builder.Property(x => x.InvoiceNo).HasMaxLength(100);
            builder.Property(x => x.PurchaseRequestNo).HasMaxLength(100);
            builder.Property(x => x.PurchaseDate).HasColumnType("date");
            builder.Property(x => x.WarrantyEndDate).HasColumnType("date");
            builder.Property(x => x.Purpose).HasMaxLength(300);
            builder.Property(x => x.Remarks).HasMaxLength(1000);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => x.AssetNo)
                .IsUnique()
                .HasFilter("[AssetNo] IS NOT NULL AND [AssetNo] <> N''")
                .HasDatabaseName("UX_Asset_AssetNo");

            builder.HasIndex(x => new { x.AssetDomainCode, x.CompanyId, x.IsActive })
                .HasDatabaseName("IX_Asset_Domain_Company_IsActive");

            builder.HasIndex(x => x.SerialNo)
                .HasDatabaseName("IX_Asset_SerialNo");

            builder.HasIndex(x => new { x.CompanyId, x.DepartmentId, x.IsActive })
                .HasDatabaseName("IX_Asset_Company_Department_IsActive");

            builder.HasIndex(x => new { x.ProjectId, x.IsActive })
                .HasDatabaseName("IX_Asset_Project_IsActive");

            builder.HasIndex(x => new { x.AssetCategoryId, x.AssetStatusId, x.IsActive })
                .HasDatabaseName("IX_Asset_Category_Status_IsActive");

            builder.HasOne(x => x.Company)
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.Project)
                .WithMany()
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.Department)
                .WithMany()
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.AssignedEmployee)
                .WithMany()
                .HasForeignKey(x => x.AssignedEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.Vendor)
                .WithMany()
                .HasForeignKey(x => x.VendorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.AssetCategory)
                .WithMany()
                .HasForeignKey(x => x.AssetCategoryId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.AssetStatus)
                .WithMany()
                .HasForeignKey(x => x.AssetStatusId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();

            builder.HasOne(x => x.AssetLocation)
                .WithMany()
                .HasForeignKey(x => x.AssetLocationId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
