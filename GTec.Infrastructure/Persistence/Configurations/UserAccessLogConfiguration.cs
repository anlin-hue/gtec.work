using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class UserAccessLogConfiguration : IEntityTypeConfiguration<UserAccessLog>
    {
        public void Configure(EntityTypeBuilder<UserAccessLog> builder)
        {
            builder.ToTable("UserAccessLog", "log");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.UserId)
                .HasMaxLength(450);

            builder.Property(x => x.UserName)
                .HasMaxLength(256);

            builder.Property(x => x.Email)
                .HasMaxLength(256);

            builder.Property(x => x.Action)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.Provider)
                .HasMaxLength(50);

            builder.Property(x => x.Succeeded)
                .IsRequired();

            builder.Property(x => x.FailureReason)
                .HasMaxLength(500);

            builder.Property(x => x.IpAddress)
                .HasMaxLength(64);

            builder.Property(x => x.UserAgent)
                .HasMaxLength(500);

            builder.Property(x => x.OccurredAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.Remark)
                .HasMaxLength(500);

            builder.HasIndex(x => new { x.UserId, x.OccurredAt })
                .HasDatabaseName("IX_UserAccessLog_UserId_OccurredAt");

            builder.HasIndex(x => new { x.Action, x.OccurredAt })
                .HasDatabaseName("IX_UserAccessLog_Action_OccurredAt");
        }
    }
}
