using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class IsoRecordDocumentDownloadLogConfiguration : IEntityTypeConfiguration<IsoRecordDocumentDownloadLog>
    {
        public void Configure(EntityTypeBuilder<IsoRecordDocumentDownloadLog> builder)
        {
            builder.ToTable("RecordDocumentDownloadLog", "iso");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedOnAdd();
            builder.Property(x => x.DownloadedById).HasMaxLength(450);
            builder.Property(x => x.DownloadedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.DownloadFileName).HasMaxLength(260);
            builder.Property(x => x.IpAddress).HasMaxLength(100);
            builder.Property(x => x.UserAgent).HasMaxLength(500);
            builder.Property(x => x.Remark).HasMaxLength(1000);

            builder.HasIndex(x => x.RecordDocumentId);
            builder.HasIndex(x => x.RecordDocumentVersionId);
            builder.HasIndex(x => x.DownloadedAt);
            builder.HasIndex(x => x.DownloadedById);

            builder.HasOne(x => x.RecordDocument)
                .WithMany(x => x.DownloadLogs)
                .HasForeignKey(x => x.RecordDocumentId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.RecordDocumentVersion)
                .WithMany(x => x.DownloadLogs)
                .HasForeignKey(x => x.RecordDocumentVersionId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.FileMaster)
                .WithMany()
                .HasForeignKey(x => x.FileMasterId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
