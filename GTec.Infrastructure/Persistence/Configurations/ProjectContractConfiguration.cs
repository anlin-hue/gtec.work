using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectContractConfiguration : IEntityTypeConfiguration<ProjectContract>
    {
        public void Configure(EntityTypeBuilder<ProjectContract> builder)
        {
            builder.ToTable("ProjectContract", "prj", tableBuilder =>
            {
                tableBuilder.HasCheckConstraint("CK_ProjectContract_OriginalAmount_Range", "[OriginalAmount] IS NULL OR [OriginalAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContract_TaxAmount_Range", "[TaxAmount] IS NULL OR [TaxAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContract_TotalAmount_Range", "[TotalAmount] IS NULL OR [TotalAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContract_BudgetAmount_Range", "[BudgetAmount] IS NULL OR [BudgetAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContract_ContractAmount_Range", "[ContractAmount] IS NULL OR [ContractAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContract_FinalContractAmount_Range", "[FinalContractAmount] IS NULL OR [FinalContractAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContract_BilledAmount_Range", "[BilledAmount] IS NULL OR [BilledAmount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContract_BillingPercent_Range", "[BillingPercent] IS NULL OR ([BillingPercent] >= 0 AND [BillingPercent] <= 100)");
                tableBuilder.HasCheckConstraint("CK_ProjectContract_InvoiceCount_Range", "[InvoiceCount] IS NULL OR [InvoiceCount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContract_BillingPeriodCount_Range", "[BillingPeriodCount] IS NULL OR [BillingPeriodCount] >= 0");
                tableBuilder.HasCheckConstraint("CK_ProjectContract_ContractStartDate_ContractEndDate", "[ContractStartDate] IS NULL OR [ContractEndDate] IS NULL OR [ContractStartDate] <= [ContractEndDate]");
            });

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id).HasColumnType("int").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectId).HasColumnType("int").IsRequired();
            builder.Property(x => x.ContractTypeCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.ContractNo).IsRequired().HasMaxLength(50);
            builder.Property(x => x.ContractName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.SourcePurchaseOrderId).HasColumnType("int");
            builder.Property(x => x.ProjectVendorContractNo).HasMaxLength(50);
            builder.Property(x => x.VendorId).HasColumnType("int");
            builder.Property(x => x.OwnerVendorId).HasColumnType("int");
            builder.Property(x => x.ContractVendorId).HasColumnType("int");
            builder.Property(x => x.CurrencyId).HasColumnType("int");
            builder.Property(x => x.OriginalAmount).HasPrecision(18, 2);
            builder.Property(x => x.TaxAmount).HasPrecision(18, 2);
            builder.Property(x => x.TotalAmount).HasPrecision(18, 2);
            builder.Property(x => x.BudgetAmount).HasPrecision(18, 2);
            builder.Property(x => x.ContractAmount).HasPrecision(18, 2);
            builder.Property(x => x.ChangeAmount).HasPrecision(18, 2);
            builder.Property(x => x.FinalContractAmount).HasPrecision(18, 2);
            builder.Property(x => x.BilledAmount).HasPrecision(18, 2);
            builder.Property(x => x.BillingPercent).HasPrecision(9, 2);
            builder.Property(x => x.ContractStatusCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.Remark).HasMaxLength(1000);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasColumnType("int");
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasColumnType("int");
            builder.Property(x => x.DeletedById).HasColumnType("int");

            builder.HasIndex(x => x.ContractNo).HasDatabaseName("IX_ProjectContract_ContractNo");
            builder.HasIndex(x => x.ProjectVendorContractNo).HasDatabaseName("IX_ProjectContract_ProjectVendorContractNo");
            builder.HasIndex(x => x.SourcePurchaseOrderId).IsUnique().HasFilter("[SourcePurchaseOrderId] IS NOT NULL").HasDatabaseName("UX_ProjectContract_SourcePurchaseOrderId");
            builder.HasIndex(x => new { x.ProjectId, x.ContractTypeCode, x.ContractStatusCode }).HasDatabaseName("IX_ProjectContract_Project_Type_Status");
            builder.HasIndex(x => new { x.ProjectId, x.DeletedAt }).HasDatabaseName("IX_ProjectContract_Project_DeletedAt");
            builder.HasIndex(x => new { x.OwnerVendorId, x.ContractVendorId }).HasDatabaseName("IX_ProjectContract_Owner_ContractVendor");

            builder.HasOne<GTec.Domain.Entities.Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<Vendor>().WithMany().HasForeignKey(x => x.OwnerVendorId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<Vendor>().WithMany().HasForeignKey(x => x.ContractVendorId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.SourcePurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
