using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectContractDocumentStatusConfiguration : IEntityTypeConfiguration<ProjectContractDocumentStatus>
    {
        public void Configure(EntityTypeBuilder<ProjectContractDocumentStatus> builder)
        {
            builder.ToTable("ProjectContractDocumentStatus", "prj");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("int").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectContractId).HasColumnType("int").IsRequired();
            builder.Property(x => x.HasPurchaseOrder).HasDefaultValue(false);
            builder.Property(x => x.HasContractDocument).HasDefaultValue(false);
            builder.Property(x => x.HasValuationDocument).HasDefaultValue(false);
            builder.Property(x => x.HasChangeOrderDocument).HasDefaultValue(false);
            builder.Property(x => x.HasRetentionDocument).HasDefaultValue(false);
            builder.Property(x => x.HasWarrantyBond).HasDefaultValue(false);
            builder.Property(x => x.HasPerformanceBond).HasDefaultValue(false);
            builder.Property(x => x.Remark).HasMaxLength(1000);
            builder.Property(x => x.CreatedById).HasColumnType("int");
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasColumnType("int");
            builder.HasIndex(x => x.ProjectContractId).IsUnique().HasDatabaseName("UX_ProjectContractDocumentStatus_ProjectContractId");
            builder.HasOne<ProjectContract>().WithMany().HasForeignKey(x => x.ProjectContractId).OnDelete(DeleteBehavior.Cascade);
        }
    }
}
