using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectProgressConfiguration : IEntityTypeConfiguration<ProjectProgress>
    {
        public void Configure(EntityTypeBuilder<ProjectProgress> builder)
        {
            builder.ToTable("ProjectProgress", "prj");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .HasColumnType("int")
                .ValueGeneratedOnAdd();

            builder.Property(x => x.ProjectId)
                .HasColumnType("int")
                .IsRequired();

            builder.Property(x => x.ProgressTypeCode)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.Title)
                .IsRequired()
                .HasMaxLength(200);

            builder.Property(x => x.Description)
                .HasMaxLength(1000);

            builder.Property(x => x.ResponsibleEmployeeId)
                .HasColumnType("int");

            builder.Property(x => x.ProgressStatusCode)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.WeightPercent)
                .HasPrecision(5, 2)
                .HasDefaultValue(0m);

            builder.Property(x => x.ProgressPercent)
                .HasPrecision(5, 2)
                .HasDefaultValue(0m);

            builder.Property(x => x.SortOrder)
                .HasColumnType("int")
                .HasDefaultValue(0);

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            builder.Property(x => x.CreatedById)
                .HasColumnType("int");

            builder.Property(x => x.CreatedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.UpdatedById)
                .HasColumnType("int");

            builder.Property(x => x.DeletedById)
                .HasColumnType("int");

            builder.HasIndex(x => new { x.ProjectId, x.SortOrder, x.Id })
                .HasDatabaseName("IX_ProjectProgress_ProjectId_SortOrder_Id");

            builder.HasIndex(x => new { x.ProjectId, x.ProgressStatusCode })
                .HasDatabaseName("IX_ProjectProgress_Project_Status");

            builder.HasIndex(x => new { x.ProjectId, x.ProgressTypeCode })
                .HasDatabaseName("IX_ProjectProgress_Project_Type");

            builder.HasOne<GTec.Domain.Entities.Project>()
                .WithMany()
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Employee>()
                .WithMany()
                .HasForeignKey(x => x.ResponsibleEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
