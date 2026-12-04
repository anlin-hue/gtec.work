using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectBudgetItemConfiguration : IEntityTypeConfiguration<ProjectBudgetItem>
    {
        public void Configure(EntityTypeBuilder<ProjectBudgetItem> builder)
        {
            builder.ToTable("ProjectBudgetItem", "prj");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("int").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectBudgetId).HasColumnType("int").IsRequired();
            builder.Property(x => x.ParentCategoryCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.CategoryCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.ItemCode).HasMaxLength(50);
            builder.Property(x => x.ItemName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.VendorName).HasMaxLength(200);
            builder.Property(x => x.BrandName).HasMaxLength(200);
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.Unit).HasMaxLength(50);
            builder.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
            builder.Property(x => x.UnitPrice).HasColumnType("decimal(18,2)");
            builder.Property(x => x.TotalCost).HasColumnType("decimal(18,2)");
            builder.Property(x => x.AccumulatedCost).HasColumnType("decimal(18,2)");
            builder.Property(x => x.RemainingAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.VarianceAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.CompletionRate).HasColumnType("decimal(9,2)");
            builder.Property(x => x.ApprovalStatusCode).IsRequired().HasMaxLength(50).HasDefaultValue("UNAPPROVED");
            builder.Property(x => x.SortOrder).HasDefaultValue(0);
            builder.Property(x => x.Remark).HasMaxLength(1000);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);

            builder.HasIndex(x => new { x.ProjectBudgetId, x.SortOrder, x.Id }).HasDatabaseName("IX_ProjectBudgetItem_Budget_SortOrder_Id");
            builder.HasIndex(x => new { x.ProjectBudgetId, x.ParentCategoryCode, x.CategoryCode }).HasDatabaseName("IX_ProjectBudgetItem_Budget_Category");

            builder.HasOne(x => x.ProjectBudget).WithMany(x => x.Items).HasForeignKey(x => x.ProjectBudgetId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
