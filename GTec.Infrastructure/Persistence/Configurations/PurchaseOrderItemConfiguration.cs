using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class PurchaseOrderItemConfiguration : IEntityTypeConfiguration<PurchaseOrderItem>
    {
        public void Configure(EntityTypeBuilder<PurchaseOrderItem> builder)
        {
            builder.ToTable("PurchaseOrderItem", "prx");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.PurchaseOrderId)
                   .IsRequired();

            builder.Property(x => x.LineNo)
                   .IsRequired();

            builder.HasIndex(x => new { x.PurchaseOrderId, x.LineNo })
                   .IsUnique();

            builder.Property(x => x.PurchaseRequestItemId)
                   .IsRequired(false);

            builder.Property(x => x.ProcurementRecommendationItemId).IsRequired(false);
            builder.Property(x => x.ProcurementVendorQuotationId).IsRequired(false);
            builder.Property(x => x.ProcurementVendorQuotationItemId).IsRequired(false);

            builder.Property(x => x.ProductSkuId)
                   .IsRequired(false);

            builder.Property(x => x.Description)
                   .IsRequired()
                   .HasMaxLength(500);

            builder.Property(x => x.Spec)
                   .HasMaxLength(500);

            builder.Property(x => x.BrandModel)
                   .HasMaxLength(500);

            builder.Property(x => x.Unit)
                   .HasMaxLength(50);

            builder.Property(x => x.Quantity)
                   .HasColumnType("decimal(18,4)");

            builder.Property(x => x.UnitPrice)
                   .HasColumnType("decimal(18,4)");

            builder.Property(x => x.Amount)
                   .HasColumnType("decimal(18,2)");

            builder.Property(x => x.ReceivedQuantity)
                   .HasColumnType("decimal(18,4)")
                   .HasDefaultValue(0m);

            builder.Property(x => x.AcceptedQuantity)
                   .HasColumnType("decimal(18,4)")
                   .HasDefaultValue(0m);

            builder.Property(x => x.ExpectedDate)
                   .IsRequired(false);

            builder.Property(x => x.Remark)
                   .HasMaxLength(500);

            builder.Property(x => x.IsActive)
                   .HasDefaultValue(true);

            builder.Property(x => x.CreatedAt)
                   .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedAt)
                   .IsRequired(false);

            builder.HasOne<PurchaseOrder>()
                   .WithMany()
                   .HasForeignKey(x => x.PurchaseOrderId)
                   .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne<ProcurementRecommendationItem>()
                   .WithMany()
                   .HasForeignKey(x => x.ProcurementRecommendationItemId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<ProcurementVendorQuotation>()
                   .WithMany()
                   .HasForeignKey(x => x.ProcurementVendorQuotationId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<ProcurementVendorQuotationItem>()
                   .WithMany()
                   .HasForeignKey(x => x.ProcurementVendorQuotationItemId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<ProductSku>()
                   .WithMany()
                   .HasForeignKey(x => x.ProductSkuId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<PurchaseRequestItem>()
                   .WithMany()
                   .HasForeignKey(x => x.PurchaseRequestItemId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
