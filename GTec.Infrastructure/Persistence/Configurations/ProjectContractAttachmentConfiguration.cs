using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectContractAttachmentConfiguration : IEntityTypeConfiguration<ProjectContractAttachment>
    {
        public void Configure(EntityTypeBuilder<ProjectContractAttachment> builder)
        {
            builder.ToTable("ProjectContractAttachment", "prj");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("bigint").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectContractId).HasColumnType("int").IsRequired();
            builder.Property(x => x.FileMasterId).HasColumnType("int").IsRequired();
            builder.Property(x => x.AttachmentTypeCode).IsRequired().HasMaxLength(50);
            builder.Property(x => x.Title).HasMaxLength(255);
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);
            builder.HasIndex(x => new { x.ProjectContractId, x.IsActive, x.SortOrder }).HasDatabaseName("IX_ProjectContractAttachment_Business");
            builder.HasIndex(x => new { x.FileMasterId, x.IsActive }).HasDatabaseName("IX_ProjectContractAttachment_FileMaster");
            builder.HasOne<ProjectContract>().WithMany().HasForeignKey(x => x.ProjectContractId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<FileMaster>().WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
