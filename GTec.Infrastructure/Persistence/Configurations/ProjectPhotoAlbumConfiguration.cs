using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectPhotoAlbumConfiguration : IEntityTypeConfiguration<ProjectPhotoAlbum>
    {
        public void Configure(EntityTypeBuilder<ProjectPhotoAlbum> builder)
        {
            builder.ToTable("ProjectPhotoAlbum", "prj");
            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).HasColumnType("int").ValueGeneratedOnAdd();
            builder.Property(x => x.ProjectId).HasColumnType("int").IsRequired();
            builder.Property(x => x.AlbumName).IsRequired().HasMaxLength(200);
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.CoverProjectPhotoId).HasColumnType("int");
            builder.Property(x => x.SortOrder).HasDefaultValue(0);
            builder.Property(x => x.IsActive).HasDefaultValue(true);
            builder.Property(x => x.CreatedById).HasMaxLength(450);
            builder.Property(x => x.CreatedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            builder.Property(x => x.UpdatedById).HasMaxLength(450);
            builder.Property(x => x.DeletedById).HasMaxLength(450);

            builder.HasIndex(x => x.ProjectId).HasDatabaseName("IX_ProjectPhotoAlbum_ProjectId");
            builder.HasIndex(x => new { x.ProjectId, x.AlbumName })
                .IsUnique()
                .HasFilter("[IsActive] = 1 AND [DeletedAt] IS NULL")
                .HasDatabaseName("IX_ProjectPhotoAlbum_ProjectId_AlbumName_Active");

            builder.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(x => x.CoverProjectPhoto).WithMany().HasForeignKey(x => x.CoverProjectPhotoId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
