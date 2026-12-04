using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class IsoDocumentDownloadLogConfiguration : IEntityTypeConfiguration<IsoDocumentDownloadLog>
    {
        public void Configure(EntityTypeBuilder<IsoDocumentDownloadLog> builder)
        {
            builder.ToTable("DocumentDownloadLog", "iso");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.DownloadedById)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.DownloadedAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.DownloadFileName)
                .HasColumnType("nvarchar(255)");

            builder.Property(x => x.IpAddress)
                .HasColumnType("nvarchar(50)");

            builder.Property(x => x.UserAgent)
                .HasColumnType("nvarchar(500)");

            builder.Property(x => x.Remark)
                .HasColumnType("nvarchar(500)");

            builder.HasOne(x => x.Document)
                .WithMany(x => x.DownloadLogs)
                .HasForeignKey(x => x.DocumentId)
                .OnDelete(DeleteBehavior.NoAction)
                .IsRequired();

            builder.HasOne(x => x.DocumentVersion)
                .WithMany(x => x.DownloadLogs)
                .HasForeignKey(x => x.DocumentVersionId)
                .OnDelete(DeleteBehavior.NoAction)
                .IsRequired();

            builder.HasOne(x => x.FileMaster)
                .WithMany()
                .HasForeignKey(x => x.FileMasterId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.HasIndex(x => new { x.DocumentId, x.DownloadedAt })
                .HasDatabaseName("IX_IsoDocumentDownloadLog_Document_DownloadedAt");

            builder.HasIndex(x => new { x.DocumentVersionId, x.DownloadedAt })
                .HasDatabaseName("IX_IsoDocumentDownloadLog_Version_DownloadedAt");

            builder.HasIndex(x => new { x.DownloadedById, x.DownloadedAt })
                .HasDatabaseName("IX_IsoDocumentDownloadLog_User_DownloadedAt");
        }
    }
}
