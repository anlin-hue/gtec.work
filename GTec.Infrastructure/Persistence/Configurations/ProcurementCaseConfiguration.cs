using GTec.Domain.Entities;
using GTec.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProcurementCaseConfiguration : IEntityTypeConfiguration<ProcurementCase>
    {
        public void Configure(EntityTypeBuilder<ProcurementCase> builder)
        {
            builder.ToTable("ProcurementCase", "prx");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.ProcurementNo).IsRequired().HasMaxLength(80);
            builder.HasIndex(x => x.ProcurementNo).IsUnique();
            builder.HasIndex(x => x.PurchaseRequestId).IsUnique();
            builder.Property(x => x.Status).IsRequired().HasMaxLength(30);
            builder.Property(x => x.BuyerUserId).HasMaxLength(450);
            builder.Property(x => x.StartedByUserId).IsRequired().HasMaxLength(450);
            builder.Property(x => x.ResultType).HasMaxLength(30);
            builder.HasIndex(x => x.ProjectContractId).IsUnique().HasFilter("[ProjectContractId] IS NOT NULL");
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.IsActive).HasDefaultValue(true);

            builder.HasOne<PurchaseRequest>().WithMany().HasForeignKey(x => x.PurchaseRequestId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<User>().WithMany().HasForeignKey(x => x.BuyerUserId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<User>().WithMany().HasForeignKey(x => x.StartedByUserId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<ProjectContract>().WithMany().HasForeignKey(x => x.ProjectContractId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
