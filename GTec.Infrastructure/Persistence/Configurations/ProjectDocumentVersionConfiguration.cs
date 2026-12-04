using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations;

public class ProjectDocumentVersionConfiguration : IEntityTypeConfiguration<ProjectDocumentVersion>
{
    public void Configure(EntityTypeBuilder<ProjectDocumentVersion> builder)
    {
        builder.ToTable("ProjectDocumentVersion", "prj");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.VersionNo).HasMaxLength(50).IsRequired();
        builder.Property(x => x.ChangeSummary).HasMaxLength(2000);
        builder.Property(x => x.CreatedById).HasMaxLength(450);
        builder.Property(x => x.UpdatedById).HasMaxLength(450);
        builder.Property(x => x.DeletedById).HasMaxLength(450);
        builder.HasOne(x => x.FileMaster).WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.ProjectDocumentId, x.VersionNo }).IsUnique().HasFilter("[DeletedAt] IS NULL");
        builder.HasIndex(x => x.ProjectDocumentId).IsUnique().HasFilter("[IsCurrent] = 1 AND [DeletedAt] IS NULL");
    }
}
