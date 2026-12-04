using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class IsoRecordDocumentVersionConfiguration : IEntityTypeConfiguration<IsoRecordDocumentVersion>
    {
        public void Configure(EntityTypeBuilder<IsoRecordDocumentVersion> builder)
        {
            builder.ToTable("RecordDocumentVersion", "iso");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.VersionNo).IsRequired().HasMaxLength(20);
            builder.Property(x => x.OriginalFileName).HasMaxLength(260);
            builder.Property(x => x.DisplayFileName).HasMaxLength(260);
            builder.Property(x => x.ChangeReason).HasMaxLength(500);
            builder.Property(x => x.ChangeSummary).HasMaxLength(1000);
            builder.Property(x => x.IsCurrent).HasDefaultValue(false);
            builder.Property(x => x.Status).IsRequired().HasMaxLength(50).HasDefaultValue("Archived");
            builder.Property(x => x.Remark).HasMaxLength(1000);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);

            builder.HasIndex(x => new { x.RecordDocumentId, x.VersionNo }).IsUnique();
            builder.HasIndex(x => new { x.RecordDocumentId, x.IsCurrent });
            builder.HasIndex(x => x.Status);

            builder.HasOne(x => x.RecordDocument)
                .WithMany(x => x.Versions)
                .HasForeignKey(x => x.RecordDocumentId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.FileMaster)
                .WithMany()
                .HasForeignKey(x => x.FileMasterId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
