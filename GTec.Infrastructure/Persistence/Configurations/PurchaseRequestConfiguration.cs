using GTec.Domain.Entities;
using GTec.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GTec.Infrastructure.Persistence.Configurations
{
 public class PurchaseRequestConfiguration : IEntityTypeConfiguration<PurchaseRequest>
 { public void Configure(EntityTypeBuilder<PurchaseRequest> b)
 {
  b.ToTable("PurchaseRequest","prx"); b.HasKey(x=>x.Id);
  b.Property(x=>x.RequestNo).IsRequired().HasMaxLength(30); b.HasIndex(x=>x.RequestNo).IsUnique();
  b.Property(x=>x.RequesterId).IsRequired().HasMaxLength(450);
  b.Property(x=>x.RequestCategoryCode).IsRequired().HasMaxLength(30).HasDefaultValue("OTHER");
  b.Property(x=>x.Status).IsRequired().HasMaxLength(30); b.Property(x=>x.Priority).HasMaxLength(20);
  b.Property(x=>x.CurrencyCode).HasMaxLength(3); b.Property(x=>x.BudgetAmount).HasColumnType("decimal(18,2)"); b.Property(x=>x.TotalAmount).HasColumnType("decimal(18,2)");
  b.Property(x=>x.DeliveryLocationCode).HasMaxLength(50); b.Property(x=>x.DeliveryLocation).HasMaxLength(300); b.Property(x=>x.Description).HasMaxLength(1000); b.Property(x=>x.Remark).HasMaxLength(2000);
  b.Property(x=>x.AccountingTypeCode).HasMaxLength(20); b.Property(x=>x.AccountingSourceCode).HasMaxLength(20); b.Property(x=>x.AccountingCode).HasMaxLength(100); b.Property(x=>x.AccountingName).HasMaxLength(300);
  b.Property(x=>x.PaperApprovalNo).HasMaxLength(100); b.Property(x=>x.PaperApprovedBy).HasMaxLength(450);
  b.Property(x=>x.CreatedById).HasMaxLength(450); b.Property(x=>x.UpdatedById).HasMaxLength(450); b.Property(x=>x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()"); b.Property(x=>x.IsActive).HasDefaultValue(true);
  b.HasOne<Project>().WithMany().HasForeignKey(x=>x.ProjectId).OnDelete(DeleteBehavior.Restrict);
  b.HasOne<User>().WithMany().HasForeignKey(x=>x.RequesterId).OnDelete(DeleteBehavior.Restrict);
  b.HasOne<Department>().WithMany().HasForeignKey(x=>x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
  b.HasOne<Department>().WithMany().HasForeignKey(x=>x.AccountingDepartmentId).OnDelete(DeleteBehavior.Restrict);
  b.HasOne<Currency>().WithMany().HasForeignKey(x=>x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
 }}
}
