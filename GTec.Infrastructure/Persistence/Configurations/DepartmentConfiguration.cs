using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
    {
        public void Configure(EntityTypeBuilder<Department> builder)
        {
            builder.ToTable("Department", "org");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.DepartmentCode)
                .IsRequired()
                .HasMaxLength(20);

            builder.Property(x => x.DepartmentName)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.DepartmentNameEn)
                .HasMaxLength(150);

            builder.Property(x => x.CostCenterCode)
                .HasMaxLength(50);

            builder.Property(x => x.Phone)
                .HasMaxLength(50);

            builder.Property(x => x.Email)
                .HasMaxLength(100);

            builder.Property(x => x.Description)
                .HasMaxLength(500);

            builder.Property(x => x.SortOrder)
                .HasDefaultValue(0);

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => x.DepartmentCode)
                .IsUnique()
                .HasDatabaseName("UX_Department_DepartmentCode");

            builder.HasOne<Company>()
                .WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.NoAction)
                .IsRequired();

            builder.HasOne<Department>()
                .WithMany()
                .HasForeignKey(x => x.ParentDepartmentId)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
