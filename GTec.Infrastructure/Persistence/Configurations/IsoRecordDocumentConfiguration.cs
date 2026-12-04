using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class IsoRecordDocumentConfiguration : IEntityTypeConfiguration<IsoRecordDocument>
    {
        public void Configure(EntityTypeBuilder<IsoRecordDocument> builder)
        {
            builder.ToTable("RecordDocument", "iso");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.RecordNo).IsRequired().HasMaxLength(300);
            builder.HasIndex(x => x.RecordNo).IsUnique();
            builder.Property(x => x.RecordTitle).IsRequired().HasMaxLength(300);
            builder.Property(x => x.FormCode).IsRequired().HasMaxLength(100);
            builder.Property(x => x.FormName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.ReferenceType).IsRequired().HasMaxLength(50).HasDefaultValue("General");
            builder.Property(x => x.ReferenceNo).IsRequired().HasMaxLength(100);
            builder.Property(x => x.RecordDate).HasColumnType("date");
            builder.Property(x => x.SequenceNo).HasDefaultValue(1);
            builder.Property(x => x.CurrentVersionNo).HasMaxLength(20);
            builder.Property(x => x.RetentionUntil).HasColumnType("date");
            builder.Property(x => x.AccessLevel).IsRequired().HasMaxLength(50).HasDefaultValue("Department");
            builder.Property(x => x.IsConfidential).HasDefaultValue(false);
            builder.Property(x => x.Status).IsRequired().HasMaxLength(50).HasDefaultValue("Archived");
            builder.Property(x => x.Remark).HasMaxLength(1000);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);

            builder.HasIndex(x => new { x.SourceDocumentId, x.RecordDate });
            builder.HasIndex(x => new { x.OwnerDepartmentId, x.RecordDate });
            builder.HasIndex(x => new { x.ProjectId, x.RecordDate });
            builder.HasIndex(x => new { x.EmployeeId, x.RecordDate });
            builder.HasIndex(x => new { x.ReferenceType, x.ReferenceNo });
            builder.HasIndex(x => x.Status);
            builder.HasIndex(x => x.IsActive);

            builder.HasOne(x => x.SourceDocument)
                .WithMany()
                .HasForeignKey(x => x.SourceDocumentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.SourceDocumentVersion)
                .WithMany()
                .HasForeignKey(x => x.SourceDocumentVersionId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.OwnerDepartment)
                .WithMany()
                .HasForeignKey(x => x.OwnerDepartmentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.Project)
                .WithMany()
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.Employee)
                .WithMany()
                .HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.CurrentVersion)
                .WithMany()
                .HasForeignKey(x => x.CurrentVersionId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
