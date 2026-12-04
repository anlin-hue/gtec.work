using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class FileDownloadLogConfiguration : IEntityTypeConfiguration<FileDownloadLog>
    {
        public void Configure(EntityTypeBuilder<FileDownloadLog> builder)
        {
            builder.ToTable("FileDownloadLog", "doc");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.FileMasterId)
                .IsRequired()
                .HasColumnType("int");

            builder.Property(x => x.AccessType)
                .IsRequired()
                .HasColumnType("nvarchar(30)")
                .HasDefaultValue("DOWNLOAD");

            builder.Property(x => x.ObjectName)
                .HasColumnType("nvarchar(1024)");

            builder.Property(x => x.OriginalFileName)
                .HasColumnType("nvarchar(255)");

            builder.Property(x => x.UserId)
                .HasColumnType("nvarchar(450)");

            builder.Property(x => x.DownloadedAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.IpAddress)
                .HasColumnType("nvarchar(64)");

            builder.Property(x => x.UserAgent)
                .HasColumnType("nvarchar(512)");

            builder.Property(x => x.IsSuccess)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.FailureReason)
                .HasColumnType("nvarchar(1000)");

            builder.HasOne(x => x.FileMaster)
                .WithMany()
                .HasForeignKey(x => x.FileMasterId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(x => x.FileMasterId)
                .HasDatabaseName("IX_FileDownloadLog_FileMasterId");

            builder.HasIndex(x => x.UserId)
                .HasDatabaseName("IX_FileDownloadLog_UserId");

            builder.HasIndex(x => x.DownloadedAt)
                .HasDatabaseName("IX_FileDownloadLog_DownloadedAt");

            builder.HasIndex(x => x.AccessType)
                .HasDatabaseName("IX_FileDownloadLog_AccessType");

            builder.HasIndex(x => new
            {
                x.FileMasterId,
                x.DownloadedAt
            })
            .HasDatabaseName("IX_FileDownloadLog_FileMasterId_DownloadedAt");
        }
    }
}
