using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GTec.Infrastructure.Persistence.Configurations
{ public class PurchaseRequestItemConfiguration:IEntityTypeConfiguration<PurchaseRequestItem>
 { public void Configure(EntityTypeBuilder<PurchaseRequestItem>b)
 { b.ToTable("PurchaseRequestItem","prx"); b.HasKey(x=>x.Id); b.HasIndex(x=>new{x.PurchaseRequestId,x.LineNo}).IsUnique();
 b.Property(x=>x.Description).IsRequired().HasMaxLength(500); b.Property(x=>x.Spec).HasMaxLength(1000); b.Property(x=>x.Unit).HasMaxLength(50); b.Property(x=>x.DeliveryLocationCode).HasMaxLength(50); b.Property(x=>x.DeliveryLocation).HasMaxLength(300); b.Property(x=>x.Remark).HasMaxLength(1000);
 b.Property(x=>x.Quantity).HasColumnType("decimal(18,4)"); b.Property(x=>x.UnitPrice).HasColumnType("decimal(18,4)"); b.Property(x=>x.Amount).HasColumnType("decimal(18,2)"); b.Property(x=>x.BudgetAmount).HasColumnType("decimal(18,2)"); b.Property(x=>x.ApprovedQuantity).HasColumnType("decimal(18,4)"); b.Property(x=>x.ApprovedUnitPrice).HasColumnType("decimal(18,4)"); b.Property(x=>x.ApprovedAmount).HasColumnType("decimal(18,2)");
 b.Property(x=>x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()"); b.Property(x=>x.IsActive).HasDefaultValue(true);
 b.HasOne<PurchaseRequest>().WithMany().HasForeignKey(x=>x.PurchaseRequestId).OnDelete(DeleteBehavior.Cascade); b.HasOne<ProductSku>().WithMany().HasForeignKey(x=>x.ProductSkuId).OnDelete(DeleteBehavior.Restrict); b.HasOne<Unit>().WithMany().HasForeignKey(x=>x.UnitId).OnDelete(DeleteBehavior.Restrict); }} }
