using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
    {
        public void Configure(EntityTypeBuilder<AuditLog> builder)
        {
            builder.ToTable("AuditLog", "log");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Action)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.TargetType)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.TargetId)
                .HasMaxLength(100);

            builder.Property(x => x.TargetCode)
                .HasMaxLength(100);

            builder.Property(x => x.TargetName)
                .HasMaxLength(300);

            builder.Property(x => x.ActorUserId)
                .HasMaxLength(450);

            builder.Property(x => x.ActorUserName)
                .HasMaxLength(100);

            builder.Property(x => x.OccurredAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.IpAddress)
                .HasMaxLength(64);

            builder.Property(x => x.UserAgent)
                .HasMaxLength(500);

            builder.Property(x => x.Summary)
                .HasMaxLength(500);

            builder.Property(x => x.OldValuesJson)
                .HasColumnType("nvarchar(max)");

            builder.Property(x => x.NewValuesJson)
                .HasColumnType("nvarchar(max)");

            builder.Property(x => x.ChangedFieldsJson)
                .HasColumnType("nvarchar(max)");

            builder.Property(x => x.DataJson)
                .HasColumnType("nvarchar(max)");

            builder.Property(x => x.Remark)
                .HasMaxLength(500);

            builder.HasIndex(x => new { x.TargetType, x.TargetId, x.OccurredAt })
                .HasDatabaseName("IX_AuditLog_TargetType_TargetId_OccurredAt");

            builder.HasIndex(x => new { x.ActorUserId, x.OccurredAt })
                .HasDatabaseName("IX_AuditLog_ActorUserId_OccurredAt");
        }
    }
}
