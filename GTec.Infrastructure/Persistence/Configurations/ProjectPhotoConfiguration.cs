using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectPhotoConfiguration : IEntityTypeConfiguration<ProjectPhoto>
    {
        public void Configure(EntityTypeBuilder<ProjectPhoto> builder)
        {
            builder.ToTable("ProjectPhoto", "prj");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("int").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectId).HasColumnType("int").IsRequired();
            builder.Property(x => x.FileMasterId).HasColumnType("int").IsRequired();
            builder.Property(x => x.ProjectPhotoAlbumId).HasColumnType("int");
            builder.Property(x => x.PhotoCategory).IsRequired().HasMaxLength(50);
            builder.Property(x => x.GroupName).HasMaxLength(200);
            builder.Property(x => x.Title).IsRequired().HasMaxLength(255);
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.TakenAt).HasColumnType("datetime2");
            builder.Property(x => x.LocationName).HasMaxLength(255);
            builder.Property(x => x.Latitude).HasPrecision(10, 7);
            builder.Property(x => x.Longitude).HasPrecision(10, 7);
            builder.Property(x => x.CameraMake).HasMaxLength(100);
            builder.Property(x => x.CameraModel).HasMaxLength(100);
            builder.Property(x => x.ExifTakenAt).HasColumnType("datetime2");
            builder.Property(x => x.ExifLatitude).HasPrecision(10, 7);
            builder.Property(x => x.ExifLongitude).HasPrecision(10, 7);
            builder.Property(x => x.IsCover).HasDefaultValue(false);
            builder.Property(x => x.IsPublic).HasDefaultValue(false);
            builder.Property(x => x.SortOrder).HasDefaultValue(0);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);

            builder.HasIndex(x => new { x.ProjectId, x.SortOrder, x.Id }).HasDatabaseName("IX_ProjectPhoto_Project_SortOrder_Id");
            builder.HasIndex(x => new { x.ProjectId, x.PhotoCategory }).HasDatabaseName("IX_ProjectPhoto_Project_Category");
            builder.HasIndex(x => new { x.ProjectId, x.GroupName }).HasDatabaseName("IX_ProjectPhoto_Project_GroupName");
            builder.HasIndex(x => x.ProjectPhotoAlbumId).HasDatabaseName("IX_ProjectPhoto_ProjectPhotoAlbumId");
            builder.HasIndex(x => new { x.ProjectId, x.IsCover }).HasFilter("[DeletedAt] IS NULL AND [IsCover] = 1").HasDatabaseName("IX_ProjectPhoto_Project_Cover");
            builder.HasIndex(x => x.FileMasterId).IsUnique().HasDatabaseName("UX_ProjectPhoto_FileMasterId");

            builder.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.FileMaster).WithMany().HasForeignKey(x => x.FileMasterId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.ProjectPhotoAlbum).WithMany(x => x.Photos).HasForeignKey(x => x.ProjectPhotoAlbumId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
