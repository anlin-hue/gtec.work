using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class PurchaseOrderReceiptConfiguration : IEntityTypeConfiguration<PurchaseOrderReceipt>
    {
        public void Configure(EntityTypeBuilder<PurchaseOrderReceipt> b)
        {
            b.ToTable("PurchaseOrderReceipt", "prx"); b.HasKey(x=>x.Id);
            b.Property(x=>x.ReceiptNo).IsRequired().HasMaxLength(30); b.HasIndex(x=>x.ReceiptNo).IsUnique();
            b.Property(x=>x.Remark).HasMaxLength(1000); b.Property(x=>x.CreatedById).HasMaxLength(450);
            b.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x=>x.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
        }
    }
    public class PurchaseOrderReceiptItemConfiguration : IEntityTypeConfiguration<PurchaseOrderReceiptItem>
    {
        public void Configure(EntityTypeBuilder<PurchaseOrderReceiptItem> b)
        {
            b.ToTable("PurchaseOrderReceiptItem", "prx"); b.HasKey(x=>x.Id); b.Property(x=>x.Quantity).HasColumnType("decimal(18,4)");
            b.HasOne<PurchaseOrderReceipt>().WithMany().HasForeignKey(x=>x.PurchaseOrderReceiptId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<PurchaseOrderItem>().WithMany().HasForeignKey(x=>x.PurchaseOrderItemId).OnDelete(DeleteBehavior.Restrict);
        }
    }
    public class PurchasePaymentRequestConfiguration : IEntityTypeConfiguration<PurchasePaymentRequest>
    {
        public void Configure(EntityTypeBuilder<PurchasePaymentRequest> b)
        {
            b.ToTable("PurchasePaymentRequest", "prx"); b.HasKey(x=>x.Id);
            b.Property(x=>x.RequestNo).IsRequired().HasMaxLength(30); b.HasIndex(x=>x.RequestNo).IsUnique();
            b.Property(x=>x.CurrencyCode).HasMaxLength(3); b.Property(x=>x.Amount).HasColumnType("decimal(18,2)"); b.Property(x=>x.Status).HasMaxLength(30); b.Property(x=>x.Remark).HasMaxLength(1000); b.Property(x=>x.CreatedById).HasMaxLength(450); b.Property(x=>x.PaidAt).HasColumnType("datetime2");
            b.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x=>x.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<PurchaseOrderReceipt>().WithMany().HasForeignKey(x=>x.PurchaseOrderReceiptId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
