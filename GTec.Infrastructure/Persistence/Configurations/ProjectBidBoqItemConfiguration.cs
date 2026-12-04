using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectBidBoqItemConfiguration : IEntityTypeConfiguration<ProjectBidBoqItem>
    {
        public void Configure(EntityTypeBuilder<ProjectBidBoqItem> builder)
        {
            builder.ToTable("ProjectBidBoqItem", "prj");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.ItemNo).HasMaxLength(100);
            builder.Property(x => x.RefItemCode).HasMaxLength(100);
            builder.Property(x => x.SourceItemKey).HasMaxLength(100);
            builder.Property(x => x.ItemKind).HasMaxLength(30);
            builder.Property(x => x.PricingType).HasMaxLength(30);
            builder.Property(x => x.StructureType).HasMaxLength(30);
            builder.Property(x => x.HierarchyPath).HasMaxLength(1000);
            builder.Property(x => x.Specification).HasMaxLength(4000);
            builder.Property(x => x.SourceReference).HasMaxLength(2000);
            builder.Property(x => x.ItemName).HasMaxLength(1000).IsRequired();
            builder.Property(x => x.Unit).HasMaxLength(50);
            builder.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
            builder.Property(x => x.AdoptedUnitPrice).HasColumnType("decimal(18,4)");
            builder.Property(x => x.AdoptedAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.PriceInputMode).HasMaxLength(30);
            builder.Property(x => x.PriceSourceType).HasMaxLength(50);
            builder.Property(x => x.PriceSourceName).HasMaxLength(300);
            builder.Property(x => x.PriceSourceReference).HasMaxLength(1000);
            builder.Property(x => x.PriceRemark).HasMaxLength(1000);
            builder.Property(x => x.Remark).HasMaxLength(2000);
            builder.Property(x => x.SourceFile).HasMaxLength(500);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.HasIndex(x => new { x.ProjectId, x.IsActive, x.SortOrder }).HasDatabaseName("IX_ProjectBidBoqItem_Project_Order");
            builder.HasIndex(x => new { x.ProjectId, x.RefItemCode }).HasDatabaseName("IX_ProjectBidBoqItem_Project_RefItemCode");
            builder.HasIndex(x => new { x.ProjectId, x.SourceItemKey }).HasDatabaseName("IX_ProjectBidBoqItem_Project_SourceItemKey");
            builder.HasIndex(x => new { x.ProjectWorkflowFormId, x.IsActive, x.SortOrder }).HasDatabaseName("IX_ProjectBidBoqItem_Form_Order");
            builder.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
