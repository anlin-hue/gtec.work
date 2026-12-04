using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class InternalDocumentVersionConfiguration : IEntityTypeConfiguration<InternalDocumentVersion>
    {
        public void Configure(EntityTypeBuilder<InternalDocumentVersion> builder)
        {
            builder.ToTable("InternalDocumentVersion", "doc");
            builder.HasKey(x => x.Id);
            builder.HasOne(x => x.ApplicableParentVersion).WithMany().HasForeignKey(x => x.ApplicableParentVersionId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_InternalDocumentVersion_ApplicableParentVersion");
            builder.HasIndex(x => x.ApplicableParentVersionId).HasDatabaseName("IX_InternalDocumentVersion_ApplicableParentVersionId");
            builder.Property(x => x.VersionNo).HasMaxLength(50).IsRequired();
            builder.Property(x => x.ChangeSummary).HasMaxLength(4000);
            builder.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
            builder.Property(x => x.DisplayFileName).HasMaxLength(255);
            builder.Property(x => x.Status).HasMaxLength(30).IsRequired();
            builder.Property(x => x.Remark).HasMaxLength(2000);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);
            builder.HasOne(x => x.Document).WithMany(x => x.Versions).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.FileMaster).WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.PublishedByEmployee).WithMany().HasForeignKey(x => x.PublishedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            builder.HasIndex(x => new { x.DocumentId, x.VersionNo }).IsUnique().HasFilter("[DeletedAt] IS NULL");
            builder.HasIndex(x => x.DocumentId).IsUnique().HasFilter("[IsCurrent] = 1 AND [DeletedAt] IS NULL");
            builder.HasIndex(x => new { x.DocumentId, x.Status, x.IsCurrent });
        }
    }
}
