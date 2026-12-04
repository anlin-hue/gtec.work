using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ProjectProgressLogConfiguration : IEntityTypeConfiguration<ProjectProgressLog>
    {
        public void Configure(EntityTypeBuilder<ProjectProgressLog> builder)
        {
            builder.ToTable("ProjectProgressLog", "prj");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Id)
                .HasColumnType("int")
                .ValueGeneratedOnAdd();

            builder.Property(x => x.ProjectProgressId)
                .HasColumnType("int")
                .IsRequired();

            builder.Property(x => x.ProjectId)
                .HasColumnType("int")
                .IsRequired();

            builder.Property(x => x.ChangeType)
                .IsRequired()
                .HasMaxLength(30);

            builder.Property(x => x.OldProgressPercent).HasPrecision(5, 2);
            builder.Property(x => x.NewProgressPercent).HasPrecision(5, 2);
            builder.Property(x => x.OldWeightPercent).HasPrecision(5, 2);
            builder.Property(x => x.NewWeightPercent).HasPrecision(5, 2);

            builder.Property(x => x.OldProgressStatusCode).HasMaxLength(50);
            builder.Property(x => x.NewProgressStatusCode).HasMaxLength(50);
            builder.Property(x => x.ChangeNote).HasMaxLength(1000);

            builder.Property(x => x.OldResponsibleEmployeeId).HasColumnType("int");
            builder.Property(x => x.NewResponsibleEmployeeId).HasColumnType("int");
            builder.Property(x => x.ChangedById).HasColumnType("int");

            builder.Property(x => x.ChangedAt)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.HasIndex(x => new { x.ProjectProgressId, x.ChangedAt })
                .HasDatabaseName("IX_ProjectProgressLog_Progress_ChangedAt");

            builder.HasIndex(x => new { x.ProjectId, x.ChangedAt })
                .HasDatabaseName("IX_ProjectProgressLog_Project_ChangedAt");

            builder.HasOne<ProjectProgress>()
                .WithMany()
                .HasForeignKey(x => x.ProjectProgressId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Project>()
                .WithMany()
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Employee>()
                .WithMany()
                .HasForeignKey(x => x.OldResponsibleEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Employee>()
                .WithMany()
                .HasForeignKey(x => x.NewResponsibleEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Employee>()
                .WithMany()
                .HasForeignKey(x => x.ChangedById)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
