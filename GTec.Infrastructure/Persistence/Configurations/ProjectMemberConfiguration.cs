using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectMemberConfiguration : IEntityTypeConfiguration<ProjectMember>
    {
        public void Configure(EntityTypeBuilder<ProjectMember> builder)
        {
            builder.ToTable("ProjectMember", "prj");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .ValueGeneratedOnAdd();

            builder.Property(x => x.MemberRoleId)
                .HasColumnType("int");

            builder.Property(x => x.StartDate)
                .HasColumnType("date");

            builder.Property(x => x.EndDate)
                .HasColumnType("date");

            builder.Property(x => x.Description)
                .HasMaxLength(500);

            builder.Property(x => x.SortOrder)
                .HasDefaultValue(0);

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

            builder.HasIndex(x => new { x.ProjectId, x.SortOrder, x.Id })
                .HasDatabaseName("IX_ProjectMember_ProjectId_SortOrder_Id");

            builder.HasIndex(x => new { x.ProjectId, x.EmployeeId })
                .IsUnique()
                .HasFilter("[DeletedAt] IS NULL")
                .HasDatabaseName("UX_ProjectMember_Project_Employee_ActiveRecord");

            builder.HasOne<Project>()
                .WithMany()
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Employee>()
                .WithMany()
                .HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<CommonCode>()
                .WithMany()
                .HasForeignKey(x => x.MemberRoleId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
