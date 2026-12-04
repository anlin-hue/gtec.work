using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
    {
        public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
        {
            builder.ToTable("PurchaseOrder", "prx");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.PONo)
                   .IsRequired()
                   .HasMaxLength(20);

            builder.HasIndex(x => x.PONo)
                   .IsUnique();

            builder.Property(x => x.ProjectId)
                   .IsRequired(false);

            builder.Property(x => x.PurchaseRequestId)
                   .IsRequired(false);

            builder.Property(x => x.ProcurementCaseId)
                   .IsRequired(false);

            builder.HasIndex(x => new { x.ProcurementCaseId, x.VendorId })
                   .HasFilter("[ProcurementCaseId] IS NOT NULL");

            builder.Property(x => x.ProcurementRecommendationId)
                   .IsRequired(false);

            builder.Property(x => x.VendorId)
                   .IsRequired();

            builder.Property(x => x.VendorCodeSnapshot).HasMaxLength(100);
            builder.Property(x => x.VendorNameSnapshot).HasMaxLength(300);
            builder.Property(x => x.ContactPersonSnapshot).HasMaxLength(200);
            builder.Property(x => x.ContactPhoneSnapshot).HasMaxLength(100);
            builder.Property(x => x.ContactEmailSnapshot).HasMaxLength(256);

            builder.Property(x => x.OrderDate)
                   .IsRequired();

            builder.Property(x => x.ExpectedDate)
                   .IsRequired(false);

            builder.Property(x => x.Status)
                   .IsRequired()
                   .HasMaxLength(20);

            builder.Property(x => x.CurrencyCode)
                   .HasMaxLength(3);

            builder.Property(x => x.TotalAmount)
                   .HasColumnType("decimal(18,2)");

            builder.Property(x => x.PaymentTerms)
                   .HasMaxLength(200);

            builder.Property(x => x.ShippingTerms)
                   .HasMaxLength(200);

            builder.Property(x => x.DeliveryPlace)
                   .HasMaxLength(200);

            builder.Property(x => x.Remark)
                   .HasMaxLength(1000);

            builder.Property(x => x.ApprovalSubmittedById).HasMaxLength(450);
            builder.Property(x => x.ApprovedById).HasMaxLength(450);
            builder.Property(x => x.OrderedById).HasMaxLength(450);
            builder.Property(x => x.ReceivedById).HasMaxLength(450);
            builder.Property(x => x.AcceptedById).HasMaxLength(450);
            builder.Property(x => x.CompletedById).HasMaxLength(450);

            builder.Property(x => x.IsActive)
                   .HasDefaultValue(true);

            builder.Property(x => x.CreatedById)
                   .HasMaxLength(450);

            builder.Property(x => x.CreatedAt)
                   .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedById)
                   .HasMaxLength(450);

            builder.Property(x => x.UpdatedAt)
                   .IsRequired(false);

            builder.HasOne<Project>()
                   .WithMany()
                   .HasForeignKey(x => x.ProjectId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<ProcurementCase>()
                   .WithMany()
                   .HasForeignKey(x => x.ProcurementCaseId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<ProcurementRecommendation>()
                   .WithMany()
                   .HasForeignKey(x => x.ProcurementRecommendationId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Vendor>()
                   .WithMany()
                   .HasForeignKey(x => x.VendorId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<PurchaseRequest>()
                   .WithMany()
                   .HasForeignKey(x => x.PurchaseRequestId)
                   .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
