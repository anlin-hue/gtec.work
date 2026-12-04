using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectBidCostItemBoqItemConfiguration : IEntityTypeConfiguration<ProjectBidCostItemBoqItem>
    {
        public void Configure(EntityTypeBuilder<ProjectBidCostItemBoqItem> builder)
        {
            builder.ToTable("ProjectBidCostItemBoqItem", "prj");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.AllocatedQuantity).HasColumnType("decimal(18,4)");
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.HasIndex(x => new { x.ProjectWorkflowFormId, x.CostItemIndex }).HasDatabaseName("IX_ProjectBidCostItemBoqItem_Form_CostItem");
            builder.HasIndex(x => x.BoqItemId).HasDatabaseName("IX_ProjectBidCostItemBoqItem_BoqItem");
            builder.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne(x => x.ProjectWorkflowForm).WithMany().HasForeignKey(x => x.ProjectWorkflowFormId).OnDelete(DeleteBehavior.NoAction);
            builder.HasOne(x => x.BoqItem).WithMany().HasForeignKey(x => x.BoqItemId).OnDelete(DeleteBehavior.NoAction);
        }
    }
}
