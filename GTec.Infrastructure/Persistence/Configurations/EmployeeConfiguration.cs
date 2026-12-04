using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
    {
        public void Configure(EntityTypeBuilder<Employee> builder)
        {
            builder.ToTable("Employee", "org");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.EmployeeNo)
                .HasMaxLength(50);

            builder.Property(x => x.DisplayName)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.Email)
                .IsRequired()
                .HasMaxLength(256);

            builder.Property(x => x.DepartmentId)
                .HasMaxLength(50);

            builder.Property(x => x.JobTitle)
                .HasMaxLength(100);

            builder.Property(x => x.Mobile)
                .HasMaxLength(50);

            builder.Property(x => x.GwsUserId)
                .HasMaxLength(100);

            builder.Property(x => x.GwsOrgUnitPath)
                .HasMaxLength(255);

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedAt)
                .IsRequired(false);

            builder.HasIndex(x => x.Email)
                .IsUnique()
                .HasDatabaseName("UX_Employee_Email");

            builder.HasIndex(x => x.EmployeeNo)
                .IsUnique()
                .HasFilter("[EmployeeNo] IS NOT NULL")
                .HasDatabaseName("UX_Employee_EmployeeNo");

            builder.HasIndex(x => x.GwsUserId)
                .IsUnique()
                .HasFilter("[GwsUserId] IS NOT NULL")
                .HasDatabaseName("UX_Employee_GwsUserId");

            builder.HasIndex(x => x.DisplayName)
                .HasDatabaseName("IX_Employee_DisplayName");

            builder.HasIndex(x => new { x.DepartmentId, x.IsActive })
                .HasDatabaseName("IX_Employee_DepartmentId_IsActive");
        }
    }
}
