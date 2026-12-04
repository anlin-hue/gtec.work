using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProcurementVendorQuotationConfiguration : IEntityTypeConfiguration<ProcurementVendorQuotation>
    {
        public void Configure(EntityTypeBuilder<ProcurementVendorQuotation> builder)
        {
            builder.ToTable("ProcurementVendorQuotation", "prx");
            builder.HasKey(x => x.Id);
            builder.HasIndex(x => x.ProcurementInquiryVendorId).IsUnique();
            builder.HasIndex(x => x.QuotationNo).IsUnique();
            builder.Property(x => x.QuotationNo).IsRequired().HasMaxLength(100);
            builder.Property(x => x.Status).IsRequired().HasMaxLength(30);
            builder.Property(x => x.QuotationDate).HasColumnType("date");
            builder.Property(x => x.ValidUntilDate).HasColumnType("date");
            builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(10);
            builder.Property(x => x.TaxRate).HasColumnType("decimal(9,6)");
            builder.Property(x => x.SubtotalAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.DiscountAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.FreightAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.TaxAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.TotalAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.ExpectedDeliveryDate).HasColumnType("date");
            builder.Property(x => x.PaymentTermCode).HasMaxLength(50);
            builder.Property(x => x.PaymentTermText).HasMaxLength(500);
            builder.Property(x => x.DeliveryTermCode).HasMaxLength(50);
            builder.Property(x => x.DeliveryTermText).HasMaxLength(500);
            builder.Property(x => x.WarrantyTermCode).HasMaxLength(50);
            builder.Property(x => x.WarrantyText).HasMaxLength(500);
            builder.Property(x => x.VendorRemark).HasMaxLength(2000);
            builder.Property(x => x.InternalRemark).HasMaxLength(2000);
            builder.Property(x => x.CreatedById).IsRequired().HasMaxLength(450);
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.SubmittedById).HasMaxLength(450);
            builder.HasOne<ProcurementInquiryVendor>().WithMany().HasForeignKey(x => x.ProcurementInquiryVendorId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class ProcurementVendorQuotationItemConfiguration : IEntityTypeConfiguration<ProcurementVendorQuotationItem>
    {
        public void Configure(EntityTypeBuilder<ProcurementVendorQuotationItem> builder)
        {
            builder.ToTable("ProcurementVendorQuotationItem", "prx");
            builder.HasKey(x => x.Id);
            builder.HasIndex(x => new { x.ProcurementVendorQuotationId, x.ProcurementInquiryItemId }).IsUnique();
            builder.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
            builder.Property(x => x.UnitPrice).HasColumnType("decimal(18,4)");
            builder.Property(x => x.DiscountAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.LineAmount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.ExpectedDeliveryDate).HasColumnType("date");
            builder.Property(x => x.BrandModel).HasMaxLength(500);
            builder.Property(x => x.Remark).HasMaxLength(1000);
            builder.HasOne<ProcurementVendorQuotation>().WithMany().HasForeignKey(x => x.ProcurementVendorQuotationId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<ProcurementInquiryItem>().WithMany().HasForeignKey(x => x.ProcurementInquiryItemId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class ProcurementVendorQuotationAttachmentConfiguration : IEntityTypeConfiguration<ProcurementVendorQuotationAttachment>
    {
        public void Configure(EntityTypeBuilder<ProcurementVendorQuotationAttachment> builder)
        {
            builder.ToTable("ProcurementVendorQuotationAttachment", "prx");
            builder.HasKey(x => x.Id);
            builder.HasIndex(x => new { x.ProcurementVendorQuotationId, x.FileMasterId }).IsUnique();
            builder.Property(x => x.Description).HasMaxLength(500);
            builder.Property(x => x.CreatedById).IsRequired().HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);
            builder.HasOne<ProcurementVendorQuotation>().WithMany().HasForeignKey(x => x.ProcurementVendorQuotationId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<FileMaster>().WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
