using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProcurementCaseRecommendationConfiguration : IEntityTypeConfiguration<ProcurementCaseRecommendation>
    {
        public void Configure(EntityTypeBuilder<ProcurementCaseRecommendation> builder)
        {
            builder.ToTable("ProcurementCaseRecommendation", "prx");
            builder.HasKey(x => x.Id);
            builder.HasIndex(x => x.ProcurementCaseId).IsUnique();
            builder.Property(x => x.Status).IsRequired().HasMaxLength(30);
            builder.Property(x => x.RecommendationSummary).HasMaxLength(2000);
            builder.Property(x => x.ProcurementComment).HasMaxLength(2000);
            builder.Property(x => x.RecommendedSubtotalAmount).HasColumnType("decimal(18,4)");
            builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(10);
            builder.Property(x => x.PaperSubmittedById).HasMaxLength(450);
            builder.Property(x => x.ApprovedById).HasMaxLength(450);
            builder.Property(x => x.ReturnedById).HasMaxLength(450);
            builder.Property(x => x.ReturnReason).HasMaxLength(1000);
            builder.Property(x => x.CreatedById).IsRequired().HasMaxLength(450);
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.HasOne<ProcurementCase>().WithMany().HasForeignKey(x => x.ProcurementCaseId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
