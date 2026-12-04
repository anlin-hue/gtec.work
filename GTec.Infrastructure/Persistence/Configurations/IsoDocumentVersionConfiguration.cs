using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class IsoDocumentVersionConfiguration : IEntityTypeConfiguration<IsoDocumentVersion>
    {
        public void Configure(EntityTypeBuilder<IsoDocumentVersion> builder)
        {
            builder.ToTable("DocumentVersion", "iso");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.VersionNo)
                .IsRequired()
                .HasColumnType("nvarchar(20)");

            builder.Property(x => x.PublishDate)
                .IsRequired()
                .HasColumnType("datetime2");

            builder.Property(x => x.EffectiveDate)
                .HasColumnType("datetime2");

            builder.Property(x => x.RevisionDate)
                .HasColumnType("datetime2");

            builder.Property(x => x.ChangeSummary)
                .HasColumnType("nvarchar(max)");

            builder.Property(x => x.OriginalFileName)
                .IsRequired()
                .HasColumnType("nvarchar(255)");

            builder.Property(x => x.DisplayFileName)
                .HasColumnType("nvarchar(255)");

            builder.Property(x => x.Status)
                .IsRequired()
                .HasColumnType("nvarchar(30)")
                .HasDefaultValue("Draft");

            builder.Property(x => x.IsCurrent)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.ApprovedAt)
                .HasColumnType("datetime2");

            builder.Property(x => x.PublishedAt)
                .HasColumnType("datetime2");

            builder.Property(x => x.Remark)
                .HasColumnType("nvarchar(500)");

            builder.Property(x => x.CreatedById)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.CreatedAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedById)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.UpdatedAt)
                .IsRequired(false);

            builder.Property(x => x.DeletedById)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.DeletedAt)
                .IsRequired(false);

            builder.HasOne(x => x.Document)
                .WithMany(x => x.Versions)
                .HasForeignKey(x => x.DocumentId)
                .OnDelete(DeleteBehavior.NoAction)
                .IsRequired();

            builder.HasOne(x => x.FileMaster)
                .WithMany()
                .HasForeignKey(x => x.FileMasterId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(x => x.PreparedByEmployee)
                .WithMany()
                .HasForeignKey(x => x.PreparedByEmployeeId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(x => x.ReviewedByEmployee)
                .WithMany()
                .HasForeignKey(x => x.ReviewedByEmployeeId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(x => x.ApprovedByEmployee)
                .WithMany()
                .HasForeignKey(x => x.ApprovedByEmployeeId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(x => x.PublishedByEmployee)
                .WithMany()
                .HasForeignKey(x => x.PublishedByEmployeeId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasIndex(x => new { x.DocumentId, x.VersionNo })
                .IsUnique()
                .HasDatabaseName("UX_IsoDocumentVersion_Document_VersionNo");

            builder.HasIndex(x => new { x.DocumentId, x.IsCurrent })
                .HasDatabaseName("IX_IsoDocumentVersion_Document_IsCurrent");

            builder.HasIndex(x => new { x.Status, x.PublishDate })
                .HasDatabaseName("IX_IsoDocumentVersion_Status_PublishDate");

            builder.HasIndex(x => x.FileMasterId)
                .HasDatabaseName("IX_IsoDocumentVersion_FileMasterId");
        }
    }
}
