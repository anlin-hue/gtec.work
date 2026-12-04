using GTec.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GTec.Infrastructure.Persistence.Configurations
{
    public class StatusLogConfiguration : IEntityTypeConfiguration<StatusLog>
    {
        public void Configure(EntityTypeBuilder<StatusLog> builder)
        {
            builder.ToTable("StatusLog", "log");

            builder.HasKey(x => x.Id);

            builder.Property(x => x.DocType)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(x => x.DocId)
                .IsRequired();

            builder.Property(x => x.OldStatus)
                .IsRequired()
                .HasMaxLength(20);

            builder.Property(x => x.NewStatus)
                .IsRequired()
                .HasMaxLength(20);

            builder.Property(x => x.Action)
                .HasMaxLength(50);

            builder.Property(x => x.StepName)
                .HasMaxLength(100);

            builder.Property(x => x.ChangedById)
                .HasMaxLength(450);

            builder.Property(x => x.ChangedByName)
                .HasMaxLength(100);

            builder.Property(x => x.ChangedAt)
                .IsRequired()
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(x => x.Remark)
                .HasMaxLength(500);

            builder.HasIndex(x => new { x.DocType, x.DocId, x.ChangedAt })
                .HasDatabaseName("IX_StatusLog_DocType_DocId_ChangedAt");
        }
    }
}
