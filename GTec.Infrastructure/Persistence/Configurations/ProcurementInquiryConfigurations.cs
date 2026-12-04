using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProcurementInquiryConfiguration : IEntityTypeConfiguration<ProcurementInquiry>
    {
        public void Configure(EntityTypeBuilder<ProcurementInquiry> builder)
        {
            builder.ToTable("ProcurementInquiry", "prx");
            builder.HasKey(x => x.Id);
            builder.HasIndex(x => x.InquiryNo).IsUnique();
            builder.HasIndex(x => new { x.ProcurementCaseId, x.RoundNo }).IsUnique();
            builder.Property(x => x.InquiryNo).IsRequired().HasMaxLength(80);
            builder.Property(x => x.Status).IsRequired().HasMaxLength(30);
            builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(10);
            builder.Property(x => x.TaxModeCode).IsRequired().HasMaxLength(20);
            builder.Property(x => x.Subject).HasMaxLength(200);
            builder.Property(x => x.ContactUserId).HasMaxLength(450);
            builder.Property(x => x.Description).HasMaxLength(2000);
            builder.Property(x => x.Remark).HasMaxLength(1000);
            builder.Property(x => x.CreatedById).IsRequired().HasMaxLength(450);
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.HasOne<ProcurementCase>().WithMany().HasForeignKey(x => x.ProcurementCaseId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class ProcurementInquiryVendorConfiguration : IEntityTypeConfiguration<ProcurementInquiryVendor>
    {
        public void Configure(EntityTypeBuilder<ProcurementInquiryVendor> builder)
        {
            builder.ToTable("ProcurementInquiryVendor", "prx");
            builder.HasKey(x => x.Id);
            builder.HasIndex(x => new { x.ProcurementInquiryId, x.VendorId }).IsUnique();
            builder.Property(x => x.VendorCodeSnapshot).HasMaxLength(50);
            builder.Property(x => x.VendorNameSnapshot).IsRequired().HasMaxLength(200);
            builder.Property(x => x.ContactPersonSnapshot).HasMaxLength(100);
            builder.Property(x => x.ContactPhoneSnapshot).HasMaxLength(100);
            builder.Property(x => x.ContactEmailSnapshot).HasMaxLength(256);
            builder.HasOne<ProcurementInquiry>().WithMany().HasForeignKey(x => x.ProcurementInquiryId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<Vendor>().WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<VendorContact>().WithMany().HasForeignKey(x => x.VendorContactId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class ProcurementInquiryItemConfiguration : IEntityTypeConfiguration<ProcurementInquiryItem>
    {
        public void Configure(EntityTypeBuilder<ProcurementInquiryItem> builder)
        {
            builder.ToTable("ProcurementInquiryItem", "prx");
            builder.HasKey(x => x.Id);
            builder.HasIndex(x => new { x.ProcurementInquiryId, x.PurchaseRequestItemId }).IsUnique();
            builder.Property(x => x.DescriptionSnapshot).IsRequired().HasMaxLength(500);
            builder.Property(x => x.SpecSnapshot).HasMaxLength(1000);
            builder.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
            builder.Property(x => x.UnitSnapshot).HasMaxLength(50);
            builder.Property(x => x.DeliveryLocationSnapshot).HasMaxLength(500);
            builder.Property(x => x.Remark).HasMaxLength(1000);
            builder.HasOne<ProcurementInquiry>().WithMany().HasForeignKey(x => x.ProcurementInquiryId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<PurchaseRequestItem>().WithMany().HasForeignKey(x => x.PurchaseRequestItemId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
