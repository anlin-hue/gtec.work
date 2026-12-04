using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class ErrorLogConfiguration : IEntityTypeConfiguration<ErrorLog>
    {
        public void Configure(EntityTypeBuilder<ErrorLog> builder)
        {
            builder.ToTable("ErrorLog", "log");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.Source)
                .HasMaxLength(200);

            builder.Property(x => x.ErrorType)
                .IsRequired()
                .HasMaxLength(300);

            builder.Property(x => x.Message)
                .IsRequired()
                .HasMaxLength(1000);

            builder.Property(x => x.StackTrace)
                .HasColumnType("nvarchar(max)");

            builder.Property(x => x.InnerMessage)
                .HasMaxLength(1000);

            builder.Property(x => x.RequestPath)
                .HasMaxLength(500);

            builder.Property(x => x.HttpMethod)
                .HasMaxLength(20);

            builder.Property(x => x.QueryString)
                .HasMaxLength(1000);

            builder.Property(x => x.UserId)
                .HasMaxLength(450);

            builder.Property(x => x.UserName)
                .HasMaxLength(100);

            builder.Property(x => x.IpAddress)
                .HasMaxLength(64);

            builder.Property(x => x.UserAgent)
                .HasMaxLength(500);

            builder.Property(x => x.TraceId)
                .HasMaxLength(100);

            builder.Property(x => x.DataJson)
                .HasColumnType("nvarchar(max)");

            builder.Property(x => x.Handled)
                .IsRequired()
                .HasDefaultValue(false);

            builder.Property(x => x.OccurredAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.Remark)
                .HasMaxLength(500);

            builder.HasIndex(x => new { x.ErrorType, x.OccurredAt })
                .HasDatabaseName("IX_ErrorLog_ErrorType_OccurredAt");

            builder.HasIndex(x => new { x.UserId, x.OccurredAt })
                .HasDatabaseName("IX_ErrorLog_UserId_OccurredAt");
        }
    }
}
