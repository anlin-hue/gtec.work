using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectContractTermConfiguration : IEntityTypeConfiguration<ProjectContractTerm>
    {
        public void Configure(EntityTypeBuilder<ProjectContractTerm> builder)
        {
            builder.ToTable("ProjectContractTerm", "prj", tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_ProjectContractTerm_GuaranteeAmount_Range", "[GuaranteeAmount] IS NULL OR [GuaranteeAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractTerm_WarrantyStartDate_WarrantyEndDate", "[WarrantyStartDate] IS NULL OR [WarrantyEndDate] IS NULL OR [WarrantyStartDate] <= [WarrantyEndDate]");
            });
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("int").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectContractId).HasColumnType("int").IsRequired();
            builder.Property(x => x.ConstructionPeriodText).HasMaxLength(500);
            builder.Property(x => x.BillingDayText).HasMaxLength(200);
            builder.Property(x => x.PaymentTermText).HasMaxLength(500);
            builder.Property(x => x.PerformanceBondText).HasMaxLength(500);
            builder.Property(x => x.AdvancePaymentText).HasMaxLength(500);
            builder.Property(x => x.ProgressPaymentText).HasMaxLength(500);
            builder.Property(x => x.RetentionPaymentText).HasMaxLength(500);
            builder.Property(x => x.WarrantyText).HasMaxLength(500);
            builder.Property(x => x.GuaranteeAmount).HasPrecision(18, 2);
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.CreatedById).HasColumnType("int");
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasColumnType("int");
            builder.HasIndex(x => x.ProjectContractId).IsUnique().HasDatabaseName("UX_ProjectContractTerm_ProjectContractId");
            builder.HasOne<ProjectContract>().WithMany().HasForeignKey(x => x.ProjectContractId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
