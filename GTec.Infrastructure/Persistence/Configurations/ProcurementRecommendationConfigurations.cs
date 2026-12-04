using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProcurementRecommendationConfiguration : IEntityTypeConfiguration<ProcurementRecommendation>
    {
        public void Configure(EntityTypeBuilder<ProcurementRecommendation> builder)
        {
            builder.ToTable("ProcurementRecommendation", "prx");
            builder.HasKey(x => x.Id);
            builder.HasIndex(x => x.ProcurementInquiryId).IsUnique();
            builder.Property(x => x.Status).IsRequired().HasMaxLength(30);
            builder.Property(x => x.SelectionReason).HasMaxLength(2000);
            builder.Property(x => x.ProcurementComment).HasMaxLength(2000);
            builder.Property(x => x.RecommendedSubtotalAmount).HasColumnType("decimal(18,4)");
            builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(10);
            builder.Property(x => x.CreatedById).IsRequired().HasMaxLength(450);
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.PaperSubmittedById).HasMaxLength(450);
            builder.Property(x => x.ApprovedById).HasMaxLength(450);
            builder.Property(x => x.ReturnedById).HasMaxLength(450);
            builder.Property(x => x.ReturnReason).HasMaxLength(1000);
            builder.HasOne<ProcurementCase>().WithMany().HasForeignKey(x => x.ProcurementCaseId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<ProcurementInquiry>().WithMany().HasForeignKey(x => x.ProcurementInquiryId).OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class ProcurementRecommendationItemConfiguration : IEntityTypeConfiguration<ProcurementRecommendationItem>
    {
        public void Configure(EntityTypeBuilder<ProcurementRecommendationItem> builder)
        {
            builder.ToTable("ProcurementRecommendationItem", "prx");
            builder.HasKey(x => x.Id);
            builder.HasIndex(x => new { x.ProcurementRecommendationId, x.ProcurementInquiryItemId, x.ProcurementVendorQuotationItemId }).IsUnique().HasDatabaseName("UX_ProcurementRecommendationItem_Allocation");
            builder.Property(x => x.VendorCodeSnapshot).IsRequired().HasMaxLength(50);
            builder.Property(x => x.VendorNameSnapshot).IsRequired().HasMaxLength(200);
            builder.Property(x => x.DescriptionSnapshot).IsRequired().HasMaxLength(500);
            builder.Property(x => x.SpecSnapshot).HasMaxLength(1000);
            builder.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
            builder.Property(x => x.UnitSnapshot).HasMaxLength(50);
            builder.Property(x => x.RecommendedUnitPrice).HasColumnType("decimal(18,4)");
            builder.Property(x => x.RecommendedAmount).HasColumnType("decimal(18,4)");
            builder.Property(x => x.ItemReason).HasMaxLength(1000);
            builder.HasOne<ProcurementRecommendation>().WithMany().HasForeignKey(x => x.ProcurementRecommendationId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<ProcurementInquiryItem>().WithMany().HasForeignKey(x => x.ProcurementInquiryItemId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<ProcurementInquiryVendor>().WithMany().HasForeignKey(x => x.ProcurementInquiryVendorId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<ProcurementVendorQuotation>().WithMany().HasForeignKey(x => x.ProcurementVendorQuotationId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<ProcurementVendorQuotationItem>().WithMany().HasForeignKey(x => x.ProcurementVendorQuotationItemId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
