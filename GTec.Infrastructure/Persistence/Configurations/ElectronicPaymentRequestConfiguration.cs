using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ElectronicPaymentRequestConfiguration : IEntityTypeConfiguration<ElectronicPaymentRequest>
    {
        public void Configure(EntityTypeBuilder<ElectronicPaymentRequest> builder)
        {
            builder.ToTable("PaymentRequest", "frm");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.RequestNo).IsRequired().HasMaxLength(30);
            builder.Property(x => x.RequestType).IsRequired().HasMaxLength(30);
            builder.Property(x => x.DepartmentProjectCode).HasMaxLength(50);
            builder.Property(x => x.PaymentTarget).IsRequired().HasMaxLength(200);
            builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
            builder.Property(x => x.Amount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.Status).IsRequired().HasMaxLength(30);
            builder.Property(x => x.Remark).HasMaxLength(1000);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.PaidAt).HasColumnType("datetime2");
            builder.HasIndex(x => x.RequestNo).IsUnique();
            builder.HasMany(x => x.Items).WithOne(x => x.PaymentRequest).HasForeignKey(x => x.PaymentRequestId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class ElectronicPaymentRequestItemConfiguration : IEntityTypeConfiguration<ElectronicPaymentRequestItem>
    {
        public void Configure(EntityTypeBuilder<ElectronicPaymentRequestItem> builder)
        {
            builder.ToTable("PaymentRequestItem", "frm");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Description).IsRequired().HasMaxLength(500);
            builder.Property(x => x.Spec).HasMaxLength(500);
            builder.Property(x => x.Unit).HasMaxLength(50);
            builder.Property(x => x.Quantity).HasColumnType("decimal(18,4)");
            builder.Property(x => x.UnitPrice).HasColumnType("decimal(18,2)");
            builder.Property(x => x.Amount).HasColumnType("decimal(18,2)");
            builder.Property(x => x.Remark).HasMaxLength(500);
            builder.HasIndex(x => new { x.PaymentRequestId, x.LineNo }).IsUnique();
        }
    }
}
