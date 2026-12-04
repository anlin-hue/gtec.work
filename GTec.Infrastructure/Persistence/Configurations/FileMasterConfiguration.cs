using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class FileMasterConfiguration : IEntityTypeConfiguration<FileMaster>
    {
        public void Configure(EntityTypeBuilder<FileMaster> builder)
        {
            builder.ToTable("FileMaster", "doc");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.ModuleCode)
                .IsRequired()
                .HasColumnType("nvarchar(50)");

            builder.Property(x => x.ReferenceType)
                .IsRequired()
                .HasColumnType("nvarchar(50)");

            builder.Property(x => x.ReferenceId)
                .IsRequired()
                .HasColumnType("nvarchar(100)");

            builder.Property(x => x.FileCategory)
                .IsRequired()
                .HasColumnType("nvarchar(50)");

            builder.Property(x => x.OriginalFileName)
                .IsRequired()
                .HasColumnType("nvarchar(255)");

            builder.Property(x => x.StoredFileName)
                .IsRequired()
                .HasColumnType("nvarchar(255)");

            builder.Property(x => x.DisplayName)
                .HasColumnType("nvarchar(255)");

            builder.Property(x => x.FileExtension)
                .IsRequired()
                .HasColumnType("nvarchar(20)");

            builder.Property(x => x.ContentType)
                .IsRequired()
                .HasColumnType("nvarchar(150)");

            builder.Property(x => x.FileSizeBytes)
                .IsRequired()
                .HasColumnType("bigint");

            builder.Property(x => x.BucketName)
                .IsRequired()
                .HasColumnType("nvarchar(255)");

            builder.Property(x => x.ObjectName)
                .IsRequired()
                .HasColumnType("nvarchar(1024)");

            builder.Property(x => x.Checksum)
                .HasColumnType("nvarchar(128)");

            builder.Property(x => x.VersionNo)
                .HasColumnType("nvarchar(50)");

            builder.Property(x => x.Description)
                .HasColumnType("nvarchar(max)");

            builder.Property(x => x.SourceType)
                .IsRequired()
                .HasColumnType("nvarchar(30)")
                .HasDefaultValue("UPLOAD");

            builder.Property(x => x.AccessScope)
                .IsRequired()
                .HasColumnType("nvarchar(30)")
                .HasDefaultValue("PRIVATE");

            builder.Property(x => x.IsPublic)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.IsDownloadable)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            builder.Property(x => x.SortOrder)
                .IsRequired()
                .HasDefaultValue(0);

            builder.Property(x => x.DownloadCount)
                .IsRequired()
                .HasDefaultValue(0);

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

            builder.Property(x => x.StorageLifecycle)
                .IsRequired()
                .HasColumnType("nvarchar(20)")
                .HasDefaultValue("FORMAL");

            builder.Property(x => x.ExpiresAt).IsRequired(false);
            builder.Property(x => x.LastAccessedAt).IsRequired(false);
            builder.Property(x => x.PromotedAt).IsRequired(false);

            builder.HasIndex(x => new
            {
                x.ModuleCode,
                x.ReferenceType,
                x.ReferenceId,
                x.FileCategory,
                x.IsActive
            })
            .HasDatabaseName("IX_FileMaster_Module_Reference_Category_IsActive");

            builder.HasIndex(x => new
            {
                x.ModuleCode,
                x.ReferenceType,
                x.ReferenceId,
                x.FileCategory,
                x.SortOrder,
                x.CreatedAt
            })
            .HasDatabaseName("IX_FileMaster_Module_Reference_Category_Sort_CreatedAt");

            builder.HasIndex(x => new
            {
                x.BucketName,
                x.ObjectName
            })
            .IsUnique()
            .HasDatabaseName("UX_FileMaster_Bucket_ObjectName");

            builder.HasIndex(x => x.AccessScope)
                .HasDatabaseName("IX_FileMaster_AccessScope");

            builder.HasIndex(x => x.SourceType)
                .HasDatabaseName("IX_FileMaster_SourceType");

            builder.HasIndex(x => x.CreatedAt)
                .HasDatabaseName("IX_FileMaster_CreatedAt");
        }
    }
}
