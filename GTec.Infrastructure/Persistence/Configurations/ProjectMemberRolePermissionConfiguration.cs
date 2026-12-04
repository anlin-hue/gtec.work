using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectMemberRolePermissionConfiguration : IEntityTypeConfiguration<ProjectMemberRolePermission>
    {
        public void Configure(EntityTypeBuilder<ProjectMemberRolePermission> builder)
        {
            builder.ToTable("ProjectMemberRolePermission", "prj");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.MemberRoleId)
                .HasColumnType("int");

            builder.Property(x => x.PermissionId)
                .HasColumnType("int");

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedById)
                .HasColumnType("bigint");

            builder.Property(x => x.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedById)
                .HasColumnType("bigint");

            builder.Property(x => x.DeletedById)
                .HasColumnType("bigint");

            builder.HasIndex(x => new { x.MemberRoleId, x.PermissionId })
                .IsUnique()
                .HasFilter("[DeletedAt] IS NULL")
                .HasDatabaseName("UX_ProjectMemberRolePermission_Role_Permission_ActiveRecord");

            builder.HasIndex(x => new { x.MemberRoleId, x.IsActive, x.DeletedAt })
                .HasDatabaseName("IX_ProjectMemberRolePermission_Role_Effective");

            builder.HasIndex(x => new { x.PermissionId, x.IsActive, x.DeletedAt })
                .HasDatabaseName("IX_ProjectMemberRolePermission_Permission_Effective");

            builder.HasOne(x => x.MemberRole)
                .WithMany()
                .HasForeignKey(x => x.MemberRoleId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(x => x.Permission)
                .WithMany(x => x.ProjectMemberRolePermissions)
                .HasForeignKey(x => x.PermissionId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
