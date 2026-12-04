using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectBudgetConfiguration : IEntityTypeConfiguration<ProjectBudget>
    {
        public void Configure(EntityTypeBuilder<ProjectBudget> builder)
        {
            builder.ToTable("ProjectBudget", "prj");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("int").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectId).HasColumnType("int").IsRequired();
            builder.Property(x => x.BudgetNo).IsRequired().HasMaxLength(50);
            builder.Property(x => x.BudgetName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.BudgetVersion).HasDefaultValue(1);
            builder.Property(x => x.BudgetDate).HasColumnType("date");
            builder.Property(x => x.StatusCode).IsRequired().HasMaxLength(50).HasDefaultValue("DRAFT");
            builder.Property(x => x.IsCurrent).HasDefaultValue(false);
            builder.Property(x => x.ContractAmountSnapshot).HasColumnType("decimal(18,2)");
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);

            builder.HasIndex(x => new { x.ProjectId, x.BudgetNo }).IsUnique().HasDatabaseName("UX_ProjectBudget_Project_BudgetNo");
            builder.HasIndex(x => new { x.ProjectId, x.IsCurrent }).HasFilter("[DeletedAt] IS NULL AND [IsCurrent] = 1").HasDatabaseName("IX_ProjectBudget_Project_Current");
            builder.HasIndex(x => new { x.ProjectId, x.StatusCode }).HasDatabaseName("IX_ProjectBudget_Project_Status");

            builder.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
