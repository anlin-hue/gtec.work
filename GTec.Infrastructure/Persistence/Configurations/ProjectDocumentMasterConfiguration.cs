using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public class ProjectDocumentMasterConfiguration : IEntityTypeConfiguration<ProjectDocumentMaster>
{
    public void Configure(EntityTypeBuilder<ProjectDocumentMaster> builder)
    {
        builder.ToTable("ProjectDocumentMaster", "prj");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DocumentName).HasMaxLength(255).IsRequired();
        builder.Property(x => x.DocumentCategory).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.CurrentVersionNo).HasMaxLength(50);
        builder.Property(x => x.CreatedById).HasMaxLength(450);
        builder.Property(x => x.UpdatedById).HasMaxLength(450);
        builder.Property(x => x.DeletedById).HasMaxLength(450);
        builder.HasOne(x => x.CurrentVersion).WithMany().HasForeignKey(x => x.CurrentVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Versions).WithOne(x => x.ProjectDocument).HasForeignKey(x => x.ProjectDocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ProjectId, x.DocumentCategory, x.SortOrder });
    }
}
