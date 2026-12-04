using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectContractBillingConfiguration : IEntityTypeConfiguration<ProjectContractBilling>
    {
        public void Configure(EntityTypeBuilder<ProjectContractBilling> builder)
        {
            builder.ToTable("ProjectContractBilling", "prj", tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_ProjectContractBilling_BillingAmount_Range", "[BillingAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractBilling_TaxAmount_Range", "[TaxAmount] IS NULL OR [TaxAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractBilling_TotalAmount_Range", "[TotalAmount] IS NULL OR [TotalAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractBilling_InvoiceAmount_Range", "[InvoiceAmount] IS NULL OR [InvoiceAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractBilling_RetentionAmount_Range", "[RetentionAmount] IS NULL OR [RetentionAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractBilling_BillingPeriodNo_Range", "[BillingPeriodNo] IS NULL OR [BillingPeriodNo] >= 0");
            });
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("int").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectContractId).HasColumnType("int").IsRequired();
            builder.Property(x => x.BillingNo).IsRequired().HasMaxLength(50);
            builder.Property(x => x.BillingName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.BillingAmount).HasPrecision(18, 2);
            builder.Property(x => x.TaxAmount).HasPrecision(18, 2);
            builder.Property(x => x.TotalAmount).HasPrecision(18, 2);
            builder.Property(x => x.InvoiceNo).HasMaxLength(100);
            builder.Property(x => x.InvoiceAmount).HasPrecision(18, 2);
            builder.Property(x => x.RetentionAmount).HasPrecision(18, 2);
            builder.Property(x => x.BillingStatusCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasColumnType("int");
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasColumnType("int");
            builder.Property(x => x.DeletedById).HasColumnType("int");
            builder.HasIndex(x => new { x.ProjectContractId, x.BillingNo }).HasDatabaseName("IX_ProjectContractBilling_Contract_BillingNo");
            builder.HasOne<ProjectContract>().WithMany().HasForeignKey(x => x.ProjectContractId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
