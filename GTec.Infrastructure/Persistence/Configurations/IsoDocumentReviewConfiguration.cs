using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class IsoDocumentReviewConfiguration : IEntityTypeConfiguration<IsoDocumentReview>
    {
        public void Configure(EntityTypeBuilder<IsoDocumentReview> builder)
        {
            builder.ToTable("DocumentReview", "iso");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.ReviewNo)
                .HasColumnType("nvarchar(50)");

            builder.Property(x => x.ReviewDate)
                .IsRequired()
                .HasColumnType("datetime2");

            builder.Property(x => x.ReviewResult)
                .IsRequired()
                .HasColumnType("nvarchar(30)");

            builder.Property(x => x.ReviewComment)
                .HasColumnType("nvarchar(max)");

            builder.Property(x => x.NextReviewDate)
                .HasColumnType("datetime2");

            builder.Property(x => x.Status)
                .IsRequired()
                .HasColumnType("nvarchar(30)")
                .HasDefaultValue("Draft");

            builder.Property(x => x.CreatedById)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.CreatedAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedById)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.UpdatedAt)
                .IsRequired(false);

            builder.HasOne(x => x.Document)
                .WithMany(x => x.Reviews)
                .HasForeignKey(x => x.DocumentId)
                .OnDelete(DeleteBehavior.NoAction)
                .IsRequired();

            builder.HasOne(x => x.DocumentVersion)
                .WithMany(x => x.Reviews)
                .HasForeignKey(x => x.DocumentVersionId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasOne(x => x.ReviewedByEmployee)
                .WithMany()
                .HasForeignKey(x => x.ReviewedByEmployeeId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasIndex(x => new { x.DocumentId, x.ReviewDate })
                .HasDatabaseName("IX_IsoDocumentReview_Document_ReviewDate");

            builder.HasIndex(x => new { x.Status, x.NextReviewDate })
                .HasDatabaseName("IX_IsoDocumentReview_Status_NextReviewDate");

            builder.HasIndex(x => x.ReviewNo)
                .HasDatabaseName("IX_IsoDocumentReview_ReviewNo");
        }
    }
}
