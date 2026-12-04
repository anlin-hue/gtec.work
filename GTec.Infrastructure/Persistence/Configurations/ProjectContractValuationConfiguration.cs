using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectContractValuationConfiguration : IEntityTypeConfiguration<ProjectContractValuation>
    {
        public void Configure(EntityTypeBuilder<ProjectContractValuation> builder)
        {
            builder.ToTable("ProjectContractValuation", "prj", tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_ProjectContractValuation_ValuationAmount_Range", "[ValuationAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractValuation_DeductionAmount_Range", "[DeductionAmount] IS NULL OR [DeductionAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractValuation_RetentionAmount_Range", "[RetentionAmount] IS NULL OR [RetentionAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractValuation_PayableAmount_Range", "[PayableAmount] IS NULL OR [PayableAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractValuation_PaidAmount_Range", "[PaidAmount] IS NULL OR [PaidAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContractValuation_ValuationPeriodNo_Range", "[ValuationPeriodNo] IS NULL OR [ValuationPeriodNo] >= 1");
            });
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("int").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectContractId).HasColumnType("int").IsRequired();
            builder.Property(x => x.ValuationNo).IsRequired().HasMaxLength(50);
            builder.Property(x => x.ValuationName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.ProgressComplianceCode).HasMaxLength(30);
            builder.Property(x => x.QualityComplianceCode).HasMaxLength(30);
            builder.Property(x => x.QuantityComplianceCode).HasMaxLength(30);
            builder.Property(x => x.InspectionResultDescription).HasMaxLength(1000);
            builder.Property(x => x.TaxRate).HasPrecision(5, 2).HasDefaultValue(5m);
            builder.Property(x => x.ValuationAmountExcludingTax).HasPrecision(18, 2);
            builder.Property(x => x.ValuationTaxAmount).HasPrecision(18, 2);
            builder.Property(x => x.AdvancePaymentDeductionAmount).HasPrecision(18, 2);
            builder.Property(x => x.WithholdingAmount).HasPrecision(18, 2);
            builder.Property(x => x.OriginalContractAmountSnapshot).HasPrecision(18, 2);
            builder.Property(x => x.AdditionAmountSnapshot).HasPrecision(18, 2);
            builder.Property(x => x.ReductionAmountSnapshot).HasPrecision(18, 2);
            builder.Property(x => x.RevisedContractAmountSnapshot).HasPrecision(18, 2);
            builder.Property(x => x.AdvancePaymentPercentSnapshot).HasPrecision(5, 2);
            builder.Property(x => x.ProgressPaymentPercentSnapshot).HasPrecision(5, 2);
            builder.Property(x => x.InstallationPaymentPercentSnapshot).HasPrecision(5, 2);
            builder.Property(x => x.FinalPaymentPercentSnapshot).HasPrecision(5, 2);
            builder.Property(x => x.PaymentMethodCode).HasMaxLength(30);
            builder.Property(x => x.BankAccountLastDigits).HasMaxLength(20);
            builder.Property(x => x.PaymentReferenceNo).HasMaxLength(100);
            builder.Property(x => x.PaymentMethodDescription).HasMaxLength(500);
            builder.Property(x => x.ValuationAmount).HasPrecision(18, 2);
            builder.Property(x => x.DeductionAmount).HasPrecision(18, 2);
            builder.Property(x => x.RetentionAmount).HasPrecision(18, 2);
            builder.Property(x => x.PayableAmount).HasPrecision(18, 2);
            builder.Property(x => x.PaidAmount).HasPrecision(18, 2);
            builder.Property(x => x.ValuationStatusCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasColumnType("int");
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasColumnType("int");
            builder.Property(x => x.DeletedById).HasColumnType("int");
            builder.HasIndex(x => new { x.ProjectContractId, x.ValuationNo }).HasDatabaseName("IX_ProjectContractValuation_Contract_ValuationNo");
            builder.HasOne<ProjectContract>().WithMany().HasForeignKey(x => x.ProjectContractId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
