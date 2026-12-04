using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectMemberRoleConfiguration : IEntityTypeConfiguration<ProjectMemberRole>
    {
        public void Configure(EntityTypeBuilder<ProjectMemberRole> builder)
        {
            builder.ToTable("ProjectMemberRole", "prj");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.ProjectMemberId)
                .HasColumnType("bigint");

            builder.Property(x => x.MemberRoleId)
                .HasColumnType("int");

            builder.Property(x => x.IsPrimary)
                .HasDefaultValue(false);

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedById)
                .HasColumnType("bigint");

            builder.Property(x => x.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedById)
                .HasColumnType("bigint");

            builder.Property(x => x.UpdatedAt)
                .IsRequired(false);

            builder.Property(x => x.DeletedById)
                .HasColumnType("bigint");

            builder.Property(x => x.DeletedAt)
                .IsRequired(false);

            builder.HasIndex(x => new { x.ProjectMemberId, x.Id })
                .HasDatabaseName("IX_ProjectMemberRole_ProjectMemberId_Id");

            builder.HasIndex(x => x.MemberRoleId)
                .HasDatabaseName("IX_ProjectMemberRole_MemberRoleId");

            builder.HasIndex(x => new { x.ProjectMemberId, x.MemberRoleId })
                .IsUnique()
                .HasFilter("[DeletedAt] IS NULL")
                .HasDatabaseName("UX_ProjectMemberRole_ProjectMember_Role_ActiveRecord");

            builder.HasOne(x => x.ProjectMember)
                .WithMany(x => x.ProjectMemberRoles)
                .HasForeignKey(x => x.ProjectMemberId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(x => x.MemberRole)
                .WithMany()
                .HasForeignKey(x => x.MemberRoleId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
