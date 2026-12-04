using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectContractBillingAttachmentConfiguration : IEntityTypeConfiguration<ProjectContractBillingAttachment>
    {
        public void Configure(EntityTypeBuilder<ProjectContractBillingAttachment> builder)
        {
            builder.ToTable("ProjectContractBillingAttachment", "prj");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("bigint").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectContractBillingId).HasColumnType("int").IsRequired();
            builder.Property(x => x.FileMasterId).HasColumnType("int").IsRequired();
            builder.Property(x => x.AttachmentTypeCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.Title).HasMaxLength(255);
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);
            builder.HasIndex(x => new { x.ProjectContractBillingId, x.IsActive, x.SortOrder }).HasDatabaseName("IX_ProjectContractBillingAttachment_Business");
            builder.HasIndex(x => new { x.FileMasterId, x.IsActive }).HasDatabaseName("IX_ProjectContractBillingAttachment_FileMaster");
            builder.HasOne<ProjectContractBilling>().WithMany().HasForeignKey(x => x.ProjectContractBillingId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<FileMaster>().WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
